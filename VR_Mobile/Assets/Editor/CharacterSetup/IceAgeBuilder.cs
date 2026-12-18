using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Builds the Ice Age era (Snow Mountain environment + snowfall + cold fog + knight, wolf, horse)
// and links it to KnightRealForest with a pair of time portals.
public static class IceAgeBuilder
{
    const string Forest = "Assets/Scenes/KnightRealForest.unity", Ice = "Assets/Scenes/KnightIceAge.unity";

    public static void RunBatch()
    {
        try
        {
            var portalMat = new Material(Shader.Find("Chronicles/Portal")); portalMat.SetColor("_Color", new Color(0.55f, 0.85f, 1f));
            AssetDatabase.CreateAsset(portalMat, "Assets/Scenes/Portal_Ice.mat");
            var homeMat = new Material(Shader.Find("Chronicles/Portal")); homeMat.SetColor("_Color", new Color(0.55f, 1f, 0.45f));
            AssetDatabase.CreateAsset(homeMat, "Assets/Scenes/Portal_Forest.mat");
            var stone = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.28f, 0.27f, 0.26f) };
            AssetDatabase.CreateAsset(stone, "Assets/Scenes/PortalStone.mat");

            // --- Ice Age scene from the Snow Mountain environment ---
            AssetDatabase.DeleteAsset(Ice);
            AssetDatabase.CopyAsset("Assets/Snow_mountain/snow_mountain/Scene/Mountain.unity", Ice);
            var ice = EditorSceneManager.OpenScene(Ice);
            Vector3 probe = Vector3.zero; bool hasCam = false;
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (!hasCam) { probe = c.transform.position; hasCam = true; } c.gameObject.SetActive(false); }
            foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) l.enabled = false;
            if (!hasCam) { var b = new Bounds(); bool init = false; foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) { if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds); } probe = b.center; }
            // Snow Mountain meshes ship without colliders: give every static mesh one so characters can stand on it
            int added = 0;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if (mf.sharedMesh && !mf.GetComponent<Collider>() && mf.GetComponent<MeshRenderer>()) { mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh; added++; }
            Debug.Log($"[IceAge] colliders added: {added}, terrains: {Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None).Length}");
            Physics.SyncTransforms();
            Vector3 Ground(Vector3 p) => Physics.Raycast(new Vector3(p.x, 3000f, p.z), Vector3.down, out var h, 6000f) ? h.point : new Vector3(p.x, 0, p.z);
            var spawn = Ground(probe);

            var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/ForgottenKnight/ForgottenKnight.prefab"), ice);
            knight.transform.position = spawn + Vector3.up * 0.05f;
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 1500f; camGo.AddComponent<AudioListener>();
            var cd = camGo.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); cd.renderPostProcessing = true;
            var tpc = camGo.AddComponent<ThirdPersonCamera>(); tpc.target = knight.transform; tpc.input = knight.GetComponent<KnightInput>();
            knight.GetComponent<KnightController>().cam = tpc;

            // Companions copied from the forest
            var forestScene = EditorSceneManager.OpenScene(Forest, OpenSceneMode.Additive);
            foreach (var name in new[] { "Companion Wolf", "Companion Horse" })
            {
                var src = forestScene.GetRootGameObjects().FirstOrDefault(g => g.name == name); if (!src) continue;
                var copy = Object.Instantiate(src); copy.name = name; SceneManager.MoveGameObjectToScene(copy, ice);
                var off = name.Contains("Wolf") ? new Vector3(1.4f, 0, 0.5f) : new Vector3(-2.2f, 0, -2.5f);
                copy.transform.position = Ground(knight.transform.TransformPoint(off));
                var wf = copy.GetComponent<WolfFollow>(); if (wf) wf.target = knight.transform;
                var hf = copy.GetComponent<HorseFollow>(); if (hf) hf.target = knight.transform;
            }

            new GameObject("Snowfall").AddComponent<SnowFall>().transform.SetParent(null);
            SceneManager.MoveGameObjectToScene(GameObject.Find("Snowfall"), ice);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogDensity = 0.018f;
            RenderSettings.fogColor = new Color(0.78f, 0.84f, 0.92f);
            var portalBack = MakePortal("Portal to Ancient Forest", homeMat, stone, "ANCIENT FOREST", "KnightRealForest");
            SceneManager.MoveGameObjectToScene(portalBack, ice);
            portalBack.transform.position = Ground(knight.transform.position + knight.transform.forward * 12f);
            portalBack.transform.rotation = Quaternion.LookRotation(-knight.transform.forward);
            EditorSceneManager.SaveScene(ice);
            EditorSceneManager.CloseScene(forestScene, false);

            // --- Portal in the forest leading to the Ice Age ---
            var forest = EditorSceneManager.OpenScene(Forest);
            var old = GameObject.Find("Portal to Ice Age"); if (old) Object.DestroyImmediate(old);
            var fk = Object.FindAnyObjectByType<KnightController>().transform;
            var t = Object.FindAnyObjectByType<Terrain>();
            var pp = fk.position + fk.forward * 10f + fk.right * 3f; pp.y = t ? t.SampleHeight(pp) + t.transform.position.y : fk.position.y;
            var portal = MakePortal("Portal to Ice Age", portalMat, stone, "ICE AGE", "KnightIceAge");
            portal.transform.SetPositionAndRotation(pp, Quaternion.LookRotation(-fk.forward));
            EditorSceneManager.SaveScene(forest);

            var list = EditorBuildSettings.scenes.ToList();
            foreach (var s in new[] { Forest, Ice }) if (!list.Any(x => x.path == s)) list.Add(new EditorBuildSettingsScene(s, true));
            EditorBuildSettings.scenes = list.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[IceAge] built, spawn {spawn}");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[IceAge] " + e); EditorApplication.Exit(1); }
    }

    // Stone arch with a glowing swirl, a soft light and the travel trigger
    static GameObject MakePortal(string name, Material swirl, Material stone, string label, string dest)
    {
        var root = new GameObject(name);
        GameObject Block(Vector3 pos, Vector3 size)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.transform.SetParent(root.transform, false);
            b.transform.localPosition = pos; b.transform.localScale = size; b.GetComponent<Renderer>().sharedMaterial = stone; return b;
        }
        Block(new Vector3(-1.5f, 1.6f, 0), new Vector3(0.5f, 3.2f, 0.6f));
        Block(new Vector3(1.5f, 1.6f, 0), new Vector3(0.5f, 3.2f, 0.6f));
        Block(new Vector3(0, 3.35f, 0), new Vector3(3.6f, 0.5f, 0.7f));
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.SetParent(root.transform, false); q.transform.localPosition = new Vector3(0, 1.6f, 0); q.transform.localScale = new Vector3(2.5f, 3.1f, 1);
        q.GetComponent<Renderer>().sharedMaterial = swirl; q.name = "Swirl";
        var l = new GameObject("Glow").AddComponent<Light>(); l.transform.SetParent(root.transform, false); l.transform.localPosition = new Vector3(0, 1.6f, -0.8f);
        l.type = LightType.Point; l.range = 8f; l.intensity = 3f; l.color = swirl.GetColor("_Color");
        var pt = root.AddComponent<PortalTravel>(); pt.destinationScene = dest; pt.label = label;
        return root;
    }
}
