using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class ShoreArrival
{
    public static void RunBatch()
    {
        var src = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity", OpenSceneMode.Single);
        var dst = EditorSceneManager.OpenScene("Assets/Scenes/KnightSunsetShore.unity", OpenSceneMode.Additive);
        KnightController sk = null, dk = null;
        foreach (var k in Object.FindObjectsByType<KnightController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (k.gameObject.scene == src) sk = k; else if (k.gameObject.scene == dst) dk = k; }
        Debug.Log($"[Shore] knights src {(bool)sk} dst {(bool)dk}");
        foreach (var t in Object.FindObjectsByType<TransformationArrival>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.gameObject.scene == dst) { Debug.Log("[Shore] already has arrival"); EditorApplication.Exit(1); return; }
        foreach (var ta in Object.FindObjectsByType<TransformationArrival>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {   var root = ta.transform.root.gameObject; var c = Object.Instantiate(root); c.name = root.name; SceneManager_Move(c, dst); Debug.Log($"[Shore] copied {root.name}"); }
        foreach (var b in Object.FindObjectsByType<DarkKnightAI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {   if (b.gameObject.scene != src) continue; var root = b.transform.root.gameObject; var c = Object.Instantiate(root); c.name = root.name;
            if (sk && dk) { var off = root.transform.position - sk.transform.position; var p = dk.transform.position + dk.transform.rotation * Quaternion.Inverse(sk.transform.rotation) * off;
                if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out var h, 200f)) p.y = h.point.y; c.transform.position = p; }
            SceneManager_Move(c, dst); Debug.Log($"[Shore] copied boss {root.name} at {c.transform.position}"); }
        EditorSceneManager.SaveScene(dst); EditorApplication.Exit(0);
    }
    static void SceneManager_Move(GameObject g, UnityEngine.SceneManagement.Scene s) => UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, s);
}
