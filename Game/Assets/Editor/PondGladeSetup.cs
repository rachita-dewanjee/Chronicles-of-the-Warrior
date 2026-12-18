using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

// Light "Pond Glade" scene: copy of the forest scene cut down to an 80 m glade. New small terrain with a big pond basin in
// the centre, the forest's own tree + grass prototypes ringed around it, mirror puddle material + planar reflection probe
// (raster mirror) on top of RT reflections. Knight on the bank, Dark Knight in the water.
public static class PondGladeSetup
{
    const string Src = "Assets/Scenes/KnightRealForest.unity", Dst = "Assets/Scenes/PondGlade.unity";

    static string sunsetWaterJson;
    public static void RunBatch()
    {
        // grab Sunset Shore's water settings first (exact look), then build the glade
        var sun = EditorSceneManager.OpenScene("Assets/Scenes/KnightSunsetShore.unity");
        var sw = Object.FindAnyObjectByType<WaterSurface>(); sunsetWaterJson = sw ? EditorJsonUtility.ToJson(sw) : null;
        try
        {
            AssetDatabase.DeleteAsset(Dst); AssetDatabase.CopyAsset(Src, Dst);
            var scene = EditorSceneManager.OpenScene(Dst);
            var old = Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None); var ot = old.OrderByDescending(t => t.terrainData.size.x).First(); var od = ot.terrainData;
            var oLayers = od.terrainLayers; var oTrees = od.treePrototypes; var oDetails = od.detailPrototypes; var oMat = ot.materialTemplate;
            var k = Object.FindAnyObjectByType<KnightController>().transform; var dk = Object.FindAnyObjectByType<DarkKnightAI>();
            var c = k.position; c.y = 0f;   // glade centre
            var puddle = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.name.StartsWith("Puddle") || (r.sharedMaterial && r.sharedMaterial.name.Contains("Puddle")))
                               .OrderByDescending(r => r.bounds.size.x * r.bounds.size.z).FirstOrDefault();
            var pondGo = puddle ? Object.Instantiate(puddle.gameObject) : null; Vector3 pb = puddle ? puddle.bounds.size : Vector3.one;

            // cut the rest of the forest: anything far from the glade with visible geometry, old puddles/ponds, old terrains
            foreach (var g in scene.GetRootGameObjects())
            {
                if (g == pondGo || g.GetComponentInChildren<Camera>(true) || g.GetComponentInChildren<Light>(true) || g.GetComponentInChildren<UnityEngine.Rendering.Volume>(true)
                    || g.GetComponentInChildren<KnightController>(true) || g.GetComponentInChildren<DarkKnightAI>(true)) continue;
                bool junk = g.GetComponentInChildren<Terrain>(true) || g.name.Contains("Puddle") || g.name.StartsWith("Forest Pond")
                         || (g.GetComponentInChildren<Renderer>(true) && Vector3.Distance(new Vector3(g.transform.position.x, 0, g.transform.position.z), c) > 55f);
                if (junk) Object.DestroyImmediate(g);
            }

            // new 80 m terrain: flat glade, 0.4 m pond basin (24 x 16 m, wobbly shore), soft hills at the rim
            const float S = 110f, HY = 20f, Base = 4f; int res = 129;
            var td = new TerrainData { heightmapResolution = res, size = new Vector3(S, HY, S) };
            var h = new float[res, res]; const float rx = 19f, rz = 13f;
            for (int z = 0; z < res; z++) for (int x = 0; x < res; x++)
            {
                float wx = x / (res - 1f) * S - S / 2, wz = z / (res - 1f) * S - S / 2, r = Mathf.Sqrt(wx * wx + wz * wz);
                float e = Mathf.Sqrt(wx * wx / (rx * rx) + wz * wz / (rz * rz)) + (Mathf.PerlinNoise(wx * 0.12f + 5, wz * 0.12f) - 0.5f) * 0.3f;
                float y = Base - 0.4f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((1f - e) / 0.3f)) + Mathf.SmoothStep(0f, 1f, (r - 34f) / 20f) * 3f + (Mathf.PerlinNoise(wx * 0.3f, wz * 0.3f) - 0.5f) * 0.1f;
                h[z, x] = y / HY;
            }
            td.SetHeights(0, 0, h);
            td.terrainLayers = oLayers;
            // NatureStarterKit2 trees (copied from the URP forest), materials converted to HDRP/Lit
            foreach (var mp in AssetDatabase.FindAssets("t:Material", new[] { "Assets/NatureStarterKit2/Materials" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (m.shader.name.StartsWith("HDRP")) { m.SetFloat("_Smoothness", 0.12f); m.enableInstancing = true; if (!mp.Contains("bark")) m.SetFloat("_AlphaToMask", 1); m.SetFloat("_MaterialID", 1); m.DisableKeyword("_MATERIAL_FEATURE_TRANSMISSION"); m.SetColor("_BaseColor", mp.Contains("bark") ? new Color(0.4f, 0.34f, 0.28f) : new Color(0.28f, 0.4f, 0.16f)); EditorUtility.SetDirty(m); continue; }
                var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                var col = m.HasProperty("_Color") ? m.GetColor("_Color") : Color.white; bool leaf = !mp.Contains("bark");
                m.shader = Shader.Find("HDRP/Lit"); m.SetTexture("_BaseColorMap", tex); m.SetColor("_BaseColor", new Color(col.r, col.g, col.b, 1));
                if (leaf) { m.SetFloat("_AlphaToMask", 1); m.SetFloat("_AlphaCutoffEnable", 1); m.SetFloat("_AlphaCutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON"); m.SetFloat("_DoubleSidedEnable", 1); m.SetFloat("_DoubleSidedNormalMode", 1); m.EnableKeyword("_DOUBLESIDED_ON"); m.SetFloat("_CullMode", 0);  }
                m.SetFloat("_Smoothness", 0.25f); EditorUtility.SetDirty(m);
            }
            // leaf textures: coverage-preserving mips so distant cutout leaves stay solid instead of breaking into pixel blocks
            foreach (var tp in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/NatureStarterKit2" }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var ti = AssetImporter.GetAtPath(tp) as TextureImporter; if (ti == null || !ti.DoesSourceTextureHaveAlpha()) continue;
                ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.4f; ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter; ti.SaveAndReimport();
            }
            AssetDatabase.SaveAssets();
            var kitTrees = Enumerable.Range(1, 4).Select(i => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/NatureStarterKit2/Nature/tree0{i}.prefab")).Where(g => g).ToArray();
            var kitBush = Enumerable.Range(1, 6).Select(i => AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/NatureStarterKit2/Nature/bush0{i}.prefab")).Where(g => g).ToArray();
            td.treePrototypes = kitTrees.Concat(kitBush).Select(g => new TreePrototype { prefab = g }).ToArray(); td.detailPrototypes = oDetails;
            td.SetDetailResolution(320, 32); td.SetDetailScatterMode(DetailScatterMode.CoverageMode);
            var rnd = new System.Random(7); float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            for (int l = 0; l < td.detailPrototypes.Length; l++)
            {
                var det = new int[320, 320];
                for (int z = 0; z < 320; z++) for (int x = 0; x < 320; x++)
                {
                    float wx = x / 319f * S - S / 2, wz = z / 319f * S - S / 2; float e = Mathf.Sqrt(wx * wx / ((rx + 1.5f) * (rx + 1.5f)) + wz * wz / ((rz + 1.5f) * (rz + 1.5f)));
                    det[z, x] = e > 1f ? (l < 3 ? 160 : 60) : 0;
                }
                td.SetDetailLayer(0, 0, l, det);
            }
            // tree ring around the pond (keeps a clear fight lane on the knight's side)
            var trees = new System.Collections.Generic.List<TreeInstance>();
            for (int i = 0; i < 170 && td.treePrototypes.Length > 0; i++)
            {
                float a = R(0, Mathf.PI * 2), d = R(23f, 52f); float wx = Mathf.Cos(a) * d, wz = Mathf.Sin(a) * d * 0.9f;
                if (wz < -16f && Mathf.Abs(wx) < 8f) continue;
                float s = R(0.85f, 1.3f);
                trees.Add(new TreeInstance { position = new Vector3((wx + S / 2) / S, 0, (wz + S / 2) / S), prototypeIndex = d < 20f || i % 3 == 0 ? kitTrees.Length + i % Mathf.Max(1, kitBush.Length) : i % Mathf.Max(1, kitTrees.Length), widthScale = s, heightScale = s, rotation = R(0, 6.28f), color = Color.white, lightmapColor = Color.white });
            }
            td.SetTreeInstances(new TreeInstance[0], true);
            AssetDatabase.DeleteAsset("Assets/Scenes/PondGlade_Terrain.asset"); AssetDatabase.CreateAsset(td, "Assets/Scenes/PondGlade_Terrain.asset");
            var tgo = Terrain.CreateTerrainGameObject(td); tgo.name = "Glade Terrain"; tgo.transform.position = new Vector3(c.x - S / 2, -Base, c.z - S / 2);
            var nt = tgo.GetComponent<Terrain>(); nt.materialTemplate = oMat ? oMat : AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Terrain.mat");
            nt.detailObjectDistance = 80f; nt.treeBillboardDistance = 120f;
            // trees as plain objects (terrain trees from this kit don't render in HDRP)
            var forest = new GameObject("Glade Trees"); forest.AddComponent<WindSway>();
            td.wavingGrassStrength = 0.6f; td.wavingGrassSpeed = 0.8f; td.wavingGrassAmount = 0.6f;   // grass waves
            var wind = new GameObject("Wind").AddComponent<WindZone>(); wind.mode = WindZoneMode.Directional; wind.windMain = 0.8f; wind.windTurbulence = 0.6f; wind.windPulseFrequency = 0.2f; wind.transform.rotation = Quaternion.LookRotation(new Vector3(1, 0, 0.4f));
            foreach (var ti in trees)
            {
                var pf = td.treePrototypes[ti.prototypeIndex].prefab; var wp = tgo.transform.position + Vector3.Scale(ti.position, td.size); wp.y = nt.SampleHeight(wp) + tgo.transform.position.y - 0.1f;
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, scene); go.transform.SetParent(forest.transform);
                go.transform.SetPositionAndRotation(wp, Quaternion.Euler(0, ti.rotation * Mathf.Rad2Deg, 0)); go.transform.localScale *= ti.heightScale;
                // Tree Creator prefab: wire its baked mesh + converted HDRP materials, drop the legacy Tree component
                var path = AssetDatabase.GetAssetPath(pf); var mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                var mf = go.GetComponentInChildren<MeshFilter>(); var mr = go.GetComponentInChildren<MeshRenderer>(); if (!mesh || !mf || !mr) continue;
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                var tc = go.GetComponentInChildren<Tree>(); if (tc) Object.DestroyImmediate(tc);
                mf.sharedMesh = mesh; string n = pf.name; bool bush = n.StartsWith("bush"); string v = (n.EndsWith("1") || n.EndsWith("3") || n.EndsWith("5")) ? "01" : "02";
                Material Mt(string m) => AssetDatabase.LoadAssetAtPath<Material>($"Assets/NatureStarterKit2/Materials/{m}.mat");
                mr.rayTracingMode = Vector3.Distance(new Vector3(wp.x, 0, wp.z), c) < 32f ? UnityEngine.Experimental.Rendering.RayTracingMode.Static : UnityEngine.Experimental.Rendering.RayTracingMode.Off;   // only near trees in the RT scene
                mr.shadowCastingMode = Vector3.Distance(new Vector3(wp.x, 0, wp.z), c) < 45f ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
                mr.sharedMaterials = Enumerable.Range(0, mesh.subMeshCount).Select(i => bush ? Mt("bush" + v) : i == 0 ? Mt("bark" + v) : Mt("branch" + v)).ToArray();
            }
            // paint: grass everywhere, the first (usually mud/pebble) layer in the basin
            int ar = td.alphamapResolution, L = td.terrainLayers.Length; var am = new float[ar, ar, L];
            for (int z = 0; z < ar; z++) for (int x = 0; x < ar; x++)
            {
                float y = td.GetInterpolatedHeight(x / (ar - 1f), z / (ar - 1f)); float mud = Mathf.Clamp01((Base + 0.05f - y) / 0.2f);
                for (int l = 0; l < L; l++) am[z, x, l] = 0; am[z, x, 0] = mud; if (L > 1) am[z, x, 1] = 1 - mud; else am[z, x, 0] = 1;
            }
            td.SetAlphamaps(0, 0, am);

            // mirror water: scaled puddle (mirror material) + planar reflection probe at the water line
            float level = -0.06f; var root = new GameObject("Glade Pond");
            if (pondGo) Object.DestroyImmediate(pondGo); pondGo = null;
            // HDRP water surface like Sunset Shore: calm pool, fighters' WaterDeformers push real wakes/ripples into it
            var water = new GameObject("Pond Water").AddComponent<WaterSurface>(); water.transform.SetParent(root.transform);
            water.surfaceType = WaterSurfaceType.Pool; water.geometryType = WaterGeometryType.Quad;
            water.transform.position = new Vector3(c.x, level, c.z); water.transform.localScale = new Vector3(rx * 2 + 4, 1, rz * 2 + 4);
            if (sunsetWaterJson != null) { EditorJsonUtility.FromJsonOverwrite(sunsetWaterJson, water); water.surfaceType = WaterSurfaceType.Pool; water.geometryType = WaterGeometryType.Quad; Debug.Log("[Glade] water copied from Sunset Shore"); }
            void SetW(string n, object v) { var t = water.GetType(); var p = t.GetProperty(n); if (p != null && p.CanWrite) p.SetValue(water, v); else t.GetField(n)?.SetValue(water, v); }
            SetW("ripplesWindSpeed", 1.2f); SetW("ripplesChaos", 0.6f); SetW("deformation", true); SetW("foam", false); SetW("caustics", true);
            
            foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None))
            {
                var pr = v.sharedProfile; if (!pr) continue;
                if (!pr.TryGet<WaterRendering>(out var wr)) { wr = pr.Add<WaterRendering>(true); AssetDatabase.AddObjectToAsset(wr, pr); }
                wr.enable.Override(true); EditorUtility.SetDirty(pr); Debug.Log("[Glade] water rendering on in " + pr.name);
            }
            var wprof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); var wro = wprof.Add<WaterRendering>(true); wro.enable.Override(true);
            AssetDatabase.DeleteAsset("Assets/Scenes/PondGlade_WaterVolume.asset"); AssetDatabase.CreateAsset(wprof, "Assets/Scenes/PondGlade_WaterVolume.asset"); AssetDatabase.AddObjectToAsset(wro, wprof);
            var wv = new GameObject("Water Volume").AddComponent<UnityEngine.Rendering.Volume>(); wv.isGlobal = true; wv.priority = 100; wv.sharedProfile = wprof;
            if (false) { pondGo = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(pondGo.GetComponent<Collider>()); pondGo.transform.rotation = Quaternion.Euler(90, 0, 0); pb = Vector3.one; pondGo.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Puddle.mat"); }
            if (pondGo)
            {
                pondGo.name = "Pond Water"; pondGo.transform.SetParent(root.transform);
                var sc = pondGo.transform.localScale; pondGo.transform.localScale = new Vector3(sc.x * (rx * 2 + 3) / Mathf.Max(pb.x, 0.1f), pondGo.GetComponent<MeshFilter>().sharedMesh.name == "Quad" ? sc.y * (rz * 2 + 3) : sc.y, sc.z * (rz * 2 + 3) / Mathf.Max(pb.z, 0.1f));
                pondGo.transform.position = new Vector3(c.x, level, c.z); pondGo.AddComponent<PondSurface>();
            }
            var planar = new GameObject("Pond Planar Reflection").AddComponent<PlanarReflectionProbe>(); planar.transform.SetParent(root.transform);
            planar.transform.position = new Vector3(c.x, level + 0.005f, c.z); planar.mode = ProbeSettings.Mode.Realtime; planar.realtimeMode = ProbeSettings.RealtimeMode.EveryFrame;
            planar.influenceVolume.shape = InfluenceShape.Box; planar.influenceVolume.boxSize = new Vector3(rx * 2 + 4, 8f, rz * 2 + 4);

            // fighters: knight on the near bank, Dark Knight wading in the pond
            k.position = new Vector3(c.x, 0f, c.z - rz - 2f); k.rotation = Quaternion.identity;
            if (dk) { dk.transform.position = new Vector3(c.x, level - 0.3f, c.z - 2f); dk.transform.rotation = Quaternion.Euler(0, 180, 0); }
            foreach (var go in new[] { k.gameObject, dk ? dk.gameObject : null })
            {
                if (!go) continue; var r = go.GetComponent<WaterRipples>(); if (!r) r = go.AddComponent<WaterRipples>(); r.waterHeight = level;
                var w = go.GetComponent<WaterWading>(); if (w) w.waterHeight = level;
            }
            foreach (var cd in Object.FindObjectsByType<HDAdditionalCameraData>(FindObjectsSortMode.None)) { cd.antialiasing = HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing; cd.TAAQuality = HDAdditionalCameraData.TAAQualityLevel.High;
                if (cd.customRenderingSettings) { cd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.Water] = true; cd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.Water, true); Debug.Log("[Glade] camera water frame setting forced on"); } }
            EditorSceneManager.SaveScene(scene);
            Debug.Log($"[Glade] trees {trees.Count} protos {td.treePrototypes.Length} grass {td.detailPrototypes.Length} puddle {(bool)puddle} roots {scene.rootCount}");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Glade] " + e); EditorApplication.Exit(1); }
    }
}
