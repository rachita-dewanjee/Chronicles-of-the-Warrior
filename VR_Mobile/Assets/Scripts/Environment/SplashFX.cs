using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Photo-style water splash: stretched droplet spray thrown up and out, a rising crown, a low mist puff and an HDRP
// ring deformer on the surface. SplashFX.Burst(pos, power) on landings, dashes, hits and kicks in water.
public static class SplashFX
{
    static Material drop, mist;
    public static float WaterHeight = float.NaN;   // set by WaterRipples in the scene; NaN = no water

    static Texture2D dot;
    public static Texture2D SoftDot()   // round, soft-edged sprite so particles read as droplets, not squares
    {
        if (dot) return dot; const int N = 32; dot = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float d = new Vector2(x - N / 2f + 0.5f, y - N / 2f + 0.5f).magnitude / (N / 2f); float a = Mathf.Clamp01(1f - d); dot.SetPixel(x, y, new Color(1, 1, 1, a * a)); }
        dot.Apply(); return dot;
    }
    public static Material DropMaterial => M(ref drop, new Color(0.85f, 0.92f, 0.95f), 0.75f);

    static Material M(ref Material m, Color c, float a)
    {
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); m.SetFloat("_Surface", 1f); m.SetFloat("_BlendMode", 0f); m.SetFloat("_DoubleSidedEnable", 1f);
        m.SetFloat("_EnableBlendModePreserveSpecularLighting", 0f); m.SetColor("_BaseColor", new Color(c.r, c.g, c.b, a)); m.SetFloat("_Smoothness", 0.95f);
        m.SetTexture("_BaseMap", SoftDot()); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ENABLE_FOG_ON_TRANSPARENT"); m.renderQueue = 3000; UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(m); return m;
    }

    static ParticleSystem PS(string n, Vector3 at, Material mat, float life, Vector2 speed, Vector2 size, float grav, float angle, bool stretch)
    {
        var ps = new GameObject(n).AddComponent<ParticleSystem>(); ps.Stop(); ps.transform.SetPositionAndRotation(at, Quaternion.Euler(-90f, 0f, 0f));
        var m = ps.main; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life); m.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y); m.gravityModifier = grav; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 800;
        var e = ps.emission; e.rateOverTime = 0f; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angle; sh.radius = 0.25f;
        var col = ps.colorOverLifetime; col.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }); col.color = g;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (stretch) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1.5f; }
        Object.Destroy(ps.gameObject, life + 1f); return ps;
    }

    public static void Burst(Vector3 pos, float power = 1f)
    {
        if (float.IsNaN(WaterHeight) || pos.y > WaterHeight + 0.4f || pos.y < WaterHeight - 1.5f) return;
        var at = new Vector3(pos.x, WaterHeight, pos.z);
        var dm = M(ref drop, new Color(0.85f, 0.92f, 0.95f), 0.75f); var mm = M(ref mist, new Color(0.95f, 0.97f, 1f), 0.25f);
        PS("Splash Droplets", at, dm, 1.1f, new Vector2(2.5f, 6.5f) * power, new Vector2(0.015f, 0.05f), 1.6f, 55f, true).Emit((int)(220 * power));
        PS("Splash Crown", at, dm, 0.6f, new Vector2(1.5f, 3.5f) * power, new Vector2(0.03f, 0.08f), 1.2f, 20f, true).Emit((int)(90 * power));
        PS("Splash Mist", at + Vector3.up * 0.1f, mm, 0.9f, new Vector2(0.2f, 0.8f), new Vector2(0.4f, 0.9f) * power, -0.02f, 80f, false).Emit((int)(14 * power));
        if (PondSurface.Active) { PondSurface.Active.Ring(at, 1.5f * power); PondSurface.Active.Ring(at, 0.9f * power); }
        var ring = new GameObject("Splash Ring").AddComponent<WaterDeformer>(); ring.type = WaterDeformerType.Sphere; ring.transform.position = at;
        ring.regionSize = Vector2.one * 0.8f; ring.amplitude = 0.12f * power; ring.gameObject.AddComponent<SplashRing>().power = power;
    }
}

public class SplashRing : MonoBehaviour
{
    public float power = 1f; float t; WaterDeformer d;
    void Start() => d = GetComponent<WaterDeformer>();
    void Update() { t += Time.deltaTime; float u = t / 1.1f; if (u >= 1f) { Destroy(gameObject); return; } d.regionSize = Vector2.one * Mathf.Lerp(0.8f, 4.5f * power, u); d.amplitude = 0.12f * power * (1f - u); }
}
