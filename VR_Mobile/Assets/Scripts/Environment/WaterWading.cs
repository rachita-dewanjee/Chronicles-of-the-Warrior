using UnityEngine;

// Spray and droplets kicked up around the feet while moving through shallow water (water level = waterHeight).
public class WaterWading : MonoBehaviour
{
    public float waterHeight = 0f;
    public Material splashMaterial;
    public float maxRate = 700f;
    public AudioClip[] splashSounds;
    ParticleSystem ps; Animator anim; Vector3 last; AudioSource sfx; float nextSplash; int step;

    void Start()
    {
        anim = GetComponent<Animator>(); last = transform.position;
        var go = new GameObject("Wading Splash"); go.transform.SetParent(transform, false);
        ps = go.AddComponent<ParticleSystem>(); ps.Stop();
        var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
        // fine fast droplets, stretched along their motion so they read as flung water, not floating bubbles
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.6f); m.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f); m.gravityModifier = 1.6f; m.maxParticles = 6000;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 0.15f; sh.rotation = new Vector3(-90, 0, 0);
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 0.5f));
        var e = ps.emission; e.rateOverTime = 0;
        var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = SplashFX.DropMaterial;   // soft droplets (the old material showed as blocks)
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.06f; r.lengthScale = 1.5f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }

    void LateUpdate()
    {
        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        var v = (transform.position - last) / dt; v.y = 0; last = transform.position;
        float depth = waterHeight - transform.position.y;
        float k = depth > 0.02f && depth < 1.5f ? Mathf.Clamp01(v.magnitude / 2.5f) : 0f;
        // Follow the leading foot
        Transform foot = null;
        if (anim && anim.isHuman)
        {
            var l = anim.GetBoneTransform(HumanBodyBones.LeftFoot); var rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            foot = l && rf ? (Vector3.Dot(l.position - rf.position, transform.forward) > 0 ? l : rf) : l;
        }
        var p = foot ? foot.position : transform.position; p.y = waterHeight;
        ps.transform.position = p;
        var e = ps.emission; e.rateOverTime = maxRate * k;

        // 3D wading splashes at the leading foot, faster cadence when running
        if (splashSounds != null && splashSounds.Length > 0 && k > 0.05f && Time.time > nextSplash)
        {
            if (!sfx) { sfx = ps.gameObject.AddComponent<AudioSource>(); sfx.spatialBlend = 1f; sfx.spatialize = true; sfx.minDistance = 2f; sfx.maxDistance = 40f; }
            sfx.pitch = Random.Range(0.9f, 1.1f); sfx.PlayOneShot(splashSounds[step++ % splashSounds.Length], Mathf.Lerp(0.6f, 1f, k));   // alternate left / right
            nextSplash = Time.time + Mathf.Lerp(0.5f, 0.28f, k);
        }
    }
}
