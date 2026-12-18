using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Deletes every TrainingDummy from all scenes.
public static class RemoveDummies
{
    public static void RunBatch()
    {
        foreach (var path in Directory.GetFiles("Assets/Scenes", "*.unity").Select(p => p.Replace('\\', '/')))
        {
            var scene = EditorSceneManager.OpenScene(path);
            var d = Object.FindObjectsByType<TrainingDummy>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (d.Length == 0) continue;
            foreach (var x in d) if (x) Object.DestroyImmediate(x.gameObject);
            EditorSceneManager.SaveScene(scene); Debug.Log($"[Dummies] {path}: removed {d.Length}");
        }
        EditorApplication.Exit(0);
    }
}
