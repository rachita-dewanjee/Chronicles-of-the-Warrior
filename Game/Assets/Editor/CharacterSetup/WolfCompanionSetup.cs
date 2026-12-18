using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Copies the configured Companion Wolf from SampleScene into KnightForest and makes it follow the new knight.
public static class WolfCompanionSetup
{
    [MenuItem("Tools/Characters/Add Wolf To Knight Forest")]
    public static void Run()
    {
        var forest = EditorSceneManager.OpenScene("Assets/Scenes/KnightForest.unity", OpenSceneMode.Single);
        foreach (var old in Object.FindObjectsByType<WolfFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
        var sample = EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Additive);
        WolfFollow src = null;
        foreach (var root in sample.GetRootGameObjects()) { src = root.GetComponentInChildren<WolfFollow>(true); if (src) break; }
        if (!src) { Debug.LogError("[Wolf] no WolfFollow in SampleScene"); return; }

        var knight = Object.FindAnyObjectByType<KnightController>().transform;
        var wolf = Object.Instantiate(src.transform.root.gameObject == src.gameObject ? src.gameObject : src.gameObject);
        wolf.name = "Companion Wolf";
        SceneManager_MoveToScene(wolf, forest);
        wolf.transform.SetParent(null);
        wolf.SetActive(true);
        wolf.transform.position = knight.position + knight.right * 1.4f + knight.forward * 0.5f;
        wolf.GetComponent<WolfFollow>().target = knight;
        EditorSceneManager.CloseScene(sample, true);
        EditorSceneManager.SaveScene(forest);
        Debug.Log($"[Wolf] added, following {knight.name}");
    }

    static void SceneManager_MoveToScene(GameObject go, UnityEngine.SceneManagement.Scene s) =>
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, s);

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[Wolf] " + e); EditorApplication.Exit(1); }
    }
}
