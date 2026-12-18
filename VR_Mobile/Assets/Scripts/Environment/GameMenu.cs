using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// AAA-style title + pause menu (OnGUI), centred, sized from screen height. Title on first launch in PondGlade; Esc / Options pauses.
public class GameMenu : MonoBehaviour
{
    enum Mode { None, Title, Pause }
    static GameMenu inst; static bool titleShown;
    bool controls; static readonly string[,] binds = {   // GTA V style
        { "Move", "Left Stick", "W A S D" }, { "Camera", "Right Stick", "Mouse" }, { "Sprint (hold)", "A / Cross", "Shift" }, { "Light Attack", "RT / R2", "Left Click" },
        { "Heavy Attack", "B / Circle", "R" }, { "Block / Parry (hold)", "LT / L2", "Right Click" }, { "Dodge", "RB / R1", "Space" }, { "Jump Slam", "X / Square", "G" },
        { "Kick", "L3", "E" }, { "Spin Attack", "LB / L1", "Z" }, { "Lock On", "R3", "Q / Middle Click" }, { "Mount / Dismount", "Y / Triangle", "F" },
        { "Switch Weapon", "D-Pad Left / Right / Down", "1 / 2 / 3 / Tab" }, { "Send Wolf", "D-Pad Up", "V" }, { "Pause", "Start / Options", "Esc" } };
    static readonly string[,] vrBinds = {   // same as our graveyard game
        { "Move", "Left Stick", "W A S D" }, { "Snap Turn", "Right Stick Left / Right", "Mouse" }, { "Sword Strike", "SWING your right hand", "Left Click" }, { "Block", "RAISE the shield / LT", "Right Click" },
        { "Light Attack", "Right Trigger", "Left Click" }, { "Heavy Attack", "Right Grip", "R" }, { "Dodge", "Pull Right Stick Back", "Space" }, { "Jump Slam", "A", "G" },
        { "Kick", "B", "E" }, { "Spin Attack", "X", "Z" }, { "Send Wolf / Pray", "Y", "V / Q" }, { "Mount / Dismount", "Left Grip", "F" },
        { "Sprint", "Click Left Stick", "Shift" }, { "1st / 3rd Person", "Click Right Stick", "-" }, { "Pause / Menus", "Menu  -  Stick + A / B", "Esc" } };
    static readonly string[,] touchBinds = {   // PUBG style
        { "Move", "Left side: drag", "W A S D" }, { "Sprint", "Joystick to edge", "Hold Shift" }, { "Sprint Lock", "Slide thumb up to RUN", "-" }, { "Camera", "Right side: drag", "Mouse" },
        { "Light Attack", "ATTACK (or left ATK)", "Left Click" }, { "Heavy Attack", "HEAVY", "R" }, { "Block / Parry", "BLOCK (hold)", "Right Click" }, { "Dodge", "DODGE", "Space" },
        { "Kick", "KICK", "E" }, { "Spin Attack", "SPIN", "Z" }, { "Jump Slam", "SLAM", "G" }, { "Lock On", "LOCK", "Q" },
        { "Switch Weapon", "WEAPON", "Tab" }, { "Mount / Dismount", "HORSE", "F" }, { "Pause", "II (top) / Back", "Esc" } };
    readonly Rect[] itemRects = new Rect[8]; int itemCount, tapFrame = -1;
    Mode mode; int sel; float fade, open; bool wasLocked; Font serif, sans; Texture2D px;
    static readonly string[] titleItems = { "New Game", "Controls", "Exit Game" };
    static readonly string[] vrPauseItems = { "Resume", "View: First / Third Person", "Controls", "Restart Chapter", "Main Menu", "Exit Game" };
    static readonly string[] pauseItems = { "Resume", "Controls", "Restart Chapter", "Main Menu", "Exit Game" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { titleShown = false; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isBatchMode || inst) return;   // trailer recorder runs headless: no menu
        inst = new GameObject("Game Menu").AddComponent<GameMenu>(); DontDestroyOnLoad(inst.gameObject);
        if (SceneManager.GetActiveScene().name == "PondGlade" && !TimeSkip.Continuing) inst.Open(Mode.Title);
    }
    public static void ShowTitle() { if (inst) inst.Open(Mode.Title); }
    public static bool IsOpen => inst && inst.mode != Mode.None;
    // read by the VR menu screen (CoWVRHud) to draw this menu in the headset
    public static bool IsTitleMenu => inst && inst.mode == Mode.Title;
    public static bool ShowingControls => inst && inst.controls;
    public static int Selected => inst ? inst.sel : 0;
    public static string[] Items => !inst ? new string[0] : (inst.mode == Mode.Title ? titleItems : CoWVR.Active ? vrPauseItems : pauseItems);
    public static string[,] VRBinds => vrBinds;
    // used by the editor auto-test
    public static void TestChoose(string item) { if (inst) inst.Choose(item); }
    public static Rect TestItemRect(int i) => inst ? inst.itemRects[i] : default;
    public static void TestPause() { if (inst) inst.Open(Mode.Pause); }

    void Awake()
    {
        serif = CoWFonts.OS(new[] { "Georgia", "Times New Roman" }, 64);
        sans = CoWFonts.OS(new[] { "Segoe UI", "Arial" }, 32);
        px = new Texture2D(1, 1); px.SetPixel(0, 0, Color.white); px.Apply();
    }

    void Open(Mode m)
    {
        if (mode == Mode.None) wasLocked = KnightInput.Locked;
        mode = m; sel = 0; open = 0f; if (m == Mode.Title) { titleShown = true; fade = 1f; }
        KnightInput.Locked = true; AudioListener.pause = m == Mode.Pause; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }
    void Close()
    {
        mode = Mode.None; Time.timeScale = 1f; AudioListener.pause = false; KnightInput.Locked = wasLocked;
        Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
    }

    void Update()
    {
        var kb = Keyboard.current; var gp = Gamepad.current;
        bool menuBtn = (CoWVR.Active && VRInput.Down(VRInput.Menu)) || (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.startButton.wasReleasedThisFrame && !RtxToggle.OptionsUsed);   /* tap Options = pause; hold = RTX */
        if (mode == Mode.None && !titleShown && SceneManager.GetActiveScene().name == "PondGlade" && !TimeSkip.Continuing) { Open(Mode.Title); return; }   /* failsafe: title always first */
        if (mode == Mode.None) { if (menuBtn && !ChurchEnding.Playing) Open(Mode.Pause); return; }
        Time.timeScale = 0f; KnightInput.Locked = true; open = Mathf.MoveTowards(open, 1f, Time.unscaledDeltaTime * 2.5f); fade = Mathf.MoveTowards(fade, 0f, Time.unscaledDeltaTime * 0.6f);
        if (controls) { if ((Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame && Time.frameCount != tapFrame) || ok0(kb, gp) || menuBtn || (kb != null && kb.escapeKey.wasPressedThisFrame) || (gp != null && gp.buttonEast.wasPressedThisFrame)) controls = false; return; }
        var items = (mode == Mode.Title ? titleItems : CoWVR.Active ? vrPauseItems : pauseItems);
        var touch = Touchscreen.current;   // phones: tap an option (works even if the OS sends no mouse events to the menu)
        if (touch != null && touch.primaryTouch.press.wasPressedThisFrame && open > 0.5f && Time.frameCount != tapFrame)
        {
            var tp = touch.primaryTouch.position.ReadValue(); tp.y = Screen.height - tp.y;
            for (int i = 0; i < Mathf.Min(itemCount, items.Length); i++)
                if (itemRects[i].Contains(tp)) { tapFrame = Time.frameCount; sel = i; Choose(items[i]); return; }
        }
        bool up = (CoWVR.Active && VRInput.MenuVertical < 0) || (kb != null && (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)) || (gp != null && (gp.dpad.up.wasPressedThisFrame || gp.leftStick.up.wasPressedThisFrame));
        bool dn = (CoWVR.Active && VRInput.MenuVertical > 0) || (kb != null && (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)) || (gp != null && (gp.dpad.down.wasPressedThisFrame || gp.leftStick.down.wasPressedThisFrame));
        if (up) sel = (sel + items.Length - 1) % items.Length; if (dn) sel = (sel + 1) % items.Length;
        if (up || dn) Haptics.Pulse(0.15f, 0.05f, 0.05f);
        bool ok = (CoWVR.Active && (VRInput.Down(VRInput.A) || VRInput.Down(VRInput.RTrigger))) || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (gp != null && gp.buttonSouth.wasPressedThisFrame);
        if (mode == Mode.Pause && (menuBtn || (CoWVR.Active && VRInput.Down(VRInput.B)) || (gp != null && gp.buttonEast.wasPressedThisFrame))) { Close(); return; }
        if (ok && open > 0.5f) Choose(items[sel]);
    }

    static bool ok0(Keyboard kb, Gamepad gp) => (CoWVR.Active && VRInput.Down(VRInput.A)) || (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (gp != null && gp.buttonSouth.wasPressedThisFrame);
    void Choose(string item)
    {
        switch (item)
        {
            case "Controls": controls = true; break;
            case "New Game": Close(); if (SceneManager.GetActiveScene().name == "PondGlade") CineFx.PlayHeroIntro(); break;
            case "Resume": Close(); break;
            case "View: First / Third Person": CoWVR.ToggleView(); Close(); break;
            case "Restart Chapter": Close(); SceneManager.LoadScene(SceneManager.GetActiveScene().name); break;
            case "Main Menu": ReturnToTitle(); break;
            case "Exit Game":
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }
    public static void ReturnToTitle()
    {
        TimeSkip.Continuing = false; DarkKnightAI.Scripted = false; DarkKnightAI.HealthFloor = 0f; CharacterForm.IsSamurai = false; MountedCombat.Active = MountedCombat.Companions = MountedCombat.Finished = false;
        WeepingPortal.Held = false; RainStorm.Hold = false; KnightInput.ScriptedDir = Vector3.zero; Time.timeScale = 1f; AudioListener.pause = false;
        if (inst) { inst.mode = Mode.None; inst.wasLocked = false; }
        SceneManager.LoadScene("PondGlade"); if (inst) inst.Open(Mode.Title);
    }

    void OnGUI()
    {
        if (mode == Mode.None) return;
        GUI.depth = -100; float W = Screen.width, H = Screen.height, e = open * open * (3f - 2f * open), cx = W * 0.5f;
        Fill(0, 0, W, H, new Color(0, 0, 0, (mode == Mode.Title ? 0.5f : 0.62f) * e));
        for (int i = 0; i < 16; i++) { float a = 0.05f * e * (1f - i / 16f); Fill(0, 0, W, H * 0.02f * i, new Color(0, 0, 0, a)); Fill(0, H - H * 0.02f * i, W, H * 0.02f * i, new Color(0, 0, 0, a)); }   // soft vignette
        float bar = H * 0.08f * e; Fill(0, 0, W, bar, Color.black); Fill(0, H - bar, W, bar, Color.black);
        if (fade > 0f) Fill(0, 0, W, H, new Color(0, 0, 0, fade));

        var gold = new Color(0.93f, 0.8f, 0.55f, e); float y;
        if (controls) { if (Event.current.type == EventType.MouseDown && open > 0.5f) { controls = false; return; } DrawControls(W, H, cx, gold, e); return; }   /* tap anywhere = back */
        if (mode == Mode.Title)
        {   y = H * 0.2f;
            Txt(y, "CHRONICLES", serif, H * 0.1f, gold, true);
            Txt(y + H * 0.115f, "OF  THE  WARRIOR", serif, H * 0.04f, new Color(0.92f, 0.92f, 0.94f, 0.9f * e), false);
            float lw = W * 0.24f * e; Fill(cx - lw * 0.5f, y + H * 0.185f, lw, Mathf.Max(1f, H * 0.002f), gold);
            y += H * 0.27f; }
        else
        {   y = H * 0.24f; Txt(y, "PAUSED", serif, H * 0.075f, gold, true);
            float lw = W * 0.16f * e; Fill(cx - lw * 0.5f, y + H * 0.1f, lw, Mathf.Max(1f, H * 0.002f), gold); y += H * 0.16f; }

        var items = (mode == Mode.Title ? titleItems : CoWVR.Active ? vrPauseItems : pauseItems); var mouse = Event.current.mousePosition; float fs = H * 0.036f, step = H * 0.068f;
        for (int i = 0; i < items.Length; i++)
        {
            float iy = y + i * step; var r = new Rect(cx - W * 0.15f, iy - fs * 0.2f, W * 0.3f, step * 0.9f);
            if (Event.current.type == EventType.MouseMove && r.Contains(mouse)) sel = i;
            itemRects[i] = r; itemCount = items.Length;
            if (Event.current.type == EventType.MouseDown && r.Contains(mouse) && Time.frameCount != tapFrame) { tapFrame = Time.frameCount; sel = i; Choose(items[i]); return; }
            bool on = i == sel; float pulse = on ? 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 4f) : 1f;
            float tw = Style(sans, fs).CalcSize(new GUIContent(items[i].ToUpper())).x;
            if (on) { float d = H * 0.011f; var gc = new Color(gold.r, gold.g, gold.b, e * pulse);
                Fill(cx - tw * 0.5f - H * 0.045f, iy + fs * 0.55f, d, d, gc); Fill(cx + tw * 0.5f + H * 0.045f - d, iy + fs * 0.55f, d, d, gc);
                Fill(cx - tw * 0.6f, iy + fs * 1.45f, tw * 1.2f, 1f, new Color(gold.r, gold.g, gold.b, 0.45f * e)); }
            Txt(iy, items[i].ToUpper(), sans, fs, on ? new Color(1f, 0.92f, 0.75f, e) : new Color(0.72f, 0.72f, 0.76f, 0.75f * e), on);
        }
        if (CoWMobile.Active) Txt(H - bar - H * 0.055f, "Tap an option", sans, H * 0.026f, new Color(0.8f, 0.8f, 0.82f, 0.65f * e), false); else Txt(H - bar - H * 0.055f, "↑↓  Select          ✕ / Enter  Confirm" + (mode == Mode.Pause ? "          ○ / Esc  Back" : ""), sans, H * 0.02f, new Color(0.8f, 0.8f, 0.82f, 0.65f * e), false);
    }

    void DrawControls(float W, float H, float cx, Color gold, float e)
    {
        Fill(0, 0, W, H, new Color(0, 0, 0, 0.55f * e)); Txt(H * 0.1f, "CONTROLS", serif, H * 0.06f, gold, true);
        float lw = W * 0.2f; Fill(cx - lw * 0.5f, H * 0.18f, lw, Mathf.Max(1f, H * 0.002f), gold);
        float fs = H * 0.022f, row = H * 0.036f, y = H * 0.22f, c1 = cx - W * 0.3f, c2 = cx - W * 0.02f, c3 = cx + W * 0.17f;
        var hd = Style(sans, fs); hd.alignment = TextAnchor.UpperLeft; hd.normal.textColor = gold;
        GUI.Label(new Rect(c1, y, W * 0.3f, row), "ACTION", hd); var binds = CoWVR.Active ? vrBinds : CoWMobile.Active ? touchBinds : GameMenu.binds; GUI.Label(new Rect(c2, y, W * 0.2f, row), CoWVR.Active ? "META QUEST" : CoWMobile.Active ? "TOUCH" : "CONTROLLER", hd); GUI.Label(new Rect(c3, y, W * 0.2f, row), "KEYBOARD / MOUSE", hd); y += row * 1.3f;
        var st = Style(sans, fs); st.alignment = TextAnchor.UpperLeft;
        for (int i = 0; i < binds.GetLength(0); i++)
        {   if (i % 2 == 0) Fill(c1 - W * 0.01f, y - row * 0.1f, (c3 + W * 0.15f) - c1 + W * 0.01f, row, new Color(1f, 1f, 1f, 0.04f * e));
            st.normal.textColor = new Color(0.95f, 0.95f, 0.97f, e); GUI.Label(new Rect(c1, y, W * 0.3f, row), binds[i, 0], st);
            st.normal.textColor = new Color(0.8f, 0.8f, 0.84f, e); GUI.Label(new Rect(c2, y, W * 0.2f, row), binds[i, 1], st); GUI.Label(new Rect(c3, y, W * 0.2f, row), binds[i, 2], st); y += row; }
        Txt(H * 0.9f, CoWMobile.Active ? "Tap anywhere to go back" : "○ / Esc  Back", sans, H * 0.02f, new Color(0.8f, 0.8f, 0.82f, 0.65f * e), false);
    }

    static GUIStyle Style(Font f, float size)
    {
        var st = new GUIStyle(GUI.skin.label) { font = f, fontSize = Mathf.Max(8, Mathf.RoundToInt(size)), alignment = TextAnchor.UpperCenter, wordWrap = false, clipping = TextClipping.Overflow };
        st.padding = new RectOffset(0, 0, 0, 0); st.margin = new RectOffset(0, 0, 0, 0); return st;
    }
    void Fill(float x, float y, float w, float h, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), px); GUI.color = o; }
    void Txt(float y, string s, Font f, float size, Color c, bool glow)
    {
        float W = Screen.width; var st = Style(f, size);
        for (int i = 0; i < 12 && st.CalcSize(new GUIContent(s)).x > W * 0.9f; i++) st.fontSize = Mathf.RoundToInt(st.fontSize * 0.9f);   // never spill
        float h = st.fontSize * 1.6f;
        st.normal.textColor = new Color(0, 0, 0, c.a * 0.7f); GUI.Label(new Rect(st.fontSize * 0.04f, y + st.fontSize * 0.05f, W, h), s, st);
        if (glow) { st.normal.textColor = new Color(c.r, c.g * 0.8f, c.b * 0.5f, c.a * 0.18f); for (int i = -1; i <= 1; i += 2) GUI.Label(new Rect(i * st.fontSize * 0.03f, y, W, h), s, st); }
        st.normal.textColor = c; GUI.Label(new Rect(0, y, W, h), s, st);
    }
}
