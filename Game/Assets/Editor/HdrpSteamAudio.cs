using System.Linq;
using UnityEditor;
using UnityEngine;

// Selects Steam Audio as the project's spatializer so every AudioSource with spatialize = true is rendered binaurally (HRTF).
public static class HdrpSteamAudio
{
    public static void RunBatch()
    {
        var names = AudioSettings.GetSpatializerPluginNames();
        Debug.Log("[Steam] spatializers: " + string.Join(", ", names));
        var steam = names.FirstOrDefault(n => n.Contains("Steam"));
        if (steam == null) { Debug.LogError("[Steam] plugin not found"); EditorApplication.Exit(1); return; }
        AudioSettings.SetSpatializerPluginName(steam);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Steam] spatializer = {AudioSettings.GetSpatializerPluginName()}"); EditorApplication.Exit(0);
    }
}
