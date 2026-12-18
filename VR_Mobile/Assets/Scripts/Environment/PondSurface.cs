using System.Collections.Generic;
using UnityEngine;

// Mirror pond life: a procedural ripple normal map drifting across the surface (keeps planar/RT reflections wobbling),
// plus expanding ring ripples under anything moving through the water (fighters) and on splashes.
public class PondSurface : MonoBehaviour
{
    public float normalStrength = 0.12f, drift = 0.015f, tiling = 16f;
    public static PondSurface Active;
    Material mat; Material ringMat; float level; readonly List<(Transform t, float life)> rings = new();
    readonly Dictionary<Transform, (Vector3 last, float next)> walkers = new();

    void Awake()
    {
        Active = this; var r = GetComponent<Renderer>(); mat = r.material; level = transform.position.y;
        mat.SetColor("_BaseColor", new Color(0.32f, 0.38f, 0.34f, 1f)); mat.SetFloat("_Metallic", 0f); mat.SetFloat("_Smoothness", 0.93f);   // lighter, greenish clear water; still mirror-glossy
        UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(mat);
        
        
        ringMat = new Material(Shader.Find("Universal Render Pipeline/Unlit")); ringMat.SetFloat("_Surface", 1f); ringMat.SetFloat("_BlendMode", 0f);
        ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); ringMat.SetTexture("_BaseMap", RingTex()); ringMat.renderQueue = 3001;
        ringMat.SetColor("_BaseColor", new Color(1, 1, 1, 0.14f)); UnityEngine.Rendering.HighDefinition.HDMaterial.ValidateMaterial(ringMat);
        foreach (var w in FindObjectsByType<WaterRipples>(FindObjectsSortMode.None)) walkers[w.transform] = (w.transform.position, 0f);
    }

    static Texture2D RippleNormal()
    {
        const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat };
        float H(int x, int y) { x = (x + N) % N; y = (y + N) % N; float u = x / (float)N * Mathf.PI * 2, v = y / (float)N * Mathf.PI * 2;
            return Mathf.Sin(u * 3 + Mathf.Sin(v * 2) * 1.5f) * 0.5f + Mathf.Sin(v * 5 + u * 2) * 0.3f + Mathf.Sin((u - v) * 7) * 0.15f; }   // seamless
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float dx = H(x + 1, y) - H(x - 1, y), dy = H(x, y + 1) - H(x, y - 1); var n = new Vector3(-dx * 2f, -dy * 2f, 1f).normalized;
            t.SetPixel(x, y, new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1));
        }
        t.Apply(); return t;
    }

    static Texture2D RingTex()
    {
        const int N = 128; var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float d = new Vector2(x - N / 2f, y - N / 2f).magnitude / (N / 2f);
            float a = Mathf.Exp(-Mathf.Pow((d - 0.82f) / 0.07f, 2)) + 0.4f * Mathf.Exp(-Mathf.Pow((d - 0.6f) / 0.05f, 2));
            t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(a)));
        }
        t.Apply(); return t;
    }

    public void Ring(Vector3 at, float size = 1f)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "Pond Ring";
        q.transform.SetPositionAndRotation(new Vector3(at.x, level + 0.01f, at.z), Quaternion.Euler(90, 0, 0)); q.transform.localScale = Vector3.one * 0.3f;
        var r = q.GetComponent<Renderer>(); r.sharedMaterial = ringMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rings.Add((q.transform, size));
    }

    void Update()
    {
        
        var b = GetComponent<Renderer>().bounds;
        var keys = new List<Transform>(walkers.Keys);
        foreach (var w in keys)
        {
            if (!w) continue; var (last, next) = walkers[w]; var p = w.position; float sp = (p - last).magnitude / Mathf.Max(Time.deltaTime, 1e-4f);
            bool wet = b.Contains(new Vector3(p.x, b.center.y, p.z)) && p.y < level + 0.3f;
            if (wet && Time.time > next && sp > 0.5f) { Ring(p, sp > 3f ? 1.6f : 1f); next = Time.time + (sp > 3f ? 0.3f : 0.6f); }
            walkers[w] = (p, next);
        }
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            var (tr, size) = rings[i]; if (!tr) { rings.RemoveAt(i); continue; }
            float s = tr.localScale.x + Time.deltaTime * 1.4f * size; tr.localScale = Vector3.one * s;
            float a = Mathf.Clamp01(1f - s / (3.2f * size)); tr.GetComponent<Renderer>().material.SetColor("_BaseColor", new Color(1, 1, 1, 0.14f * a * a));   // fade out as it spreads
            if (a <= 0f) { Destroy(tr.gameObject); rings.RemoveAt(i); }
        }
    }
}
