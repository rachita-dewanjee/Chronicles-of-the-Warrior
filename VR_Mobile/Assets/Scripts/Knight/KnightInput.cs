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
    static int cycle; public static string TestSeen = "";
    public static bool Locked; public static Vector3 ScriptedDir;   // cutscenes: player input off, the knight runs along ScriptedDir (world)
    void Update()
    {
        var kb = Keyboard.current; var mouse = Mouse.current; var pad = Gamepad.current;
        Vector2 move = Vector2.zero, look = Vector2.zero;
        bool sprint = false, block = false, light = false, heavy = false, dodge = false, lockOn = false;

        // GTA V style controls (see the Controls screen in the pause menu)
        // Keyboard / mouse: WASD move, mouse camera, Shift (hold) sprint, LMB light attack, R heavy attack, RMB (hold) block,
        //   Space dodge, Q / middle mouse lock-on, E kick, G jump slam, Z spin, C overhead slam, F mount / dismount,
        //   1 / 2 / 3 or Tab weapons, Esc / P pause
        // Controller (Xbox / PlayStation): LS move, RS camera, A/Cross (hold) sprint, RT/R2 light, B/Circle heavy, LT/L2 (hold) block,
        //   RB/R1 dodge, X/Square jump slam, LB/L1 spin, L3 kick, R3 lock-on, Y/Triangle mount, D-pad weapons, Start/Options pause
        if (kb != null)
        {
            move.x = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1 : 0) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1 : 0);
            move.y = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0);
            sprint |= kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            dodge |= kb.spaceKey.wasPressedThisFrame;
            heavy |= kb.rKey.wasPressedThisFrame;
            lockOn |= kb.qKey.wasPressedThisFrame;
        }
        if (mouse != null)
        {
            look += mouse.delta.ReadValue() * mouseSensitivity;
            light |= mouse.leftButton.wasPressedThisFrame;
            block |= mouse.rightButton.isPressed;
            lockOn |= mouse.middleButton.wasPressedThisFrame;
        }
        if (pad != null)
        {
            var ls = pad.leftStick.ReadValue();
            if (ls.sqrMagnitude > move.sqrMagnitude) move = ls;
            look += pad.rightStick.ReadValue() * stickSensitivity * Time.deltaTime;
            sprint |= pad.buttonSouth.isPressed;
            light |= pad.rightTrigger.wasPressedThisFrame;
            heavy |= pad.buttonEast.wasPressedThisFrame;
            block |= pad.leftTrigger.isPressed;
            dodge |= pad.rightShoulder.wasPressedThisFrame;
            lockOn |= pad.rightStickButton.wasPressedThisFrame;
        }
        int weapon = -1;
        if (kb != null) { if (kb.digit1Key.wasPressedThisFrame) weapon = 0; if (kb.digit2Key.wasPressedThisFrame) weapon = 1; if (kb.digit3Key.wasPressedThisFrame) weapon = 2; if (kb.tabKey.wasPressedThisFrame) weapon = cycle = (cycle + 1) % 3; }
        if (pad != null) { if (pad.dpad.left.wasPressedThisFrame) weapon = 0; if (pad.dpad.right.wasPressedThisFrame) weapon = 1; if (pad.dpad.down.wasPressedThisFrame) weapon = 2; }
        if (weapon >= 0) cycle = weapon;
        WeaponPressed = weapon;
        MountPressed = (kb != null && kb.fKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame);
        TauntPressed = kb != null && kb.tKey.wasPressedThisFrame;
        StaffPushPressed = kb != null && kb.vKey.wasPressedThisFrame;
        StancePressed = kb != null && kb.yKey.wasPressedThisFrame;
        SwirlPressed = (kb != null && kb.jKey.wasPressedThisFrame) || (mouse != null && mouse.backButton.wasPressedThisFrame) || (pad != null && pad.selectButton.wasPressedThisFrame);
        KickPressed = (kb != null && kb.eKey.wasPressedThisFrame) || (pad != null && pad.leftStickButton.wasPressedThisFrame);
        BackJumpPressed = kb != null && kb.leftCtrlKey.wasPressedThisFrame;
        LeapBlowPressed = kb != null && kb.bKey.wasPressedThisFrame;
        SpecialPressed = false;
        SlamPressed = kb != null && kb.cKey.wasPressedThisFrame;
        SpinHeld = (kb != null && kb.zKey.wasPressedThisFrame) || (pad != null && pad.leftShoulder.wasPressedThisFrame);
        DirectAttack = -1;
        AutoComboPressed = false;
        JumpSlamPressed = (kb != null && kb.gKey.wasPressedThisFrame) || (pad != null && pad.buttonWest.wasPressedThisFrame) || (pad is UnityEngine.InputSystem.DualShock.DualShockGamepad ds && ds.touchpadButton.wasPressedThisFrame);
        if (CoWVR.Active)   // Meta Quest controllers (see CoWVR.cs)
        {
            if (CoWVR.Move.sqrMagnitude > move.sqrMagnitude) move = CoWVR.Move;
            sprint |= CoWVR.Sprint; block |= CoWVR.Block; light |= CoWVR.Light; heavy |= CoWVR.Heavy; dodge |= CoWVR.Dodge; lockOn |= CoWVR.LockOn;
            KickPressed |= CoWVR.Kick; JumpSlamPressed |= CoWVR.JumpSlam; SpinHeld |= CoWVR.Spin; MountPressed |= CoWVR.Mount; look = Vector2.zero;
        }
        if (CoWMobile.Active)   // phone touch controls (see CoWMobile.cs)
        {
            if (CoWMobile.Move.sqrMagnitude > move.sqrMagnitude) move = CoWMobile.Move;
            if (CoWMobile.Light) TestSeen += "Light,"; if (CoWMobile.Heavy) TestSeen += "Heavy,"; if (CoWMobile.Dodge) TestSeen += "Dodge,"; if (CoWMobile.Block) TestSeen += "Block,"; if (CoWMobile.Kick) TestSeen += "Kick,"; if (CoWMobile.JumpSlam) TestSeen += "JumpSlam,"; if (CoWMobile.Spin) TestSeen += "Spin,"; if (CoWMobile.LockOn) TestSeen += "LockOn,"; if (CoWMobile.Mount) TestSeen += "Mount,"; if (CoWMobile.Weapon) TestSeen += "Weapon,"; if (CoWMobile.Sprint) TestSeen += "Sprint,";
            look += CoWMobile.Look;
            sprint |= CoWMobile.Sprint; block |= CoWMobile.Block; light |= CoWMobile.Light; heavy |= CoWMobile.Heavy; dodge |= CoWMobile.Dodge; lockOn |= CoWMobile.LockOn;
            KickPressed |= CoWMobile.Kick; JumpSlamPressed |= CoWMobile.JumpSlam; SpinHeld |= CoWMobile.Spin; MountPressed |= CoWMobile.Mount;
            if (CoWMobile.Weapon) WeaponPressed = cycle = (cycle + 1) % 3;
        }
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
