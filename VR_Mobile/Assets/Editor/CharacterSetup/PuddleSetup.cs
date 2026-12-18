using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Scatters reflective rain puddles on the terrain around the knight in KnightForest.
public static class PuddleSetup
{
    [MenuItem("Tools/Environment/Add Puddles To Knight Forest")]
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightForest.unity");
        var old = GameObject.Find("Puddles"); if (old) Object.DestroyImmediate(old);
        var terrain = Object.FindAnyObjectByType<Terrain>();
        var knight = Object.FindAnyObjectByType<KnightController>().transform;

        var mat = new Material(Shader.Find("Chronicles/Puddle"));
        AssetDatabase.CreateAsset(mat, "Assets/Scenes/Puddle.mat");

        var root = new GameObject("Puddles");
        var rnd = new System.Random(7);
        float sum = 0f; int n = 0;
        // A path of puddles in front of the spawn plus a few scattered ones
        for (int i = 0; i < 8; i++)
        {
            float ang = (float)rnd.NextDouble() * 360f, dist = 2.5f + (float)rnd.NextDouble() * 9f;
            if (i < 3) { ang = -20f + i * 20f; dist = 3f + i * 2.5f; }
            var pos = knight.position + Quaternion.Euler(0, ang, 0) * knight.forward * dist;
            pos.y = terrain ? terrain.SampleHeight(pos) + terrain.transform.position.y + 0.03f : knight.position.y + 0.03f;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "Puddle " + (i + 1); q.layer = 4;   // Water layer: excluded from the reflection camera
            q.transform.SetParent(root.transform);
            q.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, (float)rnd.NextDouble() * 360f, 0f));
            float s = 1.4f + (float)rnd.NextDouble() * 1.8f;
            q.transform.localScale = new Vector3(s * (1f + (float)rnd.NextDouble() * 0.6f), s, 1f);
            var r = q.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mpb = new MaterialPropertyBlock(); mpb.SetFloat("_Seed", i * 1.7f); r.SetPropertyBlock(mpb);
            sum += pos.y; n++;
        }
        var reflector = new GameObject("Puddle Reflection");
        reflector.transform.SetParent(root.transform);
        reflector.transform.position = new Vector3(knight.position.x, sum / n, knight.position.z);
        reflector.AddComponent<PuddleReflection>();
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Puddles] {n} placed, water height {sum / n:0.00}");
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[Puddles] " + e); EditorApplication.Exit(1); }
    }
}
