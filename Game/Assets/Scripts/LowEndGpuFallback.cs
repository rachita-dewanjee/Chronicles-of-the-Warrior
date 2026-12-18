using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// On GPUs without ray-tracing support (e.g. Intel integrated graphics) HDRP volumetric clouds wash the
// whole frame out to white. This adds one global, top-priority volume that switches the clouds off,
// so the scene's own volume profiles stay unchanged and RTX machines look exactly as designed.
public static class LowEndGpuFallback
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install()
    {
        if (SystemInfo.supportsRayTracing) return;

        var go = new GameObject("Low-End GPU Fallback Volume");
        Object.DontDestroyOnLoad(go);
        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10000f;
        volume.weight = 1f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var clouds = profile.Add<VolumetricClouds>(true);
        clouds.enable.Override(false);
        volume.sharedProfile = profile;

        Debug.Log($"[LowEndGpuFallback] {SystemInfo.graphicsDeviceName}: no ray tracing, volumetric clouds disabled.");
    }
}
