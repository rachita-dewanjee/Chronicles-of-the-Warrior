using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Re-enables the (inactive) puddles with the HDRP glossy puddle material.
public static class HdrpPuddleFix
{
    public static void RunBatch()
    {
        try
        {
            var pm = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/HDRP_Puddle.mat");
            foreach (var path in new[] { "Assets/Scenes/KnightRealForest.unity", "Assets/Scenes/KnightIceAge.unity" })
            {
                var sc = EditorSceneManager.OpenScene(path);
                var root = sc.GetRootGameObjects().FirstOrDefault(g => g.name == "Puddles");
                if (root)
                {
                    root.SetActive(true);
                    foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                    { r.sharedMaterial = pm; r.gameObject.layer = 0; r.gameObject.SetActive(true);
                      var t = r.transform; t.position += Vector3.up * 0.01f; }
                    foreach (var pr in root.GetComponentsInChildren<PuddleReflection>(true)) pr.gameObject.SetActive(false);
                    Debug.Log($"[PuddleFix] {path}: {root.GetComponentsInChildren<MeshRenderer>(true).Length} puddles enabled");
                }
                EditorSceneManager.SaveScene(sc);
            }
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[PuddleFix] " + e); EditorApplication.Exit(1); }
    }
}
