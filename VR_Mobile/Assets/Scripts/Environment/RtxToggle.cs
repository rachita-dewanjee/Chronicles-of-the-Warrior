using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// F1: ray tracing on/off (camera frame settings). Bottom-left: live performance stats.
public class RtxToggle : MonoBehaviour
{
    static RtxToggle inst; public static bool RayTracing = false; static bool showStats; /* URP build: no ray tracing; F1 shows the stats line */ public static float OptionsHeld; public static bool OptionsUsed;
    float fps, ms, lo = 999f, loTimer; Camera applied; bool appliedState;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { if (Application.isBatchMode || inst) return; inst = new GameObject("RTX Toggle").AddComponent<RtxToggle>(); DontDestroyOnLoad(inst.gameObject); }

    void Update()
    {
        var kb = Keyboard.current; if (kb != null && kb.f1Key.wasPressedThisFrame) showStats = !showStats;
        var gp = Gamepad.current;   /* Options: hold 0.6 s = RTX toggle (a tap still pauses) */
        if (gp != null) { if (gp.startButton.wasPressedThisFrame) { OptionsHeld = 0f; OptionsUsed = false; } if (gp.startButton.isPressed) { OptionsHeld += Time.unscaledDeltaTime; if (!OptionsUsed && OptionsHeld >= 0.6f) { OptionsUsed = true; RayTracing = !RayTracing; Haptics.Pulse(0.4f, 0.4f, 0.15f); } } }
        var cam = Camera.main;
        if (cam && (cam != applied || appliedState != RayTracing))
        {   var hd = cam.GetComponent<HDAdditionalCameraData>();
            if (hd)
            {   hd.customRenderingSettings = true;
                hd.renderingPathCustomFrameSettingsOverrideMask.mask[(uint)FrameSettingsField.RayTracing] = true;
                hd.renderingPathCustomFrameSettings.SetEnabled(FrameSettingsField.RayTracing, RayTracing); }
            applied = cam; appliedState = RayTracing; }
        float dt = Mathf.Max(1e-5f, Time.unscaledDeltaTime); fps = Mathf.Lerp(fps, 1f / dt, 0.05f); ms = Mathf.Lerp(ms, dt * 1000f, 0.05f);
        loTimer += dt; lo = Mathf.Min(lo, 1f / dt); if (loTimer > 2f) { loTimer = 0f; lo = 1f / dt; }
    }

    void OnGUI()
    {
        if (GameMenu.IsOpen || !showStats) return; GUI.depth = 5; float H = Screen.height;
        var st = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(10, Mathf.RoundToInt(H * 0.015f)), wordWrap = false, richText = true, alignment = TextAnchor.LowerLeft };
        bool hw = SystemInfo.supportsRayTracing;
        string rt = !hw ? "<color=#888888>Ray Tracing (RTX)  N/A</color>" : RayTracing ? "<color=#7CFC7C>Ray Tracing (RTX)  ON</color>" : "<color=#FF7070>Ray Tracing (RTX)  OFF</color>";
        string s = $"{rt}   <color=#aaaaaa>[F1 / hold Options]</color>\n{fps:0} FPS   {ms:0.0} ms   low {lo:0}\n{Screen.width}x{Screen.height}   {SystemInfo.graphicsDeviceType}\n{SystemInfo.graphicsDeviceName}";
        var r = new Rect(H * 0.02f, H * 0.78f, Screen.width * 0.4f, H * 0.2f);
        GUI.color = new Color(0, 0, 0, 0.8f); GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", ""), st);
        GUI.color = new Color(1f, 1f, 1f, 0.85f); GUI.Label(r, s, st); GUI.color = Color.white;
    }
}
