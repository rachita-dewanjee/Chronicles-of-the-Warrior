using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class ChurchBoss
{
    public static void RunBatch()
    {
        var s = EditorSceneManager.OpenScene("Assets/Scenes/KnightChurch.unity");
        var k = Object.FindAnyObjectByType<KnightController>();
        if (!k) { Debug.Log("[Church] no knight"); EditorApplication.Exit(1); return; }
        var old = Object.FindAnyObjectByType<DarkKnightAI>(); if (old) Object.DestroyImmediate(old.gameObject);
        var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/DarkKnight/DarkKnight.prefab");
        var p = k.transform.position + k.transform.forward * 8f;
        if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var h, 10f)) p.y = h.point.y;
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, s); g.transform.position = p; g.transform.rotation = Quaternion.LookRotation(-k.transform.forward);
        Debug.Log($"[Church] boss at {p} knight at {k.transform.position}");
        EditorSceneManager.SaveScene(s); EditorApplication.Exit(0);
    }
}
