using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Wind-blown leaves: torn off the canopy, tumbling down on the WindZone + gusty noise, landing on the pond and drifting
// across it with the wind before they fade.
public class LeafWind : MonoBehaviour
{
    public float radius = 32f, canopyMin = 7f, canopyMax = 14f, leavesPerSecond = 14f, waterLevel = -0.06f;
    ParticleSystem leaves; float acc;
    void Leaf(bool onWater = false)
    {
        float a = Random.value * Mathf.PI * 2f, rr = Mathf.Sqrt(Random.value) * (onWater ? 17f : radius);
        var pos = new Vector3(Mathf.Cos(a) * rr, onWater ? waterLevel + 0.03f : Random.Range(canopyMin, canopyMax), Mathf.Sin(a) * rr * (onWater ? 0.65f : 1f));
        leaves.Emit(new ParticleSystem.EmitParams { position = pos, applyShapeToPosition = false, startLifetime = onWater ? Random.Range(8f, 26f) : 26f }, 1);
    }
    void Update() { if (!leaves) return; acc += leavesPerSecond * Time.deltaTime; while (acc >= 1f) { acc -= 1f; Leaf(); } }
    static Texture2D LeafSheet()
    {
        const int C = 64, N = C * 2; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var cols = new[] { new Color(0.36f, 0.45f, 0.12f), new Color(0.62f, 0.5f, 0.12f), new Color(0.55f, 0.2f, 0.08f), new Color(0.42f, 0.3f, 0.12f) };   // green, yellow, red, brown
        var px = new Color[N * N];
        for (int f = 0; f < 4; f++) for (int y = 0; y < C; y++) for (int x = 0; x < C; x++)
        {
            float u = (x + 0.5f) / C * 2f - 1f, v = (y + 0.5f) / C * 2f - 1f;
            float w = 0.42f * Mathf.Sin(Mathf.Clamp01((v + 0.9f) / 1.8f) * Mathf.PI);                       // almond leaf outline
            bool inside = Mathf.Abs(u) < w && v > -0.9f && v < 0.9f, stem = Mathf.Abs(u) < 0.03f && v < -0.75f && v > -1f;
            float vein = Mathf.Abs(u) < 0.025f ? 0.75f : 1f, shade = 0.85f + 0.3f * Mathf.PerlinNoise(x * 0.2f + f * 7f, y * 0.2f);
            var c = cols[f] * vein * shade; c.a = inside || stem ? 1f : 0f;
            px[((f / 2) * C + y) * N + (f % 2) * C + x] = c;
        }
        t.SetPixels(px); t.Apply(true); return t;
    }
    void Start()
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        m.SetTexture("_BaseMap", LeafSheet()); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", 0.35f);
        m.SetFloat("_AlphaCutoffEnable", 1f); m.SetFloat("_AlphaCutoff", 0.5f); m.SetFloat("_DoubleSidedEnable", 1f);
        HDMaterial.ValidateMaterial(m);

        var ps = new GameObject("Wind Leaves").AddComponent<ParticleSystem>(); ps.Stop(); ps.transform.SetParent(transform, false);
        ps.transform.position = new Vector3(0f, (canopyMin + canopyMax) * 0.5f, 0f);
        var mm = ps.main; mm.loop = true; mm.startLifetime = 26f; mm.startSpeed = 0f; mm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.24f);
        mm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f); mm.gravityModifier = 0.045f; mm.maxParticles = 500; mm.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 0f;   // emitted by hand inside the glade (see Update)
        var sh = ps.shape; sh.enabled = false;
        var ef = ps.externalForces; ef.enabled = true; ef.multiplier = 1.6f;                                  // pushed by the scene WindZone
        var nz = ps.noise; nz.enabled = true; nz.strength = 0.9f; nz.frequency = 0.35f; nz.scrollSpeed = 0.4f; nz.damping = true;   // gusts + tumble
        var ro = ps.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.Planes; col.bounce = 0f; col.dampen = 0.85f; col.lifetimeLoss = 0f;
        var plane = new GameObject("Leaf Water Plane").transform; plane.SetParent(transform, false); plane.position = new Vector3(0f, waterLevel + 0.02f, 0f); col.SetPlane(0, plane);
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0f)));   // shrink away (sink) at the end
        var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = 2; ts.numTilesY = 2; ts.frameOverTime = 0f; ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.99f);
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard; r.sharedMaterial = m;   // flat leaves: lie on the water when they land
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play(); leaves = ps; for (int i = 0; i < 90; i++) Leaf(true);   // the pond already has leaves floating on it
    }
}
