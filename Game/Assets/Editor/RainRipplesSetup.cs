using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering.HighDefinition;
public static class RainRipplesSetup
{
    public static void RunBatch()
    {
        var s = EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
        var w = Object.FindAnyObjectByType<WaterSurface>(); if (w && !w.GetComponent<RainRipples>()) w.gameObject.AddComponent<RainRipples>();
        Debug.Log($"[Rain] surface {(w ? w.name + " at " + w.transform.position + " scale " + w.transform.lossyScale : "none")}");
        EditorSceneManager.SaveScene(s); EditorApplication.Exit(0);
    }
}
