using UnityEditor; using UnityEngine;
public static class ExportScene
{
    public static void RunBatch()
    {
        var deps = AssetDatabase.GetDependencies("Assets/Scenes/PondGlade.unity", true);
        Debug.Log($"[Export] {deps.Length} assets");
        AssetDatabase.ExportPackage(deps, @"C:\Users\Asus ROG\Desktop\CoW_Assets\PondGlade_Scene.unitypackage", ExportPackageOptions.Default);
        EditorApplication.Exit(0);
    }
}
