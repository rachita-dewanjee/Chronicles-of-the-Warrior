using UnityEngine;
using UnityEngine.Rendering;

// Transparent effect material that works in both URP and HDRP (rain, snow, splashes, lightning).
public static class FxMaterial
{
    // Takes a configured URP particle material and returns an HDRP equivalent when HDRP is active
    public static Material ToPipeline(Material urp, bool additive)
    {
        bool hdrp = GraphicsSettings.currentRenderPipeline && GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("HDRenderPipeline");
        if (!hdrp || !urp) return urp;
        return Create(urp.HasProperty("_BaseMap") ? urp.GetTexture("_BaseMap") : null, urp.HasProperty("_BaseColor") ? urp.GetColor("_BaseColor") : Color.white, additive);
    }

    public static Material Create(Texture tex, Color color, bool additive)
    {
        bool hdrp = GraphicsSettings.currentRenderPipeline && GraphicsSettings.currentRenderPipeline.GetType().Name.Contains("HDRenderPipeline");
        if (!hdrp)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            if (tex) m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f); m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha)); m.SetInt("_ZWrite", 0);
            m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            return m;
        }
        var h = new Material(Shader.Find("HDRP/Unlit"));
        // HDRP unlit colours are physical luminance: scale up so effects read in ~100k-lux daylight exposure
        const float k = 350f;   // 6000 bloomed into glowing orbs once storm exposure brightened the frame
        if (tex) h.SetTexture("_UnlitColorMap", tex); h.SetColor("_UnlitColor", new Color(color.r * k, color.g * k, color.b * k, color.a));
        h.SetFloat("_SurfaceType", 1f); h.SetFloat("_BlendMode", additive ? 1f : 0f);
        h.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); h.EnableKeyword(additive ? "_BLENDMODE_ADD" : "_BLENDMODE_ALPHA");
        h.EnableKeyword("_ENABLE_FOG_ON_TRANSPARENT");
        h.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); h.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        h.SetInt("_AlphaSrcBlend", (int)BlendMode.One); h.SetInt("_AlphaDstBlend", (int)BlendMode.OneMinusSrcAlpha);
        h.SetInt("_ZWrite", 0); h.SetInt("_ZTestDepthEqualForOpaque", (int)CompareFunction.LessEqual);
        h.SetInt("_CullMode", (int)CullMode.Off); h.renderQueue = 3000;
        return h;
    }
}
