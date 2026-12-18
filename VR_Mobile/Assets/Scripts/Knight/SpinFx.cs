using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Idle staff twirl FX: air shockwaves (heat-distortion rings) pulse off the spin on every sway reversal, plus a lens
// response while it whirls (chromatic fringing, slight barrel distortion, motion blur) scaled by spin speed.
public class SpinFx : MonoBehaviour
{
    public Material distortionMaterial;
    KnightController kc; Volume vol; ChromaticAberration ca; LensDistortion ld; MotionBlur mb;
    ParticleSystem rings; float nextPulse; float w;

    void Start()
    {
        kc = GetComponent<KnightController>();
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        ca = prof.Add<ChromaticAberration>(true); ld = prof.Add<LensDistortion>(true); mb = prof.Add<MotionBlur>(true);
        ca.intensity.Override(0.55f); ld.intensity.Override(-0.18f); mb.intensity.Override(0.6f);
        vol = new GameObject("Spin Lens FX").AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 50; vol.sharedProfile = prof; vol.weight = 0f;

        rings = new GameObject("Spin Shockwaves").AddComponent<ParticleSystem>(); rings.Stop();
        var m = rings.main; m.loop = false; m.playOnAwake = false; m.startLifetime = 0.55f; m.startSpeed = 0f; m.startSize = 0.4f; m.maxParticles = 8; m.simulationSpace = ParticleSystemSimulationSpace.World;
        var e = rings.emission; e.rateOverTime = 0f;
        var sz = rings.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.15f, 1f, 1f)); m.startSize = 3.2f;
        var col = rings.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }); col.color = g;
        var r = rings.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = distortionMaterial; r.shadowCastingMode = ShadowCastingMode.Off;
    }

    void Update()
    {
        if (!kc) return;
        bool on = kc.IdleSpinning;
        w = Mathf.MoveTowards(w, on ? kc.SpinAmount : 0f, Time.deltaTime * 3f);
        vol.weight = w;
        if (on && kc.SpinAmount > 0.5f && Time.time > nextPulse && distortionMaterial)
        {
            nextPulse = Time.time + 0.95f;                                         // one ring per sway swing
            rings.transform.position = transform.position + Vector3.up * 1.25f + transform.forward * 0.5f;
            rings.Emit(1);
        }
    }

    void OnDestroy() { if (vol) Destroy(vol.gameObject); if (rings) Destroy(rings.gameObject); }
}
