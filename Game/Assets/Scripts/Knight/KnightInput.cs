using UnityEngine;
using UnityEngine.InputSystem;

// Reads keyboard/mouse and gamepad directly (project uses the new Input System only).
// Keyboard: WASD move, Shift sprint, LMB light, RMB heavy, Space dodge, F (hold) block, Middle mouse / Tab lock-on.
// Gamepad (DualSense): LS move, RS camera, Square light, Circle heavy/fire, Triangle overhead slam, Cross kick, R1 dodge, L1 block, L2 spin, R2 (hold) sprint, R3 lock-on, touchpad leap slam.
public class KnightInput : MonoBehaviour
{
    public float mouseSensitivity = 0.12f;
    public float stickSensitivity = 160f;

    public Vector2 Move { get; private set; }
    public Vector2 Look { get; private set; }
    public bool Sprint { get; private set; }
    public bool Block { get; private set; }
    public bool LightPressed { get; private set; }
    public bool HeavyPressed { get; private set; }
    public bool DodgePressed { get; private set; }
    public bool LockPressed { get; private set; }
    public bool MountPressed { get; private set; }       // H / D-pad up: mount or dismount the horse
    public bool SpecialPressed { get; private set; }
    public bool TauntPressed { get; private set; }
    public bool StaffPushPressed { get; private set; }
    public bool StancePressed { get; private set; }
    public bool SwirlPressed { get; private set; }       // J / mouse back button / R3: full swirl into a landing strike
    public bool KickPressed { get; private set; }        // T: martial-arts kick (chains off sword / staff hits)
    public bool BackJumpPressed { get; private set; }    // Left Ctrl: acrobatic back-jump (Alt+Space is an OS shortcut)     // Y: switch samurai stance (Water / Stone)   // V: extending staff thrust
    public bool LeapBlowPressed { get; private set; }    // B: high leap overhead staff blow       // T: swagger staff twirl + shoulder rest
    public bool SlamPressed { get; private set; }        // E / RT: overhead slam
    public bool SpinHeld { get; private set; }           // R / LT: spin attack (single press)
    public bool AutoComboPressed { get; private set; }   // Z: plays the full 3-hit combo from one press
    public bool JumpSlamPressed { get; private set; }    // G / A: leap high and slam down
    public int DirectAttack { get; private set; } = -1;   // Z / X / C: combo attacks 1 / 2 / 3 on their own keys     // Q / RB: weapon special (staff: spin on the staff tip)
    public int WeaponPressed { get; private set; } = -1; // 0 = sword (1 / D-pad left), 1 = staff (2 / D-pad right)

    public static bool BotOn, BotSprint, BotBlock, BotLight, BotHeavy, BotDodge; public static Vector2 BotMove;
    public static bool Locked; public static Vector3 ScriptedDir;   // cutscenes: player input off, the knight runs along ScriptedDir (world)
    void Update()
    {
        var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
        Vector2 move = Vector2.zero, look = Vector2.zero;
        bool sprint = false, block = false, light = false, heavy = false, dodge = false, lockOn = false;

        if (kb != null)
        {
            // WASD and arrow keys both move
            move.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
            move.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
            sprint |= kb.leftShiftKey.isPressed;
            block |= kb.fKey.isPressed;
            dodge |= kb.leftShiftKey.wasPressedThisFrame;   // tap Shift = dash, keep holding = sprint
            lockOn |= kb.tabKey.wasPressedThisFrame;
        }
        if (mouse != null)
        {
            look += mouse.delta.ReadValue() * mouseSensitivity;
            light |= mouse.leftButton.wasPressedThisFrame;
            heavy |= mouse.rightButton.wasPressedThisFrame;
            lockOn |= mouse.middleButton.wasPressedThisFrame;
        }
        if (pad != null)
        {
            var ls = pad.leftStick.ReadValue();
            if (ls.sqrMagnitude > move.sqrMagnitude) move = ls;
            look += pad.rightStick.ReadValue() * stickSensitivity * Time.deltaTime;
            sprint |= pad.leftStickButton.isPressed || pad.rightTrigger.isPressed;   // hold R2 (or L3) to sprint
            block |= pad.leftShoulder.isPressed;
            light |= pad.buttonWest.wasPressedThisFrame;
            heavy |= pad.buttonEast.wasPressedThisFrame;          // Circle: heavy / fire blade (same as right click)
            dodge |= pad.rightShoulder.wasPressedThisFrame;       // R1: dodge
            lockOn |= pad.leftShoulder.isPressed && pad.rightShoulder.wasPressedThisFrame;   /* R3 is now the swirl; lock-on = L1 + R1 */
        }
        int weapon = -1;
        if (kb != null) { if (kb.digit1Key.wasPressedThisFrame) weapon = 0; if (kb.digit2Key.wasPressedThisFrame) weapon = 1; if (kb.digit3Key.wasPressedThisFrame) weapon = 2; }
        if (pad != null) { if (pad.dpad.left.wasPressedThisFrame) weapon = 0; if (pad.dpad.right.wasPressedThisFrame) weapon = 1; if (pad.dpad.down.wasPressedThisFrame) weapon = 2; }   // D-pad: left sword, right morning star, down both
        WeaponPressed = weapon;
        MountPressed = (kb != null && kb.hKey.wasPressedThisFrame) || (pad != null && pad.dpad.up.wasPressedThisFrame);
        TauntPressed = kb != null && kb.tKey.wasPressedThisFrame;
        StaffPushPressed = kb != null && kb.vKey.wasPressedThisFrame;
        StancePressed = kb != null && kb.yKey.wasPressedThisFrame;
        SwirlPressed = (kb != null && kb.jKey.wasPressedThisFrame) || (mouse != null && mouse.backButton.wasPressedThisFrame) || (pad != null && pad.rightStickButton.wasPressedThisFrame);
        KickPressed = (kb != null && kb.tKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame);   // Cross: kick
        BackJumpPressed = kb != null && kb.leftCtrlKey.wasPressedThisFrame;
        LeapBlowPressed = kb != null && kb.bKey.wasPressedThisFrame;
        SpecialPressed = false;   // the "Special" clip is a laugh/taunt: removed from all controls
        SlamPressed = (kb != null && kb.eKey.wasPressedThisFrame);
        SpinHeld = (kb != null && kb.rKey.wasPressedThisFrame) || (pad != null && pad.leftTrigger.wasPressedThisFrame);
        DirectAttack = kb == null ? -1 : kb.xKey.wasPressedThisFrame ? 1 : kb.cKey.wasPressedThisFrame ? 2 : -1;
        AutoComboPressed = kb != null && kb.zKey.wasPressedThisFrame;
        JumpSlamPressed = (kb != null && kb.gKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame) || (pad is UnityEngine.InputSystem.DualShock.DualShockGamepad ds && ds.touchpadButton.wasPressedThisFrame);   // Triangle / touchpad: leap + overhead slam
        if (BotOn)   // trailer auto-fighter
        {   move = BotMove; sprint = BotSprint; block = BotBlock; light = BotLight; heavy = BotHeavy; dodge = BotDodge; look = Vector2.zero; BotLight = BotHeavy = BotDodge = false; }
        if (Locked)
        {
            look = Vector2.zero; sprint = ScriptedDir.sqrMagnitude > 0.01f; block = light = heavy = dodge = lockOn = false; move = Vector2.zero;
            var c = Camera.main; if (c && sprint) { var f = c.transform.forward; f.y = 0f; f.Normalize(); var r = c.transform.right; r.y = 0f; r.Normalize(); move = new Vector2(Vector3.Dot(ScriptedDir, r), Vector3.Dot(ScriptedDir, f)); }
            WeaponPressed = -1; SwirlPressed = MountPressed = TauntPressed = StaffPushPressed = StancePressed = KickPressed = BackJumpPressed = LeapBlowPressed = SpecialPressed = SlamPressed = SpinHeld = AutoComboPressed = JumpSlamPressed = false; DirectAttack = -1;
        }
        Move = Vector2.ClampMagnitude(move, 1f); Look = look;
        Sprint = sprint; Block = block;
        LightPressed = light; HeavyPressed = heavy; DodgePressed = dodge; LockPressed = lockOn;
    }
}
