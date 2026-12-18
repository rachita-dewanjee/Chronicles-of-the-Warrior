using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class GateProbe
{
    public static void RunBatch()
    {
        var s = EditorSceneManager.OpenScene("Assets/Scenes/KnightSunsetShore.unity");
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t && t.parent == null && t.name == "Dark Knight Boss" && t.position.z > 34f) { Debug.Log("[Gate] removed duplicate boss at " + t.position); Object.DestroyImmediate(t.gameObject); }
        EditorSceneManager.SaveScene(s); EditorApplication.Exit(0);
    }
}
