// URP stand-ins for the HDRP-only types this project's scripts use, so the HDRP game runs on URP (needed for VR).
// HDRP post-processing types (Bloom, Vignette, ColorAdjustments...) are not here: the scripts use the URP versions.
// Types that only HDRP can render (water, volumetric fog, ray tracing) become harmless no-ops; the URP look comes
// from URPBridge instead (water planes, fog, skybox, light levels).
using UnityEngine;
using UnityEngine.Rendering;

namespace UnityEngine.Rendering.HighDefinition
{
    /// <summary>Marks a water body (the HDRP water surface it replaced). URPBridge adds a URP water plane to it.</summary>
    public class WaterSurface : MonoBehaviour
    {
        public bool ripples;
        public float ripplesWindSpeed, ripplesChaos;
    }

    public enum WaterDeformerType { Sphere, Box, BowWave, ShoreWave, Texture }

    /// <summary>HDRP water deformer (a bulge or ripple in the water): no effect in URP.</summary>
    public class WaterDeformer : MonoBehaviour
    {
        public WaterDeformerType type;
        public Vector2 regionSize = Vector2.one;
        public float amplitude;
    }

    /// <summary>HDRP light extras: kept so scripts compile; URP ignores them.</summary>
    public class HDAdditionalLightData : MonoBehaviour
    {
        public float volumetricDimmer = 1f, angularDiameter = 0.5f, flareSize = 2f;
        public Color flareTint = Color.white;
        public bool affectsVolumetric = true;
    }

    public enum FrameSettingsField { RayTracing = 92 }

    public class FrameSettingsMask
    {
        readonly bool[] bits = new bool[256];
        public bool this[uint i] { get { return bits[i & 255]; } set { bits[i & 255] = value; } }
    }
    public class FrameSettingsOverride { public FrameSettingsMask mask = new FrameSettingsMask(); }
    public class FrameSettings { public void SetEnabled(FrameSettingsField f, bool on) { } }

    public class HDAdditionalCameraData : MonoBehaviour
    {
        public bool customRenderingSettings;
        public FrameSettingsOverride renderingPathCustomFrameSettingsOverrideMask = new FrameSettingsOverride();
        public FrameSettings renderingPathCustomFrameSettings = new FrameSettings();
    }

    public enum ExposureMode { Fixed, Automatic, AutomaticHistogram, CurveMapping, UsePhysicalCamera }
    [System.Serializable] public sealed class ExposureModeParameter : VolumeParameter<ExposureMode> { public ExposureModeParameter(ExposureMode v, bool o = false) : base(v, o) { } }

    /// <summary>No auto-exposure in URP: kept so scripts compile.</summary>
    [System.Serializable, HideInInspector]
    public sealed class Exposure : VolumeComponent
    {
        public ExposureModeParameter mode = new ExposureModeParameter(ExposureMode.Fixed);
        public FloatParameter compensation = new FloatParameter(0f), limitMin = new FloatParameter(0f), limitMax = new FloatParameter(0f), fixedExposure = new FloatParameter(0f);
    }

    /// <summary>HDRP volumetric fog: URPBridge maps it to URP's regular fog.</summary>
    [System.Serializable, HideInInspector]
    public sealed class Fog : VolumeComponent
    {
        public BoolParameter enabled = new BoolParameter(true);
        public FloatParameter meanFreePath = new FloatParameter(400f);
        public ColorParameter albedo = new ColorParameter(Color.white), color = new ColorParameter(Color.grey);
        public FloatParameter maxFogDistance = new FloatParameter(5000f), baseHeight = new FloatParameter(0f);
    }

    /// <summary>Sets up a material made for HDRP (HDRP property names) as a URP Lit / Unlit material.</summary>
    public static class HDMaterial
    {
        public static void ValidateMaterial(Material m) { URPMaterialFix.FromHDRP(m); }
    }
}

/// <summary>Turns a material that scripts filled with HDRP property names into a working URP material.</summary>
public static class URPMaterialFix
{
    static Shader lit, unlit;
    static readonly int SurfaceType = Shader.PropertyToID("_Surface");

    public static void FromHDRP(Material m)
    {
        if (m == null) return;
        if (m.shader == null || m.shader.name.StartsWith("Hidden/InternalErrorShader") || m.shader.name.StartsWith("HDRP/"))
        {
            bool isUnlit = m.shader != null && m.shader.name.Contains("Unlit");
            if (!lit) lit = Shader.Find("Universal Render Pipeline/Lit");
            if (!unlit) unlit = Shader.Find("Universal Render Pipeline/Unlit");
            m.shader = isUnlit ? unlit : lit;
        }
        Copy(m, "_BaseColorMap", "_BaseMap"); Copy(m, "_UnlitColorMap", "_BaseMap");
        Copy(m, "_NormalMap", "_BumpMap"); Copy(m, "_EmissiveColorMap", "_EmissionMap");
        if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap")) m.EnableKeyword("_NORMALMAP");

        bool transparent = F(m, "_Surface") > 0.5f || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.renderQueue >= 3000;
        int hdBlend = Mathf.RoundToInt(F(m, "_BlendMode"));
        bool additive = hdBlend == 1;
        bool cutout = F(m, "_AlphaCutoffEnable") > 0.5f;
        bool doubleSided = F(m, "_DoubleSidedEnable") > 0.5f || (m.HasProperty("_CullMode") && m.GetFloat("_CullMode") == 0f);

        m.SetFloat("_Surface", transparent ? 1f : 0f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_Cull", doubleSided ? 0f : 2f);
        m.SetFloat("_AlphaClip", cutout ? 1f : 0f);
        if (cutout) { m.SetFloat("_Cutoff", m.HasProperty("_AlphaCutoff") ? m.GetFloat("_AlphaCutoff") : 0.5f); m.EnableKeyword("_ALPHATEST_ON"); }
        if (transparent)
        {
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetShaderPassEnabled("DepthOnly", false); m.SetShaderPassEnabled("ShadowCaster", false);
            if (m.renderQueue < 3000) m.renderQueue = 3000;
        }

        // HDRP emission is physical luminance (nits); URP wants 0..a few
        Color e = m.HasProperty("_EmissiveColor") ? m.GetColor("_EmissiveColor") : Color.black;
        float mx = Mathf.Max(e.r, Mathf.Max(e.g, e.b));
        if (mx > 0.001f)
        {
            float k = mx > 4f ? Mathf.Min(4f, mx / 3000f) / mx : 1f;
            if (mx > 4f && mx < 3000f * 0.05f) k = Mathf.Min(1f, 4f / mx);   // small values (scripts using x40 etc.): just clamp
            m.SetColor("_EmissionColor", new Color(e.r * k, e.g * k, e.b * k, 1f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        // HDRP unlit colours are luminance too (often x350): bring them back to 0..1
        if (m.HasProperty("_BaseColor"))
        {
            Color c = m.GetColor("_BaseColor");
            float cm = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
            if (cm > 4f) m.SetColor("_BaseColor", new Color(c.r / cm * 2f, c.g / cm * 2f, c.b / cm * 2f, c.a));
        }
    }

    static float F(Material m, string n) { return m.HasProperty(n) ? m.GetFloat(n) : 0f; }

    static void Copy(Material m, string from, string to)
    {
        if (!m.HasProperty(to) || !m.HasProperty(from)) return;
        Texture t = m.GetTexture(from);
        if (t && !m.GetTexture(to)) { m.SetTexture(to, t); m.SetTextureScale(to, m.GetTextureScale(from)); m.SetTextureOffset(to, m.GetTextureOffset(from)); }
    }
}

/// <summary>HDRP's near-focus blur has no URP equivalent (URP Gaussian blur only blurs the far side): writes go here.</summary>
public static class DofCompat { public static UnityEngine.Rendering.FloatParameter nearFocus = new UnityEngine.Rendering.FloatParameter(0f); }
