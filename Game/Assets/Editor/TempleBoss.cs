using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class TempleBoss
{
    public static void RunBatch()
    {
        // shore still for the portal: readable, in Resources
        System.IO.Directory.CreateDirectory("Assets/Resources");
        System.IO.File.Copy("Logs/shoreview.png", "Assets/Resources/ShoreView.png", true); AssetDatabase.ImportAsset("Assets/Resources/ShoreView.png");
        var ti = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/ShoreView.png"); ti.isReadable = true; ti.maxTextureSize = 1024; ti.SaveAndReimport();
        // the Dread Knight waits in the Ruined Temple for the carried-over fight
        var s = EditorSceneManager.OpenScene("Assets/Scenes/KnightRuinedTemple.unity");
        if (Object.FindAnyObjectByType<DarkKnightAI>()) { Debug.Log("[Temple] boss exists"); EditorApplication.Exit(0); return; }
        var k = Object.FindAnyObjectByType<KnightController>(); var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/DarkKnight/DarkKnight.prefab");
        var g = (GameObject)PrefabUtility.InstantiatePrefab(pf, s);
        var p = k.transform.position + k.transform.forward * 8f;
        if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var h, 60f)) p.y = h.point.y;
        g.transform.position = p; g.transform.rotation = Quaternion.LookRotation(-k.transform.forward);
        Debug.Log($"[Temple] boss placed at {p} knight {k.transform.position}");
        EditorSceneManager.SaveScene(s); EditorApplication.Exit(0);
    }
}
