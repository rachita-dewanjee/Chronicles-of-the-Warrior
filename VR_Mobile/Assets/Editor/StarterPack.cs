using System.Linq; using UnityEditor; using UnityEngine;
public static class StarterPack
{
    public static void RunBatch()
    {
        var scenes = new[] { "Assets/Scenes/PondGlade.unity", "Assets/Scenes/KnightSunsetShore.unity", "Assets/Scenes/KnightRuinedTemple.unity" };
        string[] keep = { ".fbx", ".obj", ".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff", ".exr", ".wav", ".mp3", ".ogg", ".anim" };
        var files = AssetDatabase.GetDependencies(scenes, true).Where(p => keep.Contains(System.IO.Path.GetExtension(p).ToLower()) && !p.Contains("/Editor/") && !p.Contains("Resources/ShoreView")).Distinct().ToList();
        var root = @"C:\Users\Asus ROG\Desktop\CoW_Assets\VR_Starter_Pack\";
        long total = 0;
        foreach (var f in files)
        {   var ext = System.IO.Path.GetExtension(f).ToLower();
            var cat = ext == ".fbx" || ext == ".obj" ? "Models" : ext == ".anim" ? "Animations" : ext == ".wav" || ext == ".mp3" || ext == ".ogg" ? "Audio" : "Textures";
            var dst = root + cat + "\\" + f.Substring("Assets/".Length).Replace('/', '\\');
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(dst)); System.IO.File.Copy(f, dst, true); total += new System.IO.FileInfo(f).Length; }
        Debug.Log($"[Pack] {files.Count} files {total / 1048576} MB");
        EditorApplication.Exit(0);
    }
}
