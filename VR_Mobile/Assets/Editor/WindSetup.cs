using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class WindSetup
{
    public static void RunBatch()
    {
        var s = EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
        var wz = Object.FindAnyObjectByType<WindZone>(); if (wz) { wz.windMain = 2.6f; wz.windTurbulence = 1.8f; wz.windPulseMagnitude = 1.6f; wz.windPulseFrequency = 0.25f; EditorUtility.SetDirty(wz); }
        int n = 0; foreach (var ws in Object.FindObjectsByType<WindSway>(FindObjectsSortMode.None)) { ws.strength = Mathf.Max(ws.strength * 1.6f, 5f); ws.flutter = Mathf.Max(ws.flutter * 1.4f, 3f); ws.gustSpeed = Mathf.Max(ws.gustSpeed, 0.45f); EditorUtility.SetDirty(ws); n++; }
        var go = GameObject.Find("Wind Leaves Emitter") ?? new GameObject("Wind Leaves Emitter"); if (!go.GetComponent<LeafWind>()) go.AddComponent<LeafWind>(); if (!go.GetComponent<WindAudio>()) go.AddComponent<WindAudio>();
        Debug.Log($"[Wind] zone {(bool)wz} sway {n}");
        EditorSceneManager.SaveScene(s); EditorApplication.Exit(0);
    }
}
