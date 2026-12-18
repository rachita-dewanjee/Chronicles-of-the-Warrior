using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Weather on the knight's armour and cloth:
//  - Rain (RainStorm in the scene): surfaces darken and turn glossy as they soak, drying slowly when it stops.
//  - Ice Age (SnowFall in the scene): frost creeps over the armour - pale blue-white, matte, building up over ~25 s.
// Works by adjusting each material instance's base colour and smoothness multiplier.
public class ArmorWeather : MonoBehaviour
{
    [Range(0, 1)] public float wetness, frost;
    public float soakSpeed = 0.15f, drySpeed = 0.03f, frostSpeed = 0.04f;
    public Color frostColor = new Color(0.82f, 0.9f, 1f);

    struct Slot { public Material mat; public Color baseColor; public float smooth; }
    readonly List<Slot> slots = new List<Slot>();
    RainStorm rain; SnowFall snow;
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor"), Smooth = Shader.PropertyToID("_Smoothness");

    void Start()
    {
        rain = FindAnyObjectByType<RainStorm>(); snow = FindAnyObjectByType<SnowFall>();
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer) continue;
            foreach (var m in r.materials)   // per-knight instances
                if (m.HasProperty(BaseColor) && m.HasProperty(Smooth))
                {
                    // Dry armour slightly rougher than authored so the wet sheen reads clearly
                    float s = m.GetFloat(Smooth) * 0.75f; m.SetFloat(Smooth, s);
                    slots.Add(new Slot { mat = m, baseColor = m.GetColor(BaseColor), smooth = s });
                }
        }
    }

    [Header("Rain impacts on the armour")]
    public float impactsPerSecond = 90f;
    public Material splashMaterialOverride;   // HDRP: editor-made material asset
    ParticleSystem splash; Transform[] hitBones; float emitAcc;

    // Raindrops striking the armour: tiny bright droplets bouncing off the helmet, shoulders and arms
    void BuildSplash()
    {
        var anim = GetComponent<Animator>();
        hitBones = new[] { HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, HumanBodyBones.LeftShoulder,
                           HumanBodyBones.RightShoulder, HumanBodyBones.Spine, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }
                   .Select(b => anim ? anim.GetBoneTransform(b) : null).Where(t => t).ToArray();
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.85f, 0.9f, 1f, 0.45f));
        // Soft round droplet (bright centre fading to clear) instead of a hard quad
        var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        { float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f; tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2f))); }
        tex.Apply(); mat.SetTexture("_BaseMap", tex);
        mat.SetFloat("_Surface", 1f); mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One); mat.SetInt("_ZWrite", 0);
        mat.renderQueue = 3000; mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        var go = new GameObject("Armour Rain Splash"); go.transform.SetParent(transform, false);
        splash = go.AddComponent<ParticleSystem>(); splash.Stop();
        var m = splash.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f); m.gravityModifier = 1.2f; m.maxParticles = 3000; m.playOnAwake = false;
        var e = splash.emission; e.rateOverTime = 0;
        var r = go.GetComponent<ParticleSystemRenderer>(); r.material = splashMaterialOverride ? splashMaterialOverride : FxMaterial.ToPipeline(mat, false); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.012f; r.lengthScale = 1.2f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        splash.Play();
    }

    void EmitImpacts(float intensity)
    {
        if (!splash || hitBones.Length == 0 || intensity < 0.05f) return;
        emitAcc += impactsPerSecond * intensity * Time.deltaTime;
        var ep = new ParticleSystem.EmitParams();
        while (emitAcc >= 1f)
        {
            emitAcc -= 1f;
            var b = hitBones[Random.Range(0, hitBones.Length)];
            // Impact on the upper surface of that body part
            var p = b.position + Vector3.up * Random.Range(0.06f, 0.16f) + Random.insideUnitSphere * 0.12f;
            for (int i = 0; i < Random.Range(3, 6); i++)
            {
                var dir = (Random.insideUnitSphere + Vector3.up * 1.4f).normalized;
                ep.position = p; ep.velocity = dir * Random.Range(0.6f, 1.6f);
                splash.Emit(ep, 1);
            }
        }
    }

    void Update()
    {
        if (!splash && rain) BuildSplash();
        if (rain) EmitImpacts(rain.Intensity);
        float targetWet = rain ? rain.Intensity : 0f;
        wetness = Mathf.MoveTowards(wetness, targetWet, Time.deltaTime * (targetWet > wetness ? soakSpeed : drySpeed));
        if (snow) frost = Mathf.MoveTowards(frost, 1f, Time.deltaTime * frostSpeed);

        foreach (var s in slots)
        {
            // Wet: darker albedo, near-mirror smoothness. Frost: pale tint, matte crystals.
            var c = s.baseColor * Mathf.Lerp(1f, 0.62f, wetness);
            c = Color.Lerp(c, frostColor, frost * 0.45f); c.a = s.baseColor.a;
            float sm = Mathf.Lerp(s.smooth, 0.95f, wetness);
            sm = Mathf.Lerp(sm, 0.25f, frost * 0.8f);
            s.mat.SetColor(BaseColor, c); s.mat.SetFloat(Smooth, sm); if (s.mat.HasProperty("_SmoothnessRemapMax")) s.mat.SetFloat("_SmoothnessRemapMax", sm);
        }
    }
}
