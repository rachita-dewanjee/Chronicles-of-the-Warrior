using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Deletes the horse and wolf companions from the forest scene.
public static class RemoveCompanions
{
    public static void RunBatch()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity"); int n = 0;
        foreach (var h in Object.FindObjectsByType<HorseFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { Object.DestroyImmediate(h.gameObject); n++; }
        foreach (var w in Object.FindObjectsByType<WolfFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { Object.DestroyImmediate(w.gameObject); n++; }
        EditorSceneManager.SaveScene(scene); Debug.Log($"[Companions] removed {n}"); EditorApplication.Exit(0);
    }
}
