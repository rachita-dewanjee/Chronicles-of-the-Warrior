using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class CapeProbe
{
    public static void RunBatch()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
        var k = Object.FindAnyObjectByType<KnightController>();
        foreach (var r in k.GetComponentsInChildren<Renderer>(true)) Debug.Log($"[Cape] rend {r.name} active {r.gameObject.activeInHierarchy} en {r.enabled} mats {string.Join(",", System.Array.ConvertAll(r.sharedMaterials, m => m ? m.name : "null"))}");
        var cs = k.GetComponentInChildren<CapeSpring>(true); Debug.Log($"[Cape] spring {(cs ? cs.name + " en " + cs.enabled : "none")}");
        foreach (var t in k.GetComponentsInChildren<Transform>(true)) if (t.name.ToLower().Contains("tail") || t.name.ToLower().Contains("cape")) Debug.Log($"[Cape] bone {t.name} parent {t.parent.name}");
        EditorApplication.Exit(0);
    }
}
