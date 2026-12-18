using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Procedural engraved-bronze morning star (spiked ball on a ringed haft), built along a given axis.
// Replaces the staff's look; the staff's grip / animation / hitbox logic stays as is.
public static class MorningStar
{
    static Material metal, headMetal, darkMetal; static Mesh cone; static Texture2D engAlb, engNrm, engMask;

    // Procedural engraving: ringed bands, scrolling filigree and oval cartouches cut into aged bronze with dark patina in the grooves.
    static void Engraving()
    {
        if (engAlb) return; const int N = 512; var h = new float[N * N]; var rnd = new System.Random(3);
        float Noise(float x, float y) => Mathf.PerlinNoise(x, y);
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            float u = x / (float)N, v = y / (float)N, g = 0f;
            float band = Mathf.Abs(Mathf.Repeat(v * 4f, 1f) - 0.5f); if (band > 0.46f) g = 1f;                                   // band borders
            float cu = Mathf.Repeat(u * 2f, 1f) - 0.5f, cv = Mathf.Repeat(v * 4f, 1f) - 0.5f;                                      // cartouche per cell
            float e = Mathf.Sqrt(cu * cu / 0.09f + cv * cv / 0.16f); if (Mathf.Abs(e - 0.85f) < 0.06f) g = 1f;
            if (e < 0.6f) { float fig = Noise(cu * 9f + 11f, cv * 6f + 3f); if (fig > 0.58f && Mathf.Abs(cu) < 0.12f) g = Mathf.Max(g, 0.7f); }   // little engraved figure
            else if (band < 0.44f) { float s = Mathf.Sin(u * 50f + Mathf.Sin(v * 37f) * 2.4f) * Mathf.Sin(v * 44f + Mathf.Cos(u * 31f) * 2f); if (Mathf.Abs(s) < 0.09f) g = Mathf.Max(g, 0.8f); }   // filigree scrolls
            h[y * N + x] = 1f - g * 0.9f - Noise(u * 40f, v * 40f) * 0.08f;
        }
        engAlb = new Texture2D(N, N, TextureFormat.RGBA32, true); engNrm = new Texture2D(N, N, TextureFormat.RGBA32, true, true); engMask = new Texture2D(N, N, TextureFormat.RGBA32, true, true);
        var ca = new Color[N * N]; var cn = new Color[N * N]; var cm = new Color[N * N];
        for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
        {
            int i = y * N + x; float hv = h[i], dx = h[y * N + (x + 1) % N] - h[y * N + (x + N - 1) % N], dy = h[((y + 1) % N) * N + x] - h[((y + N - 1) % N) * N + x];
            var n = new Vector3(-dx * 3f, -dy * 3f, 1f).normalized; cn[i] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            float wear = Mathf.PerlinNoise(x * 0.02f, y * 0.02f), groove = 1f - hv;
            var bronze = Color.Lerp(new Color(0.72f, 0.6f, 0.38f), new Color(0.55f, 0.48f, 0.34f), wear);
            ca[i] = Color.Lerp(bronze, new Color(0.07f, 0.065f, 0.05f), Mathf.Clamp01(groove * 1.3f));                           // patina in the cuts
            cm[i] = new Color(Mathf.Lerp(0.6f, 0.1f, groove), 1f, 0f, Mathf.Lerp(0.5f, 0.15f, groove) * (0.75f + wear * 0.3f)); // mask: metallic, AO, -, smoothness
        }
        engAlb.SetPixels(ca); engAlb.Apply(); engNrm.SetPixels(cn); engNrm.Apply(); engMask.SetPixels(cm); engMask.Apply();
    }
    static Material Engraved(Vector2 tiling)
    {
        Engraving(); var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", engAlb); m.SetTexture("_BumpMap", engNrm); m.SetFloat("_NormalScale", 1.4f);
        m.SetTexture("_MaskMap", engMask); m.SetFloat("_MetallicRemapMax", 1f); m.SetFloat("_SmoothnessRemapMax", 1f);
        m.SetTextureScale("_BaseMap", tiling); HDMaterial.ValidateMaterial(m); return m;
    }

    static Material Lit(Color c, float metallic, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
        HDMaterial.ValidateMaterial(m); return m;
    }

    static Mesh Cone()
    {
        if (cone) return cone; const int n = 10; var v = new Vector3[n + 2]; var t = new int[n * 6];
        for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2f / n; v[i] = new Vector3(Mathf.Cos(a) * 0.5f, 0f, Mathf.Sin(a) * 0.5f); }
        v[n] = Vector3.up; v[n + 1] = Vector3.zero;
        for (int i = 0; i < n; i++) { int j = (i + 1) % n; t[i * 6] = i; t[i * 6 + 1] = n; t[i * 6 + 2] = j; t[i * 6 + 3] = j; t[i * 6 + 4] = n + 1; t[i * 6 + 5] = i; }
        cone = new Mesh { name = "Spike", vertices = v, triangles = t }; cone.RecalculateNormals(); cone.RecalculateBounds(); return cone;
    }

    static Transform Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat, Quaternion rot = default)
    {
        var g = GameObject.CreatePrimitive(type); Object.Destroy(g.GetComponent<Collider>()); g.name = "MS " + type;
        g.transform.SetParent(parent, false); g.transform.localPosition = localPos; g.transform.localRotation = rot == default ? Quaternion.identity : rot; g.transform.localScale = scale;
        g.GetComponent<MeshRenderer>().sharedMaterial = mat; return g.transform;
    }

    // Builds the weapon: pommel at `butt`, head toward `tipDir`. Local +Y of the returned root runs pommel -> head.
    public static Transform Build(Vector3 butt, Vector3 tipDir, float length = 1.05f)
    {
        if (!engAlb || !metal) { engAlb = null; metal = Engraved(new Vector2(1f, 3f)); } if (!headMetal) headMetal = Engraved(new Vector2(2f, 1f));   /* Unity-null check: statics survive play-mode restarts but the objects do not */       // aged engraved bronze
        if (!darkMetal) darkMetal = Lit(new Color(0.24f, 0.2f, 0.14f), 0.5f, 0.25f);
        var root = new GameObject("Morning Star").transform; root.position = butt; root.rotation = Quaternion.FromToRotation(Vector3.up, tipDir);
        float shaftLen = length - 0.2f;
        Part(PrimitiveType.Cylinder, root, Vector3.up * (shaftLen * 0.5f), new Vector3(0.042f, shaftLen * 0.5f, 0.042f), metal);       // haft
        Part(PrimitiveType.Sphere, root, Vector3.up * 0.0f, new Vector3(0.06f, 0.09f, 0.06f), darkMetal);                                  // pommel
        foreach (var y in new[] { 0.05f, 0.3f, 0.34f, shaftLen * 0.62f, shaftLen - 0.02f })                                                 // collar rings
            Part(PrimitiveType.Cylinder, root, Vector3.up * y, new Vector3(0.058f, 0.012f, 0.058f), darkMetal);
        var head = Part(PrimitiveType.Sphere, root, Vector3.up * (shaftLen + 0.08f), Vector3.one * 0.17f, headMetal);
        var sm = Cone(); var rnd = new System.Random(7);
        void Spike(Vector3 d, float len, float w)
        {
            var s = new GameObject("MS Spike"); s.transform.SetParent(root, false);
            s.transform.localPosition = head.localPosition + d * 0.075f; s.transform.localRotation = Quaternion.FromToRotation(Vector3.up, d); s.transform.localScale = new Vector3(w, len, w);
            s.AddComponent<MeshFilter>().sharedMesh = sm; s.AddComponent<MeshRenderer>().sharedMaterial = darkMetal;
        }
        Spike(Vector3.up, 0.16f, 0.035f);                                       // long crown spike
        for (int ring = 0; ring < 3; ring++)
        {
            float lat = (ring - 1) * 40f * Mathf.Deg2Rad; int n = ring == 1 ? 8 : 6;
            for (int i = 0; i < n; i++)
            {
                float lon = (i + ring * 0.5f) * Mathf.PI * 2f / n;
                Spike(new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)), 0.07f, 0.03f);
            }
        }
        return root;
    }
}
