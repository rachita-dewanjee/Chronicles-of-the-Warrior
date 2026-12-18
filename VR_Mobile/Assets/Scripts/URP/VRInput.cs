using System.Collections.Generic;
using UnityEngine;
using XRNode = UnityEngine.XR.XRNode;
using XRUsages = UnityEngine.XR.CommonUsages;
using XRDevice = UnityEngine.XR.InputDevice;
using XRDevices = UnityEngine.XR.InputDevices;

/// <summary>
/// Reads the VR headset and both Touch controllers through Unity's built-in XR input API
/// (works with OpenXR on Quest 3 over Link, no extra package code needed).
/// GameInput merges these buttons with the laptop keyboard, so every existing system works in VR.
///
///   Right trigger   Fire bolt (from the sword)        Left stick     Move (push fully = sprint)
///   Right grip      Glow bolt (from the sword)        Right stick    Snap turn L/R, push forward = teleport
///   Swing sword     Melee (physical, by speed)        Left grip      Ride / dismount the wolf
///   A               Jump / confirm                    X              Revenge
///   B               Chrono Shift / back               Y              Send the wolf
///   Menu (left)     Pause                             L-stick click  Time Forge
///   R-stick click   Recenter the view
/// </summary>
[DefaultExecutionOrder(-1000)]
public class VRInput : MonoBehaviour
{
    public static VRInput Instance { get; private set; }

    // Button indices
    public const int RTrigger = 0, RGrip = 1, A = 2, B = 3, LTrigger = 4, LGrip = 5, X = 6, Y = 7, Menu = 8, LStickClick = 9, RStickClick = 10;
    const int Count = 11;

    static readonly bool[] now = new bool[Count];
    static readonly bool[] prev = new bool[Count];
    static int lastFrame = -1;

    public static Vector2 LeftStick { get; private set; }
    public static Vector2 RightStick { get; private set; }
    public static float RightTriggerValue { get; private set; }
    public static bool HeadsetPresent { get; private set; }

    // Stick "flicks" for menus (one step per push)
    static int flickV, flickH, prevFlickV, prevFlickH;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
        for (int i = 0; i < Count; i++) { now[i] = false; prev[i] = false; }
        LeftStick = Vector2.zero; RightStick = Vector2.zero; RightTriggerValue = 0f;
        HeadsetPresent = false; lastFrame = -1;
        flickV = flickH = prevFlickV = prevFlickH = 0;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("VRInput");
        DontDestroyOnLoad(go);
        go.AddComponent<VRInput>();
    }

    void Awake() { Instance = this; }

    void Update() { Poll(); }

    /// <summary>Reads all devices once per frame (safe to call from anywhere).</summary>
    public static void Poll()
    {
        if (lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;

        for (int i = 0; i < Count; i++) prev[i] = now[i];
        prevFlickV = flickV; prevFlickH = flickH;

        XRDevice head = XRDevices.GetDeviceAtXRNode(XRNode.Head);
        HeadsetPresent = head.isValid && UnityEngine.XR.XRSettings.isDeviceActive;

        XRDevice r = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
        XRDevice l = XRDevices.GetDeviceAtXRNode(XRNode.LeftHand);

        now[RTrigger] = Btn(r, XRUsages.triggerButton);
        now[RGrip] = Btn(r, XRUsages.gripButton);
        now[A] = Btn(r, XRUsages.primaryButton);
        now[B] = Btn(r, XRUsages.secondaryButton);
        now[RStickClick] = Btn(r, XRUsages.primary2DAxisClick);
        now[LTrigger] = Btn(l, XRUsages.triggerButton);
        now[LGrip] = Btn(l, XRUsages.gripButton);
        now[X] = Btn(l, XRUsages.primaryButton);
        now[Y] = Btn(l, XRUsages.secondaryButton);
        now[Menu] = Btn(l, XRUsages.menuButton);
        now[LStickClick] = Btn(l, XRUsages.primary2DAxisClick);

        Vector2 v;
        LeftStick = l.isValid && l.TryGetFeatureValue(XRUsages.primary2DAxis, out v) ? v : Vector2.zero;
        RightStick = r.isValid && r.TryGetFeatureValue(XRUsages.primary2DAxis, out v) ? v : Vector2.zero;
        float f;
        RightTriggerValue = r.isValid && r.TryGetFeatureValue(XRUsages.trigger, out f) ? f : 0f;

        // Menu flicks from either stick
        Vector2 s = LeftStick.sqrMagnitude > RightStick.sqrMagnitude ? LeftStick : RightStick;
        flickV = s.y > 0.7f ? -1 : (s.y < -0.7f ? 1 : 0);   // up = -1 (menu row up)
        flickH = s.x > 0.7f ? 1 : (s.x < -0.7f ? -1 : 0);
        if (Mathf.Abs(s.y) < 0.35f) flickV = 0;
        if (Mathf.Abs(s.x) < 0.35f) flickH = 0;
    }

    static bool Btn(XRDevice d, UnityEngine.XR.InputFeatureUsage<bool> usage)
    {
        bool b;
        return d.isValid && d.TryGetFeatureValue(usage, out b) && b;
    }

    public static bool Down(int button) { Poll(); return now[button] && !prev[button]; }
    public static bool Held(int button) { Poll(); return now[button]; }

    public static int MenuVertical { get { Poll(); return flickV != prevFlickV ? flickV : 0; } }
    public static int MenuHorizontal { get { Poll(); return flickH != prevFlickH ? flickH : 0; } }

    /// <summary>Short buzz on a controller (hit feedback).</summary>
    public static void Haptic(bool right, float amplitude, float seconds)
    {
        XRDevice d = XRDevices.GetDeviceAtXRNode(right ? XRNode.RightHand : XRNode.LeftHand);
        if (d.isValid) d.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), seconds);
    }

    /// <summary>Pose of a tracked device in tracking space (relative to the play area floor).</summary>
    public static bool TryGetPose(XRNode node, out Vector3 pos, out Quaternion rot)
    {
        pos = Vector3.zero; rot = Quaternion.identity;
        XRDevice d = XRDevices.GetDeviceAtXRNode(node);
        if (!d.isValid) return false;
        bool ok;
        if (node == XRNode.Head || node == XRNode.CenterEye)
        {
            ok = d.TryGetFeatureValue(XRUsages.centerEyePosition, out pos);
            if (!ok) ok = d.TryGetFeatureValue(XRUsages.devicePosition, out pos);
            if (!d.TryGetFeatureValue(XRUsages.centerEyeRotation, out rot)) d.TryGetFeatureValue(XRUsages.deviceRotation, out rot);
        }
        else
        {
            ok = d.TryGetFeatureValue(XRUsages.devicePosition, out pos);
            d.TryGetFeatureValue(XRUsages.deviceRotation, out rot);
        }
        return ok;
    }

    /// <summary>Ask the runtime for floor-level tracking so the real head height is used.</summary>
    public static void RequestFloorOrigin()
    {
        List<UnityEngine.XR.XRInputSubsystem> subs = new List<UnityEngine.XR.XRInputSubsystem>();
        SubsystemManager.GetSubsystems(subs);
        foreach (UnityEngine.XR.XRInputSubsystem s in subs)
            s.TrySetTrackingOriginMode(UnityEngine.XR.TrackingOriginModeFlags.Floor);
    }
}
