// Makes the HDRP-built scenes look right on URP (which VR needs). Creates itself; no scene setup.
//  - Light levels: HDRP uses real-world units (sun ~100,000 lux, lamps in lumens). Each frame the scripts' values
//    are kept as they wrote them and only the rendered value is scaled to URP's range, so their light code
//    (fades, flashes, day/night) keeps working unchanged.
//  - Sky, ambient light and fog per scene (HDRP's sky and volumetric fog do not exist in URP).
//  - Water: HDRP water surfaces become a glossy URP water plane.
//  - Terrains get the URP terrain material; cameras get URP post-processing (tonemapping, bloom).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-32000)]
public class URPBridge : MonoBehaviour
{
    public static URPBridge Instance { get; private set; }

    class Look
    {
        public Color skyTint, ground, ambientSky, ambientEquator, ambientGround, fog;
        public float exposure = 1.2f, atmosphere = 1f, fogDensity = 0.004f, sunScale = 1f, postExposure = 0f, saturation = 5f, bloom = 0.6f;
    }

    static Look LookFor(string scene)
    {
        string s = scene.ToLowerInvariant();
        var l = new Look
        {
            skyTint = new Color(0.5f, 0.55f, 0.62f), ground = new Color(0.37f, 0.35f, 0.33f),
            ambientSky = new Color(0.55f, 0.62f, 0.72f), ambientEquator = new Color(0.45f, 0.47f, 0.45f),
            ambientGround = new Color(0.22f, 0.2f, 0.17f), fog = new Color(0.62f, 0.68f, 0.74f)
        };
        if (s.Contains("sunset") || s.Contains("shore"))
        { l.skyTint = new Color(0.75f, 0.5f, 0.38f); l.ambientSky = new Color(0.78f, 0.6f, 0.5f); l.ambientEquator = new Color(0.7f, 0.5f, 0.38f); l.fog = new Color(0.9f, 0.66f, 0.5f); l.fogDensity = 0.0025f; l.exposure = 1.3f; }
        else if (s.Contains("church"))
        { l.skyTint = new Color(0.3f, 0.35f, 0.5f); l.exposure = 0.7f; l.ambientSky = new Color(0.42f, 0.45f, 0.58f); l.ambientEquator = new Color(0.36f, 0.34f, 0.38f); l.ambientGround = new Color(0.2f, 0.17f, 0.15f); l.fog = new Color(0.2f, 0.22f, 0.3f); l.fogDensity = 0.006f; l.postExposure = 0.55f; }
        else if (s.Contains("temple") || s.Contains("ruin"))
        { l.skyTint = new Color(0.4f, 0.45f, 0.6f); l.exposure = 0.9f; l.ambientSky = new Color(0.55f, 0.6f, 0.75f); l.ambientEquator = new Color(0.45f, 0.45f, 0.5f); l.ambientGround = new Color(0.22f, 0.2f, 0.2f); l.fog = new Color(0.35f, 0.4f, 0.5f); l.fogDensity = 0.003f; l.postExposure = 1.1f; }
        else if (s.Contains("ice"))
        { l.skyTint = new Color(0.55f, 0.65f, 0.8f); l.ground = new Color(0.8f, 0.85f, 0.9f); l.ambientSky = new Color(0.7f, 0.8f, 0.95f); l.ambientEquator = new Color(0.65f, 0.72f, 0.8f); l.ambientGround = new Color(0.6f, 0.65f, 0.7f); l.fog = new Color(0.8f, 0.86f, 0.93f); l.fogDensity = 0.006f; l.sunScale = 0.8f; }
        else if (s.Contains("pond") || s.Contains("forest") || s.Contains("glade") || s.Contains("river"))
        { l.skyTint = new Color(0.45f, 0.55f, 0.62f); l.ambientSky = new Color(0.5f, 0.6f, 0.66f); l.ambientEquator = new Color(0.36f, 0.42f, 0.34f); l.ambientGround = new Color(0.16f, 0.17f, 0.12f); l.fog = new Color(0.58f, 0.65f, 0.66f); l.fogDensity = 0.007f; l.saturation = 10f; }
        return l;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)) return;
        var go = new GameObject("URPBridge");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<URPBridge>();
        go.AddComponent<URPBridgeLate>();
    }

    void OnEnable() { SceneManager.sceneLoaded += OnScene; }
    void OnDisable() { SceneManager.sceneLoaded -= OnScene; }
    void Start() { OnScene(SceneManager.GetActiveScene(), LoadSceneMode.Single); }

    Material sky, water;
    Volume post;
    Look look;

    void OnScene(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        look = LookFor(scene.name);

        // Sky and ambient light
        // HDRP draws its sky from volumes, so the scenes' own skybox settings are not meant for URP: always use ours
        {
            if (!sky) sky = new Material(Shader.Find("Skybox/Procedural"));
            sky.SetColor("_SkyTint", look.skyTint);
            sky.SetColor("_GroundColor", look.ground);
            sky.SetFloat("_Exposure", look.exposure);
            sky.SetFloat("_AtmosphereThickness", look.atmosphere);
            sky.SetFloat("_SunSize", 0.035f);
            RenderSettings.skybox = sky;
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = look.ambientSky;
        RenderSettings.ambientEquatorColor = look.ambientEquator;
        RenderSettings.ambientGroundColor = look.ambientGround;
        RenderSettings.reflectionIntensity = 0.8f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = look.fogDensity;
        RenderSettings.fogColor = look.fog;
        Light sun = RenderSettings.sun;
        if (sun == null)
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (l.type == LightType.Directional) { sun = l; break; }
        if (sun != null) RenderSettings.sun = sun;

        // Terrains
        Shader terrainLit = Shader.Find("Universal Render Pipeline/Terrain/Lit");
        foreach (var t in FindObjectsByType<Terrain>(FindObjectsInactive.Include))
        {
            var m = t.materialTemplate;
            if (terrainLit && (m == null || m.shader == null || !m.shader.name.StartsWith("Universal Render Pipeline/Terrain")))
                t.materialTemplate = new Material(terrainLit) { name = "URP Terrain" };
            t.drawInstanced = true;
        }

        // Water: objects that had an HDRP water surface (now a missing script)
        foreach (var go in scene.GetRootGameObjects())
            foreach (var tr in go.GetComponentsInChildren<Transform>(true))
            {
                string n = tr.name.ToLowerInvariant();
                if (!(n.Contains("water") || n.Contains("pond") || n.Contains("sea") || n.Contains("ocean") || n.Contains("lake") || n.Contains("river"))) continue;
                if (tr.GetComponent<Renderer>() || tr.GetComponent<UnityEngine.Rendering.HighDefinition.WaterSurface>()) continue;
                bool hadWater = false;
                foreach (var c in tr.GetComponents<Component>()) if (c == null) { hadWater = true; break; }
                if (!hadWater) continue;
                AddWater(tr, n);
            }

        // Cameras: URP post-processing on
        foreach (var cam in FindObjectsByType<Camera>(FindObjectsInactive.Include))
        {
            var d = cam.GetUniversalAdditionalCameraData();
            if (d != null && cam.targetTexture == null) { d.renderPostProcessing = true; d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; }
            if (cam.clearFlags == CameraClearFlags.Nothing || cam.clearFlags == CameraClearFlags.Depth) continue;
            if (cam.targetTexture == null) cam.clearFlags = CameraClearFlags.Skybox;
        }

        // Base grade (their scenes' HDRP volumes don't apply in URP)
        if (!post)
        {
            var g = new GameObject("URP Base Grade");
            DontDestroyOnLoad(g);
            post = g.AddComponent<Volume>();
            post.isGlobal = true; post.priority = -10f;
            post.sharedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            post.sharedProfile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            post.sharedProfile.Add<Bloom>(true);
            post.sharedProfile.Add<ColorAdjustments>(true);
        }
        post.sharedProfile.TryGet(out Bloom b); b.intensity.Override(look.bloom); b.threshold.Override(1.1f);
        post.sharedProfile.TryGet(out ColorAdjustments ca); ca.postExposure.Override(look.postExposure); ca.saturation.Override(look.saturation); ca.contrast.Override(8f);
        DynamicGI.UpdateEnvironment();
    }

    void AddWater(Transform tr, string n)
    {
        if (!water)
        {
            water = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "URP Water" };
            water.SetColor("_BaseColor", new Color(0.1f, 0.22f, 0.24f, 0.82f));
            water.SetFloat("_Smoothness", 0.96f); water.SetFloat("_Metallic", 0.1f);
            water.SetFloat("_Surface", 1f); water.SetFloat("_Blend", 0f);
            water.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); water.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            water.SetFloat("_ZWrite", 0f); water.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            water.SetOverrideTag("RenderType", "Transparent"); water.renderQueue = 3000;
        }
        bool infinite = n.Contains("sea") || n.Contains("ocean") || tr.lossyScale.x < 4f;
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.name = "URP Water Plane";
        q.transform.SetParent(tr, false);
        q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        if (infinite) { q.transform.SetParent(null, true); q.transform.localScale = new Vector3(3000f, 3000f, 1f); q.transform.SetParent(tr, true); }
        var r = q.GetComponent<MeshRenderer>();
        r.sharedMaterial = water; r.shadowCastingMode = ShadowCastingMode.Off;
        tr.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.WaterSurface>();
    }

    // ------------------------------------------------------------------ light levels

    readonly Dictionary<Light, float> raw = new Dictionary<Light, float>(), shown = new Dictionary<Light, float>();
    readonly List<Light> buf = new List<Light>();

    // Before every other script: give the scripts back the value they set (in HDRP units)
    void Update()
    {
        buf.Clear(); buf.AddRange(shown.Keys);
        foreach (var l in buf)
        {
            if (!l) { raw.Remove(l); shown.Remove(l); continue; }
            if (Mathf.Approximately(l.intensity, shown[l])) l.intensity = raw[l];
        }
    }

    // Cameras made later by cut-scenes still clear to HDRP's flat colour: show the sky instead.
    // Particle effects whose material lost its texture in the HDRP -> URP switch draw as grey squares: give them a soft dot.
    float fixTimer; Texture2D dot;
    void FixLate()
    {
        foreach (var c in Camera.allCameras)
            if (c.targetTexture == null && c.clearFlags == CameraClearFlags.SolidColor && c.cameraType == CameraType.Game) c.clearFlags = CameraClearFlags.Skybox;
        fixTimer -= Time.unscaledDeltaTime;
        if (fixTimer > 0f) return;
        fixTimer = 0.5f;
        foreach (var r in FindObjectsByType<ParticleSystemRenderer>(FindObjectsInactive.Exclude))
        {
            var m = r.sharedMaterial;
            if (!m) continue;
            // additive glow (fire, sparks, glow, black-background smoke): URP pulls these toward the fog colour -> grey squares in fog
            if (m.shader && m.shader.name.StartsWith("Universal Render Pipeline/Particles") && m.HasProperty("_DstBlend") && m.GetFloat("_DstBlend") == (float)BlendMode.One && !m.name.StartsWith("FX_Distortion"))
            {
                if (!noFog.TryGetValue(m, out var nf) || !nf)
                {
                    if (!noFogShader) noFogShader = Shader.Find("Chronicles/AdditiveNoFog");
                    if (!noFogShader) goto skipNoFog;
                    nf = new Material(noFogShader) { name = m.name + " (nofog)", renderQueue = Mathf.Max(3000, m.renderQueue) };
                    var tx = m.GetTexture("_BaseMap"); nf.SetTexture("_BaseMap", tx); nf.SetTextureScale("_BaseMap", m.GetTextureScale("_BaseMap")); nf.SetTextureOffset("_BaseMap", m.GetTextureOffset("_BaseMap"));
                    if (m.HasProperty("_BaseColor")) nf.SetColor("_BaseColor", m.GetColor("_BaseColor"));
                    noFog[m] = nf;
                }
                r.sharedMaterial = nf; continue;
            }
            skipNoFog:
            if (m.name.EndsWith("(dot)") || m.name.EndsWith("(nofog)")) continue;
            if (m.name.StartsWith("FX_Distortion"))   // HDRP heat-distortion has no URP twin: draw a faint shock ring instead of grey squares
            {
                if (!ringMat)
                {
                    if (!particleShader) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    ringMat = new Material(particleShader) { name = "FX_Distortion ring (dot)" };
                    var rt = Ring(); ringMat.SetTexture("_BaseMap", rt); ringMat.mainTexture = rt; ringMat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.85f, 0.35f));
                    ringMat.SetFloat("_Surface", 1f); ringMat.SetFloat("_Blend", 2f); ringMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); ringMat.SetFloat("_DstBlend", (float)BlendMode.One);
                    ringMat.SetFloat("_ZWrite", 0f); ringMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); ringMat.renderQueue = 3000;
                }
                r.sharedMaterial = ringMat; continue;
            }
            bool noTex = (m.HasProperty("_BaseMap") && !m.GetTexture("_BaseMap")) && (!m.HasProperty("_MainTex") || !m.GetTexture("_MainTex"));
            string sn = m.shader ? m.shader.name : "";
            if (sn == "Sprites/Default" && !m.mainTexture) noTex = true;   // white squares
            bool broken = sn == "" || sn.Contains("InternalError") || !(sn.StartsWith("Universal Render Pipeline") || sn.StartsWith("Chronicles") || sn.StartsWith("Sprites") || sn.StartsWith("Shader Graphs") || sn.StartsWith("Vefects"));
            bool opaque = m.HasProperty("_Surface") && m.GetFloat("_Surface") < 0.5f && m.renderQueue < 2900;
            // particles drawn with the mesh Lit / Unlit shaders ignore each particle's colour and fade -> solid white squares
            if (!broken && !opaque && !noTex && (sn == "Universal Render Pipeline/Lit" || sn == "Universal Render Pipeline/Unlit" || sn == "Universal Render Pipeline/Simple Lit"))
            {
                if (!asParticle.TryGetValue(m, out var pm) || !pm)
                {
                    if (!particleShader) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                    pm = new Material(particleShader) { name = m.name + " (dot)" };
                    pm.SetTexture("_BaseMap", m.GetTexture("_BaseMap")); pm.mainTexture = m.GetTexture("_BaseMap");
                    if (m.HasProperty("_BaseColor")) pm.SetColor("_BaseColor", m.GetColor("_BaseColor"));
                    float src = m.HasProperty("_SrcBlend") ? m.GetFloat("_SrcBlend") : (float)BlendMode.SrcAlpha, dst = m.HasProperty("_DstBlend") ? m.GetFloat("_DstBlend") : (float)BlendMode.OneMinusSrcAlpha;
                    bool add = dst == (float)BlendMode.One;
                    pm.SetFloat("_Surface", 1f); pm.SetFloat("_Blend", add ? 2f : 0f);
                    pm.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); pm.SetFloat("_DstBlend", add ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                    pm.SetFloat("_ZWrite", 0f); pm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); pm.renderQueue = m.renderQueue >= 3000 ? m.renderQueue : 3000;
                    asParticle[m] = pm;
                }
                r.sharedMaterial = pm; continue;
            }
            if (!noTex && !broken && !opaque) continue;
            if (!dot) dot = SoftDot();
            var fixedM = broken ? new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) : new Material(m);
            fixedM.name = m.name + " (dot)";
            fixedM.SetTexture("_BaseMap", dot); fixedM.mainTexture = dot;
            if (!noTex && !broken) fixedM.SetTexture("_BaseMap", m.GetTexture("_BaseMap"));   // keep its texture, only make it see-through
            if (broken || opaque)
            {
                fixedM.SetFloat("_Surface", 1f); fixedM.SetFloat("_Blend", 2f);
                fixedM.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); fixedM.SetFloat("_DstBlend", (float)BlendMode.One);
                fixedM.SetFloat("_ZWrite", 0f); fixedM.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); fixedM.renderQueue = 3000;
            }
            r.sharedMaterial = fixedM;
        }
    }

    static readonly System.Collections.Generic.Dictionary<Material, Material> asParticle = new System.Collections.Generic.Dictionary<Material, Material>();
    static Shader particleShader, noFogShader; static Material ringMat;
    static readonly Dictionary<Material, Material> noFog = new Dictionary<Material, Material>();
    static Texture2D Ring()
    {
        const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "ShockRing" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        { float d = new Vector2(x + 0.5f - n / 2f, y + 0.5f - n / 2f).magnitude / (n / 2f); float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.14f); px[y * n + x] = new Color32(255, 255, 255, (byte)(a * a * 255)); }
        t.SetPixels32(px); t.Apply(); return t;
    }

    static Texture2D SoftDot()
    {
        const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftDot" };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy)); a = a * a * (3f - 2f * a);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        t.SetPixels32(px); t.Apply(); return t;
    }

    // After every other script: show a URP-scaled value
    public void Convert()
    {
        FixLate();
        foreach (var l in Light.GetLights(LightType.Directional, 0)) Scale(l);
        foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude)) if (l.type != LightType.Directional) Scale(l);
    }

    void Scale(Light l)
    {
        float v = l.intensity;
        if (shown.TryGetValue(l, out float s) && Mathf.Approximately(v, s)) return;
        float u;
        if (l.type == LightType.Directional)
            u = v > 20f ? Mathf.Clamp(v / 38000f, 0f, 3f) * look.sunScale : v;   // lux -> URP
        else
        {
            float cd = v;
            if (l.lightUnit == LightUnit.Lumen) cd = l.type == LightType.Spot ? v / Mathf.PI : v / (4f * Mathf.PI);
            else if (l.lightUnit == LightUnit.Ev100) cd = Mathf.Pow(2f, v - 3f);
            u = cd > 30f ? Mathf.Clamp(cd / 900f, 0f, 12f) : cd;
        }
        raw[l] = v; shown[l] = u; l.intensity = u;
    }
}

[DefaultExecutionOrder(32000)]
public class URPBridgeLate : MonoBehaviour
{
    void LateUpdate() { if (URPBridge.Instance) URPBridge.Instance.Convert(); }
}
