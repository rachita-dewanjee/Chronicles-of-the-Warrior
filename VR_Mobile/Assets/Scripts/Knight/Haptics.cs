using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

// Controller feedback. DualSense over USB: native output report (rumble motors, adaptive trigger resistance, lightbar).
// DualSense over Bluetooth / other pads: Input System rumble (+ lightbar on DualSense/DualShock).
//   Pulse(low, high, seconds)  - rumble hit (low = heavy body motor, high = sharp buzz motor)
//   Crackle(seconds)           - fire / lightning crackle
//   Flash(color, seconds)      - lightbar flash over the form colour
public class Haptics : MonoBehaviour
{
    static Haptics I;
    float lowT, highT, lowV, highV, crackleUntil; Color flashC; float flashUntil, flashDur;
    float nextSend; byte[] last = new byte[48]; bool usbFailed; Gamepad pad;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { if (!I) { var g = new GameObject("Haptics"); DontDestroyOnLoad(g); I = g.AddComponent<Haptics>(); } }

    public static void Pulse(float low, float high, float seconds)
    {
        if (!I) return; float until = Time.unscaledTime + seconds;
        if (low >= I.lowV || Time.unscaledTime > I.lowT) { I.lowV = low; I.lowT = until; }
        if (high >= I.highV || Time.unscaledTime > I.highT) { I.highV = high; I.highT = until; }
    }
    float wade, wadeUntil;
    public static void Wade(float amount) { if (I) { I.wade = amount; I.wadeUntil = Time.unscaledTime + 0.15f; } }   // called every frame while moving through water
    public static void Crackle(float seconds) { if (I) I.crackleUntil = Mathf.Max(I.crackleUntil, Time.unscaledTime + seconds); }
    public static void Flash(Color c, float seconds) { if (!I) return; I.flashC = c; I.flashDur = seconds; I.flashUntil = Time.unscaledTime + seconds; }

    [StructLayout(LayoutKind.Explicit, Size = Size)]
    struct DSOut : IInputDeviceCommandInfo
    {
        public static FourCC Type => new FourCC('H', 'I', 'D', 'O');
        public const int Size = 8 + 48;
        [FieldOffset(0)] public InputDeviceCommand baseCommand;
        [FieldOffset(8 + 0)] public ulong d0;
        [FieldOffset(8 + 8)] public ulong d1;
        [FieldOffset(8 + 16)] public ulong d2;
        [FieldOffset(8 + 24)] public ulong d3;
        [FieldOffset(8 + 32)] public ulong d4;
        [FieldOffset(8 + 40)] public ulong d5;
        public FourCC typeStatic => Type;
    }

    void Update()
    {
        pad = Gamepad.current; if (pad == null) return;
        if (pad != loggedPad) { loggedPad = pad; Debug.Log($"[Haptics] controller: {pad.displayName} ({pad.GetType().Name}, {pad.description.interfaceName})"); }
        var kb = Keyboard.current; if (kb != null && kb.f9Key.wasPressedThisFrame) { Pulse(1f, 1f, 0.6f); Flash(Color.green, 0.6f); Debug.Log("[Haptics] F9 test pulse"); }
        float now = Time.unscaledTime;
        float low = now < lowT ? lowV : 0f, high = now < highT ? highV : 0f;
        if (now >= wadeUntil) wade = 0f;
        if (wade > 0f) { float step = Mathf.Pow(Mathf.Abs(Mathf.Sin(now * (4f + 5f * wade))), 8f); low = Mathf.Max(low, 0.05f * wade * step); }   // in water the feel is in the triggers, only a faint slosh in the grips
        if (now < crackleUntil) { float c = Mathf.PerlinNoise(now * 23f, 0.3f); high = Mathf.Max(high, c * c * 0.55f); low = Mathf.Max(low, 0.08f); }   // fire crackle
        if (now >= lowT) lowV = 0f; if (now >= highT) highV = 0f;

        // lightbar: knight gold / samurai blue, red pulse at low health, flashes on top
        Color baseC = CharacterForm.IsSamurai ? new Color(0.15f, 0.35f, 1f) : new Color(1f, 0.55f, 0.12f);
        var k = FindPlayer(); if (k && k.HealthFraction < 0.3f) baseC = Color.Lerp(baseC, Color.red, 0.5f + 0.5f * Mathf.Sin(now * 6f));
        if (now < flashUntil) baseC = Color.Lerp(baseC, flashC, (flashUntil - now) / Mathf.Max(0.01f, flashDur));

        if (now < nextSend) return; nextSend = now + 1f / 60f;
#if UNITY_EDITOR || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX   // DualSense HID class only exists on desktop
        if (pad is DualSenseGamepadHID ds && !usbFailed && SendUsb(ds, low, high, baseC)) return;
#endif
        pad.SetMotorSpeeds(low, high);
        if (pad is DualShockGamepad dsh) dsh.SetLightBarColor(baseC);
    }

    // DualSense USB output report 0x02 (48 bytes): rumble, both adaptive triggers, lightbar
#if UNITY_EDITOR || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX   // DualSense HID class only exists on desktop
    bool SendUsb(DualSenseGamepadHID ds, float low, float high, Color c)
    {
        var r = new byte[48];
        r[0] = 0x02;
        r[1] = 0x01 | 0x02 | 0x04 | 0x08;      // compatible rumble + haptics select + right & left trigger effects
        r[2] = 0x04;                           // lightbar control
        r[3] = (byte)(high * 255f); r[4] = (byte)(low * 255f);
        // R2 (jump slam): heavy weapon-draw resistance through the middle of the pull, then gives way
        r[11] = 0x01; r[12] = 0x10; r[13] = 0x28; r[14] = 0x00;   // R2 sprint: light springy pull on land
        if (wade > 0f) { r[11] = 0x01; r[12] = 0x00; r[13] = 0xFF; r[14] = 0; }   // in water: R2 (sprint) at full resistance - you push through the water   // in water: both triggers turn heavy and draggy
        // L2 (staff spin): light continuous tension
        r[22] = 0x01; r[23] = 0x20; r[24] = 0x50;
        if (wade > 0f) { r[22] = 0x01; r[23] = 0x00; r[24] = 0xFF; }
        r[39] = 0x02 | 0x04;                   // lightbar setup + COMPATIBLE_VIBRATION2 (newer firmware ignores rumble without it)
        r[45] = (byte)(Mathf.Clamp01(c.r) * 255f); r[46] = (byte)(Mathf.Clamp01(c.g) * 255f); r[47] = (byte)(Mathf.Clamp01(c.b) * 255f);
        bool same = true; for (int i = 0; i < 48 && same; i++) same = r[i] == last[i]; if (same) return true;
        var cmd = new DSOut { baseCommand = new InputDeviceCommand(DSOut.Type, DSOut.Size),
            d0 = System.BitConverter.ToUInt64(r, 0), d1 = System.BitConverter.ToUInt64(r, 8), d2 = System.BitConverter.ToUInt64(r, 16),
            d3 = System.BitConverter.ToUInt64(r, 24), d4 = System.BitConverter.ToUInt64(r, 32), d5 = System.BitConverter.ToUInt64(r, 40) };
        long res = ds.ExecuteCommand(ref cmd); if (!loggedOnce) { loggedOnce = true; Debug.Log($"[Haptics] DualSense USB output report: {(res >= 0 ? "OK" : "rejected -> using generic rumble")} ({res})"); }
        if (res < 0) { usbFailed = true; return false; }   // e.g. Bluetooth: fall back to the generic path
        System.Array.Copy(r, last, 48); return true;
    }
#endif

    KnightController player; float nextFind; bool loggedOnce; Gamepad loggedPad;
    KnightController FindPlayer() { if (!player && Time.unscaledTime > nextFind) { nextFind = Time.unscaledTime + 1f; player = FindAnyObjectByType<KnightController>(); } return player; }

    void OnDisable() => ResetPad();
    void OnApplicationQuit() => ResetPad();
    void ResetPad()
    {
        var p = Gamepad.current; if (p == null) return;
#if UNITY_EDITOR || UNITY_STANDALONE_WIN || UNITY_STANDALONE_OSX || UNITY_STANDALONE_LINUX   // DualSense HID class only exists on desktop
        if (p is DualSenseGamepadHID ds && !usbFailed)
        {   // motors off, trigger effects off, lightbar back to default blue
            var r = new byte[48]; r[0] = 0x02; r[1] = 0x0F; r[2] = 0x04; r[11] = 0x05; r[22] = 0x05; r[39] = 0x06; r[47] = 0xFF;
            var cmd = new DSOut { baseCommand = new InputDeviceCommand(DSOut.Type, DSOut.Size), d0 = System.BitConverter.ToUInt64(r, 0), d1 = System.BitConverter.ToUInt64(r, 8), d2 = System.BitConverter.ToUInt64(r, 16), d3 = System.BitConverter.ToUInt64(r, 24), d4 = System.BitConverter.ToUInt64(r, 32), d5 = System.BitConverter.ToUInt64(r, 40) };
            ds.ExecuteCommand(ref cmd);
        }
#endif
        p.ResetHaptics();
    }
}
