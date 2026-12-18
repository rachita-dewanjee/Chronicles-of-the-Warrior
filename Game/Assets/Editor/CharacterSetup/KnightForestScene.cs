using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copies the NatureStarterKit2 forest demo into Assets/Scenes/KnightForest.unity and drops the playable knight in.
public static class KnightForestScene
{
    [MenuItem("Tools/Characters/Build Knight Forest Scene")]
    public static void Run()
    {
        AssetDatabase.CopyAsset("Assets/NatureStarterKit2/Scene/Demo.unity", "Assets/Scenes/KnightForest.unity");
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightForest.unity");

        // Existing cameras/controllers from the demo would fight ours
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
        foreach (var l in Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) l.enabled = false;

        var terrain = Terrain.activeTerrain ? Terrain.activeTerrain : Object.FindAnyObjectByType<Terrain>();
        if (!terrain)
        {
            // The demo scene ships without its Terrain object; recreate it from the kit's terrain data
            var guid = AssetDatabase.FindAssets("New Terrain t:TerrainData", new[] { "Assets/NatureStarterKit2" });
            if (guid.Length > 0)
            {
                var data = AssetDatabase.LoadAssetAtPath<TerrainData>(AssetDatabase.GUIDToAssetPath(guid[0]));
                var go = Terrain.CreateTerrainGameObject(data);
                go.name = "Forest Terrain";
                terrain = go.GetComponent<Terrain>();
                Debug.Log($"[Forest] terrain created: size {data.size}, trees {data.treeInstanceCount}, detail layers {data.detailPrototypes.Length}");
            }
        }
        if (!terrain)
        {
            // No terrain: centre on the scene's renderers and drop onto the ground with a raycast
            var b = new Bounds(); bool init = false;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) { if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds); }
            var top = new Vector3(b.center.x, b.max.y + 50f, b.center.z);
            Physics.SyncTransforms();
            var spot0 = Physics.Raycast(top, Vector3.down, out var hit, 2000f) ? hit.point : b.center;
            Debug.Log($"[Forest] no terrain; ground hit {spot0}");
        }
        Vector3 spot = Vector3.zero;
        if (terrain)
        {
            spot = terrain.transform.position + new Vector3(terrain.terrainData.size.x * 0.5f, 0, terrain.terrainData.size.z * 0.5f);
            spot.y = terrain.SampleHeight(spot) + terrain.transform.position.y + 0.05f;
        }
        else
        {
            var b = new Bounds(); bool init = false;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) { if (!init) { b = r.bounds; init = true; } else b.Encapsulate(r.bounds); }
            Physics.SyncTransforms();
            spot = Physics.Raycast(new Vector3(b.center.x, b.max.y + 50f, b.center.z), Vector3.down, out var h, 2000f) ? h.point + Vector3.up * 0.05f : b.center;
        }

        var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/ForgottenKnight/ForgottenKnight.prefab"));
        knight.transform.position = spot;

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.fieldOfView = 55f; cam.farClipPlane = 600f;
        camGo.AddComponent<AudioListener>();
        var tpc = camGo.AddComponent<ThirdPersonCamera>();
        tpc.target = knight.transform; tpc.input = knight.GetComponent<KnightInput>();
        knight.GetComponent<KnightController>().cam = tpc;

        for (int i = 0; i < 2; i++)
        {
            var p = spot + new Vector3(-2f + i * 4f, 0, 5f);
            if (terrain) p.y = terrain.SampleHeight(p) + terrain.transform.position.y + 1f;
            var d = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            d.name = "Training Dummy " + (i + 1); d.transform.position = p;
            d.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Scenes/KnightTestDummy.mat");
            d.AddComponent<TrainingDummy>();
        }
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Forest] knight at {spot}, terrain={(terrain ? terrain.name : "none")}");
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[Forest] " + e); EditorApplication.Exit(1); }
    }
}
