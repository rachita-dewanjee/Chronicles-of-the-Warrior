using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Rain on the pond: expanding raindrop rings (flat flipbook particles on the HDRP WaterSurface: a bright crest with
// trailing rings that widens and fades, like sky light caught on the ripple fronts) + the WaterSurface's own fine
// ripple band for the wind-shiver between drops.
public class RainRipples : MonoBehaviour
{
    public float radiusX = 17f, radiusZ = 11f;   // spawn ellipse (pond interior)
    public float dropsPerSecond = 300f;
    public Color tint = new Color(0.55f, 0.62f, 0.68f);
    public float opacity = 1f, brightness = 1f;
    static Texture2D sheet; ParticleSystem rings; Vector3 center; float acc;
    void Drop(float age01 = 0f)
    {
        float a = Random.value * Mathf.PI * 2f, rr = Mathf.Sqrt(Random.value);
        var ep = new ParticleSystem.EmitParams { position = center + new Vector3(Mathf.Cos(a) * radiusX * rr, 0f, Mathf.Sin(a) * radiusZ * rr), applyShapeToPosition = false };
        float life = Random.Range(1.1f, 1.8f); ep.startLifetime = life; ep.startSize = Random.value < 0.25f ? Random.Range(2.2f, 3.2f) : Random.Range(1.2f, 2f);
        rings.Emit(ep, 1);
    }
    void Update()
    {
        if (!rings) return; acc += dropsPerSecond * Time.deltaTime;
        while (acc >= 1f) { acc -= 1f; Drop(); }
    }
    const int Tiles = 4, Cell = 256;

    static Texture2D nrm;
    // Flipbook of raindrop ripples as NORMALS (no colour): a lead crest + trailing wavelets that widen and flatten out.
    // Alpha = a faint mask so the patch only exists where the water is disturbed.
    static Texture2D Sheet()
    {
        if (sheet) return sheet; int N = Tiles * Cell;
        sheet = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp };
        nrm = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp };
        var pa = new Color[N * N]; var pn = new Color[N * N];
        for (int f = 0; f < Tiles * Tiles; f++)
        {
            float u = f / (Tiles * Tiles - 1f), front = Mathf.Lerp(0.1f, 0.92f, 1f - (1f - u) * (1f - u)), fade = Mathf.Pow(1f - u, 1.6f);
            float lambda = 0.11f + 0.08f * front;                                     // wavelength grows as the ring spreads
            int ox = (f % Tiles) * Cell, oy = (Tiles - 1 - f / Tiles) * Cell;
            for (int y = 0; y < Cell; y++) for (int x = 0; x < Cell; x++)
            {
                float a = (x + 0.5f) / Cell * 2f - 1f, b = (y + 0.5f) / Cell * 2f - 1f, r = Mathf.Sqrt(a * a + b * b) + 1e-4f;
                float d = (front - r) / lambda;                                       // crests behind the front only
                float env = d < 0f ? Mathf.Exp(-d * d * 6f) : Mathf.Exp(-d * 0.55f);   // sharp leading edge, decaying wake
                env *= fade * Mathf.Clamp01((1f - r) * 6f) * Mathf.Clamp01(r * 12f);
                float slope = Mathf.Cos(d * Mathf.PI * 2f) * env;                     // dh/dr of a sine wave train
                var n = new Vector3(-slope * a / r, -slope * b / r, 0.35f).normalized;
                int i = (oy + y) * N + ox + x;
                pn[i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                float sl = Mathf.Clamp(slope, -1f, 1f);   // crest side facing the sky -> light sheen, back side -> dark trough
                pa[i] = sl > 0f ? new Color(0.85f, 0.9f, 0.95f, Mathf.Clamp01(sl * 1.8f)) : new Color(0.0f, 0.015f, 0.02f, Mathf.Clamp01(-sl * 1.4f));
            }
        }
        sheet.SetPixels(pa); sheet.Apply(true); nrm.SetPixels(pn); nrm.Apply(true); return sheet;
    }
    void Start()
    {
        var surf = GetComponent<WaterSurface>() ?? FindAnyObjectByType<WaterSurface>(); if (!surf) { enabled = false; return; }
        surf.ripples = true; surf.ripplesWindSpeed = 4f; surf.ripplesChaos = 1f;   // fine shiver between drops

        // alpha-blended ripple shading: light crests + dark troughs over the mirror water (no white outlines)
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); Sheet();
        m.SetFloat("_Surface", 1f); m.SetFloat("_BlendMode", 0f); m.SetTexture("_BaseMap", sheet); m.SetColor("_BaseColor", new Color(brightness, brightness, brightness, opacity));
        HDMaterial.ValidateMaterial(m);

        var ps = new GameObject("Rain Drop Rings").AddComponent<ParticleSystem>(); ps.Stop();
        ps.transform.SetParent(transform, false); ps.transform.position = surf.transform.position + Vector3.up * 0.04f;
        ps.transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // circle shape lies flat on the water
        var mm = ps.main; mm.loop = true; mm.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.8f); mm.startSpeed = 0f;
        mm.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.5f); mm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        mm.maxParticles = 800; mm.simulationSpace = ParticleSystemSimulationSpace.World; mm.scalingMode = ParticleSystemScalingMode.Shape;
        var em = ps.emission; em.rateOverTime = 0f;   // drops are emitted by hand at points inside the pond (see Update)
        var sh = ps.shape; sh.enabled = false;
        var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = Tiles; ts.numTilesY = Tiles; ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.sharedMaterial = m;
        
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        ps.Play(); rings = ps; center = ps.transform.position; for (int i = 0; i < 200; i++) Drop(Random.value);   // pond already rippling at start
    }
}
