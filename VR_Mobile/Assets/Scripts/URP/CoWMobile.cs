// Phone controls, PUBG style, + phone performance settings for the Android (and later iOS) build.
// Only switches on on a phone/tablet (or in the editor when "<project>/../_playtest/mobile.txt" exists).
//   LEFT  : floating joystick anywhere on the left half. Push to the edge = sprint.
//           Slide your thumb UP past the top = SPRINT LOCK (keeps running; touch the left side again to stop).
//           Small ATTACK button above the joystick (left-thumb attack, like PUBG's left fire button).
//   RIGHT : drag anywhere empty to turn the camera.
//           Big ATTACK button, with HEAVY / BLOCK (hold) / DODGE / KICK / SLAM / SPIN in an arc around it.
//   MAP   : PUBG-style mini-map under your health bar (you = arrow, boss = red dot). Tap it for the big map.
//   TOP   : LOCK target, WEAPON swap, HORSE (mount / dismount) under the boss bar, pause in the middle.
// KnightInput reads the static fields below, the same way it reads the Meta Quest input (CoWVR).
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

public class CoWMobile : MonoBehaviour
{
    public static bool Active { get; private set; }
    public static Vector2 Move, Look;
    public static bool Sprint, Block, Light, Heavy, Dodge, LockOn, Kick, JumpSlam, Spin, Mount, Weapon;

    static CoWMobile inst;

    enum B { Attack, AttackL, Heavy, Block, Dodge, Kick, Slam, Spin, Lock, Weapon, Mount, Pause, Count }
    static readonly string[] Labels = { "ATTACK", "ATK", "HEAVY", "BLOCK", "DODGE", "KICK", "SLAM", "SPIN", "LOCK", "WEAPON", "HORSE", "II" };
    readonly int[] btnTouch = new int[(int)B.Count];
    readonly float[] flash = new float[(int)B.Count];
    int stickId = -1, lookId = -1; Vector2 stickOrigin, stickPos, lookLast; bool sprintLock; int mapTouch = -1;
    Texture2D disc, ring, glass, arrow; Texture2D[] icons;
    Camera mapCam; RenderTexture mapRT; Transform player, bossT; bool bigMap; Texture2D px1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (inst || Application.isBatchMode) return;
        bool on = Application.isMobilePlatform;
#if UNITY_EDITOR
        on |= System.IO.File.Exists(System.IO.Path.Combine(Application.dataPath, "..", "_playtest", "mobile.txt"));
#endif
        if (!on) return;
        inst = new GameObject("CoW Mobile Controls").AddComponent<CoWMobile>();
        DontDestroyOnLoad(inst.gameObject);
        Active = true;
    }

    void Awake()
    {
        for (int i = 0; i < btnTouch.Length; i++) btnTouch[i] = -1;
        disc = MakeCircle(128, false); ring = MakeCircle(128, true); glass = Glass(128); icons = new Texture2D[(int)B.Count]; for (int i = 0; i < icons.Length; i++) icons[i] = Icon((B)i, 128); arrow = Arrow(64); px1 = Texture2D.whiteTexture;
        PhoneQuality();
        SceneManager.sceneLoaded += (s, m) => SceneQuality();
        SceneQuality();
    }

    // ---------- performance ----------
    void PhoneQuality()
    {
        if (Application.isEditor) return;   // never change the project's assets from the editor
        Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        Screen.orientation = ScreenOrientation.AutoRotation;
        Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
        QualitySettings.lodBias = 0.6f; QualitySettings.maximumLODLevel = 0;
        QualitySettings.globalTextureMipmapLimit = 1;   // half-size textures: saves a lot of phone memory
        var urp = UniversalRenderPipeline.asset;
        if (urp) { urp.renderScale = 0.75f; urp.msaaSampleCount = 1; urp.shadowDistance = 25f; urp.shadowCascadeCount = 1; }
    }

    void SceneQuality()
    {
        if (Application.isEditor) return;
        StartCoroutine(Brighten());
        foreach (var t in Terrain.activeTerrains)
        {
            t.detailObjectDensity = Mathf.Min(t.detailObjectDensity, 0.35f);
            t.detailObjectDistance = Mathf.Min(t.detailObjectDistance, 40f);
            t.treeBillboardDistance = Mathf.Min(t.treeBillboardDistance, 60f);
            t.basemapDistance = Mathf.Min(t.basemapDistance, 80f);
            t.heightmapPixelError = Mathf.Max(t.heightmapPixelError, 12f);
            t.drawInstanced = true;
        }
        foreach (var c in Camera.allCameras) c.farClipPlane = Mathf.Min(c.farClipPlane, 400f);
    }

    // phone screens read darker than a PC monitor: after the scene's own look is set up, lift the ambient light a little
    System.Collections.IEnumerator Brighten()
    {
        yield return null; yield return null; yield return null;
        const float k = 1.35f;
        RenderSettings.ambientSkyColor *= k; RenderSettings.ambientEquatorColor *= k; RenderSettings.ambientGroundColor *= k;
        RenderSettings.ambientLight *= k; RenderSettings.ambientIntensity *= k;
    }

    // ---------- layout (IMGUI coordinates: origin top-left, inside the phone's safe area) ----------
    Rect Safe { get { var s = Screen.safeArea; return new Rect(s.x, Screen.height - s.yMax, s.width, s.height); } }

    Vector2 Pos(B b)
    {
        var sa = Safe; float W = sa.xMax, H = Screen.height, L = sa.x, T = sa.y, Bm = sa.yMax, u = sa.height;
        Vector2 atk = new Vector2(W - u * 0.27f, Bm - u * 0.25f);
        Vector2 Arc(float deg) { float a = deg * Mathf.Deg2Rad; return atk + new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * u * 0.29f; }
        switch (b)
        {
            case B.Attack:  return atk;
            case B.Spin:    return Arc(214f);
            case B.Heavy:   return Arc(181f);
            case B.Block:   return Arc(148f);
            case B.Dodge:   return Arc(115f);
            case B.Kick:    return Arc(82f);
            case B.Slam:    return Arc(50f);
            case B.AttackL: return new Vector2(L + u * 0.16f, Bm - u * 0.5f);
            case B.Lock:    return new Vector2(W - u * 0.09f, T + u * 0.27f);
            case B.Weapon:  return new Vector2(W - u * 0.25f, T + u * 0.27f);
            case B.Mount:   return new Vector2(W - u * 0.41f, T + u * 0.27f);
            default:        return new Vector2((L + W) * 0.5f, T + u * 0.07f);   // Pause
        }
    }
    float Radius(B b) { float u = Safe.height; return u * (b == B.Attack ? 0.115f : b == B.Pause ? 0.045f : b == B.Lock || b == B.Weapon || b == B.Mount ? 0.052f : b == B.AttackL ? 0.068f : 0.064f); }
    float StickR => Safe.height * 0.12f;
    Vector2 StickHome { get { var sa = Safe; return new Vector2(sa.x + sa.height * 0.28f, sa.yMax - sa.height * 0.27f); } }

    int Hit(Vector2 p)
    {
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < (int)B.Count; i++)
        {
            float d = Vector2.Distance(p, Pos((B)i)), r = Radius((B)i) * 1.2f;
            if (d < r && d / r < bd) { bd = d / r; best = i; }
        }
        return best;
    }

    // ---------- mini-map (top-down camera into a small texture) ----------
    Rect MapRect { get { var sa = Safe; float u = sa.height; return bigMap ? new Rect((sa.x + sa.xMax) * 0.5f - u * 0.42f, sa.y + u * 0.08f, u * 0.84f, u * 0.84f) : new Rect(sa.x + u * 0.04f, sa.y + u * 0.13f, u * 0.26f, u * 0.26f); } }

    void LateUpdate()
    {
        if (!player) { var kc = FindAnyObjectByType<KnightController>(); if (kc) player = kc.transform; }
        if (!bossT) { var bk = FindAnyObjectByType<DarkKnightAI>(); if (bk) bossT = bk.transform; }
        if (!player) { if (mapCam) mapCam.enabled = false; return; }
        if (!mapCam)
        {
            mapRT = new RenderTexture(256, 256, 16) { name = "MiniMap" };
            mapCam = new GameObject("Mini-Map Camera").AddComponent<Camera>(); DontDestroyOnLoad(mapCam.gameObject);
            mapCam.orthographic = true; mapCam.targetTexture = mapRT; mapCam.clearFlags = CameraClearFlags.SolidColor; mapCam.backgroundColor = new Color(0.08f, 0.1f, 0.08f, 1f);
            mapCam.nearClipPlane = 0.1f; mapCam.farClipPlane = 60f; mapCam.depth = -10; mapCam.allowHDR = false; mapCam.allowMSAA = false;
            var ad = mapCam.GetUniversalAdditionalCameraData(); ad.renderPostProcessing = false; ad.renderShadows = false; ad.antialiasing = AntialiasingMode.None;
        }
        mapCam.orthographicSize = bigMap ? 70f : 22f;
        // just above the knight's head looking straight down: indoors you see the floor (not the roof), outdoors the ground under the trees
        mapCam.transform.SetPositionAndRotation(player.position + Vector3.up * 4.5f, Quaternion.Euler(90f, 0f, 0f));
        mapCam.enabled = !GameMenu.IsOpen && (bigMap || Time.frameCount % 3 == 0);   // a few updates a second is plenty
    }

    // ---------- input ----------
    void Update()
    {
        Light = Heavy = Dodge = LockOn = Kick = JumpSlam = Spin = Mount = Weapon = false; Look = Vector2.zero;
        for (int i = 0; i < flash.Length; i++) flash[i] = Mathf.Max(0f, flash[i] - Time.unscaledDeltaTime * 4f);
        var ts = Touchscreen.current;
        if (ts == null || GameMenu.IsOpen || KnightInput.Locked)
        {
            Move = Vector2.zero; Sprint = Block = false; stickId = lookId = -1; sprintLock = false;
            for (int i = 0; i < btnTouch.Length; i++) btnTouch[i] = -1;
            if (ts != null && KnightInput.Locked && !GameMenu.IsOpen) PauseOnly(ts);
            return;
        }
        float W = Screen.width, H = Screen.height;
        bool stickSeen = false, lookSeen = false;
        foreach (var t in ts.touches)
        {
            var ph = t.phase.ReadValue();
            if (ph == TouchPhase.None) continue;
            int id = t.touchId.ReadValue();
            Vector2 raw = t.position.ReadValue();
            Vector2 p = new Vector2(raw.x, H - raw.y);
            bool ended = ph == TouchPhase.Ended || ph == TouchPhase.Canceled;

            if (t.press.wasPressedThisFrame || ph == TouchPhase.Began)
            {
                bool owned = id == stickId || id == lookId || id == mapTouch; for (int i = 0; i < btnTouch.Length; i++) owned |= btnTouch[i] == id;
                if (!owned)
                {
                    if (MapRect.Contains(p)) { mapTouch = id; bigMap = !bigMap; Haptics.Pulse(0.2f, 0.05f, 0.05f); continue; }
                    if (bigMap) { mapTouch = id; bigMap = false; continue; }
                    int b = Hit(p);
                    if (b >= 0) { btnTouch[b] = id; flash[b] = 1f; Press((B)b); }
                    else if (p.x < W * 0.45f && stickId < 0) { stickId = id; stickOrigin = p; sprintLock = false; }
                    else if (lookId < 0) { lookId = id; lookLast = raw; }
                }
            }
            if (id == stickId)
            {
                if (ended) stickId = -1;
                else
                {
                    stickSeen = true; stickPos = p;
                    Vector2 d = p - stickOrigin; float R = StickR;
                    if (d.y < -R * 1.9f && Mathf.Abs(d.x) < R * 0.7f) { if (!sprintLock) Haptics.Pulse(0.3f, 0.1f, 0.06f); sprintLock = true; }   // thumb slid up past the top
                    if (d.magnitude > R * 2.2f) { stickOrigin = p - d.normalized * R * 2.2f; d = p - stickOrigin; }   // base follows the thumb
                    Move = Vector2.ClampMagnitude(new Vector2(d.x, -d.y) / R, 1f);
                    Sprint = d.magnitude > R * 1.25f;
                }
            }
            if (id == lookId)
            {
                if (ended) lookId = -1;
                else { lookSeen = true; Look += (raw - lookLast) * (240f / Mathf.Max(1f, W)); lookLast = raw; }
            }
            for (int i = 0; i < btnTouch.Length; i++) if (btnTouch[i] == id && ended) btnTouch[i] = -1;
            if (id == mapTouch && ended) mapTouch = -1;
        }
        if (!stickSeen) { stickId = -1; Move = sprintLock ? Vector2.up : Vector2.zero; Sprint = sprintLock; }
        if (!lookSeen) lookId = -1;
        Block = btnTouch[(int)B.Block] >= 0;
    }

    void PauseOnly(Touchscreen ts)
    {
        foreach (var t in ts.touches)
            if (t.press.wasPressedThisFrame) { var raw = t.position.ReadValue(); var p = new Vector2(raw.x, Screen.height - raw.y); if (Vector2.Distance(p, Pos(B.Pause)) < Radius(B.Pause) * 1.4f) Press(B.Pause); }
    }

    // ---- used by the editor auto-test (simulated touches) ----
    public static string TestLastPress = "";
    public static bool TestBigMap => inst && inst.bigMap;
    public static bool TestSprintLock => inst && inst.sprintLock;
    static Vector2 ToTouch(Vector2 g) => new Vector2(g.x, Screen.height - g.y);
    public static Vector2 TestButton(string name) { var b = (B)System.Enum.Parse(typeof(B), name); return inst ? ToTouch(inst.Pos(b)) : Vector2.zero; }
    public static Vector2 TestStick => inst ? ToTouch(inst.StickHome) : Vector2.zero;
    public static float TestStickR => inst ? inst.StickR : 50f;
    public static Vector2 TestMap => inst ? ToTouch(inst.MapRect.center) : Vector2.zero;

    void Press(B b)
    {
        TestLastPress = b.ToString();
        switch (b)
        {
            case B.Attack: case B.AttackL: Light = true; break;
            case B.Heavy: Heavy = true; break;
            case B.Dodge: Dodge = true; break;
            case B.Kick: Kick = true; break;
            case B.Spin: Spin = true; break;
            case B.Slam: JumpSlam = true; break;
            case B.Lock: LockOn = true; break;
            case B.Weapon: Weapon = true; break;
            case B.Mount: Mount = true; break;
            case B.Pause: GameMenu.TestPause(); break;
        }
        Haptics.Pulse(0.2f, 0.05f, 0.05f);
#if UNITY_ANDROID || UNITY_IOS
        if (b == B.Attack || b == B.Heavy || b == B.Slam) Handheld.Vibrate();
#endif
    }

    // ---------- drawing ----------
    void OnGUI()
    {
        if (GameMenu.IsOpen) return;
        GUI.depth = -50;
        float u = Safe.height;
        bool cut = KnightInput.Locked;   // cutscene: only the pause button
        var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
        if (!cut) DrawMap(st);
        if (bigMap) return;   // big map covers the controls (tap anywhere to close)
        if (!cut)
        {
            // joystick
            Vector2 o = stickId >= 0 ? stickOrigin : StickHome; float R = StickR;
            Circle(disc, o, R * 1.2f, new Color(0f, 0f, 0f, 0.25f));
            Circle(ring, o, R * 1.2f, new Color(1, 1, 1, stickId >= 0 ? 0.55f : 0.3f));
            Vector2 k = stickId >= 0 ? o + Vector2.ClampMagnitude(stickPos - o, R) : sprintLock ? o + Vector2.down * R : o;
            Circle(disc, k, R * 0.5f, new Color(1, 1, 1, stickId >= 0 || sprintLock ? 0.6f : 0.32f));
            // sprint-lock target above the stick (PUBG style)
            Vector2 lk = o + Vector2.down * R * 2.1f; float lr = R * 0.38f;
            if (stickId >= 0 || sprintLock)
            {
                Circle(sprintLock ? disc : ring, lk, lr, sprintLock ? new Color(1f, 0.8f, 0.35f, 0.75f) : new Color(1, 1, 1, 0.45f));
                st.fontSize = Mathf.RoundToInt(lr * 0.5f); st.normal.textColor = sprintLock ? Color.black : Color.white;
                GUI.Label(new Rect(lk.x - lr, lk.y - lr, lr * 2, lr * 2), "RUN", st);
            }
            if (Sprint && !sprintLock) { st.fontSize = Mathf.RoundToInt(u * 0.026f); st.normal.textColor = new Color(1f, 0.85f, 0.5f, 0.9f); GUI.Label(new Rect(o.x - 200, o.y + R * 1.3f, 400, u * 0.05f), "SPRINT", st); }
        }
        for (int i = 0; i < (int)B.Count; i++)
        {
            var b = (B)i; if (cut && b != B.Pause) continue;
            Vector2 c = Pos(b); float r = Radius(b);
            bool held = btnTouch[i] >= 0; r *= held ? 0.92f : 1f - flash[i] * 0.06f;
            Color tint = Tint(b);
            Circle(disc, c + new Vector2(0f, r * 0.06f), r * 1.06f, new Color(0f, 0f, 0f, 0.28f));                        // soft shadow
            Circle(disc, c, r, held ? new Color(tint.r * 0.45f, tint.g * 0.45f, tint.b * 0.45f, 0.62f) : new Color(0.04f, 0.04f, 0.06f, 0.48f));   // dark glass
            Circle(glass, c, r, new Color(1f, 1f, 1f, held ? 0.10f : 0.18f));                                          // top light
            Circle(ring, c, r, new Color(tint.r, tint.g, tint.b, held ? 1f : 0.85f));                                  // coloured rim
            Circle(ring, c, r * 0.9f, new Color(1f, 1f, 1f, 0.12f));                                                    // thin inner rim
            if (flash[i] > 0f) Circle(disc, c, r * (1f + (1f - flash[i]) * 0.35f), new Color(tint.r, tint.g, tint.b, flash[i] * 0.25f));   // tap pulse
            bool small = b == B.Pause;
            float isz = r * (small ? 0.9f : b == B.Attack ? 0.95f : 0.78f);
            var ic = icons[i]; var oc = GUI.color; GUI.color = new Color(1f, 1f, 1f, 0.95f);
            GUI.DrawTexture(new Rect(c.x - isz * 0.5f, c.y - isz * (small ? 0.5f : 0.62f), isz, isz), ic); GUI.color = oc;
            if (!small)
            {
                st.fontSize = Mathf.RoundToInt(r * (b == B.Attack ? 0.2f : 0.24f)); st.normal.textColor = new Color(tint.r * 0.4f + 0.6f, tint.g * 0.4f + 0.6f, tint.b * 0.4f + 0.6f, 0.95f);
                GUI.Label(new Rect(c.x - r, c.y + r * 0.28f, r * 2f, r * 0.5f), Labels[i], st);
            }
        }
    }

    void DrawMap(GUIStyle st)
    {
        if (!mapRT || !player) return;
        var r = MapRect; float u = Safe.height;
        Fill(new Rect(r.x - 3, r.y - 3, r.width + 6, r.height + 6), new Color(0f, 0f, 0f, 0.55f));
        GUI.DrawTexture(r, mapRT, ScaleMode.StretchToFill, false);
        Fill(new Rect(r.x, r.y, r.width, 2), new Color(1f, 1f, 1f, 0.5f)); Fill(new Rect(r.x, r.yMax - 2, r.width, 2), new Color(1f, 1f, 1f, 0.5f));
        Fill(new Rect(r.x, r.y, 2, r.height), new Color(1f, 1f, 1f, 0.5f)); Fill(new Rect(r.xMax - 2, r.y, 2, r.height), new Color(1f, 1f, 1f, 0.5f));
        float half = mapCam ? mapCam.orthographicSize : 22f;
        // boss: red dot (clamped to the edge when far away)
        if (bossT)
        {
            Vector3 d = bossT.position - player.position; var m = new Vector2(d.x, -d.z) / half * 0.5f;
            bool edge = Mathf.Abs(m.x) > 0.47f || Mathf.Abs(m.y) > 0.47f; m = new Vector2(Mathf.Clamp(m.x, -0.47f, 0.47f), Mathf.Clamp(m.y, -0.47f, 0.47f));
            var bp = r.center + m * r.width; float br = u * (edge ? 0.012f : 0.016f);
            var o = GUI.color; GUI.color = new Color(1f, 0.15f, 0.15f, 0.95f); GUI.DrawTexture(new Rect(bp.x - br, bp.y - br, br * 2, br * 2), disc); GUI.color = o;
        }
        // you: arrow pointing where the camera looks (PUBG style)
        var cam = Camera.main; float yaw = cam ? cam.transform.eulerAngles.y : player.eulerAngles.y;
        float ar = u * (bigMap ? 0.035f : 0.026f); var c = r.center; var mtx = GUI.matrix;
        GUIUtility.RotateAroundPivot(yaw, c);
        var oc = GUI.color; GUI.color = new Color(1f, 0.85f, 0.35f, 1f); GUI.DrawTexture(new Rect(c.x - ar, c.y - ar, ar * 2, ar * 2), arrow); GUI.color = oc; GUI.matrix = mtx;
        // north marker + hint
        st.fontSize = Mathf.RoundToInt(u * 0.024f); st.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        GUI.Label(new Rect(c.x - 20, r.y + 2, 40, u * 0.035f), "N", st);
        if (bigMap) { st.fontSize = Mathf.RoundToInt(u * 0.026f); GUI.Label(new Rect(r.x, r.yMax + 4, r.width, u * 0.04f), "Tap to close", st); }
    }
    void Fill(Rect rr, Color col) { var o = GUI.color; GUI.color = col; GUI.DrawTexture(rr, px1); GUI.color = o; }

    static Texture2D Arrow(int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n];
        Vector2 A = new Vector2(0.5f, 0.06f), B2 = new Vector2(0.85f, 0.9f), C = new Vector2(0.5f, 0.7f), D = new Vector2(0.15f, 0.9f);
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            var p = new Vector2((x + 0.5f) / n, 1f - (y + 0.5f) / n);
            bool inside = InTri(p, A, B2, C) || InTri(p, A, C, D);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(inside ? 255 : 0));
        }
        t.SetPixels32(px); t.Apply(); return t;
    }
    static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0; return !(neg && pos);
    }

    static Color Tint(B b)
    {
        switch (b)
        {
            case B.Attack: case B.AttackL: return new Color(1f, 0.78f, 0.32f);
            case B.Heavy: case B.Slam: return new Color(1f, 0.45f, 0.3f);
            case B.Block: return new Color(0.45f, 0.72f, 1f);
            case B.Dodge: return new Color(0.5f, 1f, 0.75f);
            case B.Kick: case B.Spin: return new Color(0.85f, 0.7f, 1f);
            default: return new Color(0.92f, 0.92f, 0.95f);
        }
    }

    // ---------- procedural icons (drawn once at start, anti-aliased) ----------
    static float Seg(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); return Vector2.Distance(p, a + ab * t); }
    public static Texture2D IconTex(string button, int n = 128) => Icon((B)System.Enum.Parse(typeof(B), button), n);   // shared with the VR hints
    public static Texture2D DiscTex() => MakeCircle(128, false);
    public static Texture2D ArrowTex() => Arrow(64);
    static Texture2D Icon(B b, int n)
    {
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            var p = new Vector2((x + 0.5f) / n, 1f - (y + 0.5f) / n);   // 0..1, y down like the GUI
            float d = Shape(b, p);                                       // signed distance in 0..1 units (<0 inside)
            float a = Mathf.Clamp01(0.5f - d * n * 0.9f);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        t.SetPixels32(px); t.Apply(); return t;
    }
    static float Line(Vector2 p, Vector2 a, Vector2 b, float w) => Seg(p, a, b) - w;
    static float Ring(Vector2 p, Vector2 c, float r, float w) => Mathf.Abs(Vector2.Distance(p, c) - r) - w;
    static float Shape(B b, Vector2 p)
    {
        const float W = 0.045f;
        switch (b)
        {
            case B.Attack: case B.AttackL:   // sword, point up-right
                return Mathf.Min(Line(p, new Vector2(0.3f, 0.7f), new Vector2(0.78f, 0.22f), W * 0.9f),
                       Mathf.Min(Line(p, new Vector2(0.2f, 0.58f), new Vector2(0.42f, 0.8f), W * 0.8f), Line(p, new Vector2(0.18f, 0.82f), new Vector2(0.3f, 0.7f), W * 1.1f)));
            case B.Heavy:                    // two crossed swords
                return Mathf.Min(Mathf.Min(Line(p, new Vector2(0.22f, 0.78f), new Vector2(0.78f, 0.22f), W * 0.8f), Line(p, new Vector2(0.78f, 0.78f), new Vector2(0.22f, 0.22f), W * 0.8f)),
                       Mathf.Min(Line(p, new Vector2(0.14f, 0.66f), new Vector2(0.34f, 0.86f), W * 0.7f), Line(p, new Vector2(0.86f, 0.66f), new Vector2(0.66f, 0.86f), W * 0.7f)));
            case B.Block:                    // shield
            {   var q = p - new Vector2(0.5f, 0.5f); float top = -0.3f, rim;
                float halfW = q.y < 0.05f ? 0.3f : Mathf.Lerp(0.3f, 0f, (q.y - 0.05f) / 0.3f);
                float inside = Mathf.Max(Mathf.Abs(q.x) - halfW, Mathf.Max(top - q.y, q.y - 0.35f));
                rim = Mathf.Abs(inside + 0.035f) - 0.03f; return Mathf.Min(rim, Line(p, new Vector2(0.5f, 0.28f), new Vector2(0.5f, 0.72f), W * 0.6f)); }
            case B.Dodge:                    // >> chevrons
                return Mathf.Min(Mathf.Min(Line(p, new Vector2(0.25f, 0.28f), new Vector2(0.47f, 0.5f), W), Line(p, new Vector2(0.47f, 0.5f), new Vector2(0.25f, 0.72f), W)),
                       Mathf.Min(Line(p, new Vector2(0.52f, 0.28f), new Vector2(0.74f, 0.5f), W), Line(p, new Vector2(0.74f, 0.5f), new Vector2(0.52f, 0.72f), W)));
            case B.Kick:                     // boot
                return Mathf.Min(Line(p, new Vector2(0.42f, 0.2f), new Vector2(0.42f, 0.66f), W * 1.6f), Line(p, new Vector2(0.42f, 0.7f), new Vector2(0.74f, 0.7f), W * 1.4f));
            case B.Slam:                     // down arrow onto the ground
                return Mathf.Min(Mathf.Min(Line(p, new Vector2(0.5f, 0.18f), new Vector2(0.5f, 0.62f), W), Line(p, new Vector2(0.32f, 0.46f), new Vector2(0.5f, 0.64f), W)),
                       Mathf.Min(Line(p, new Vector2(0.68f, 0.46f), new Vector2(0.5f, 0.64f), W), Line(p, new Vector2(0.2f, 0.8f), new Vector2(0.8f, 0.8f), W * 0.8f)));
            case B.Spin:                     // circular arrow
            {   var q = p - new Vector2(0.5f, 0.5f); float ang = Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg;
                float arc = ang > -40f && ang < 30f ? 1f : Ring(p, new Vector2(0.5f, 0.5f), 0.27f, W * 0.8f);
                float head = Mathf.Min(Line(p, new Vector2(0.76f, 0.38f), new Vector2(0.82f, 0.58f), W * 0.8f), Line(p, new Vector2(0.76f, 0.38f), new Vector2(0.6f, 0.5f), W * 0.8f));
                return Mathf.Min(arc, head); }
            case B.Lock:                     // crosshair
                return Mathf.Min(Ring(p, new Vector2(0.5f, 0.5f), 0.24f, W * 0.6f), Mathf.Min(Mathf.Min(Line(p, new Vector2(0.5f, 0.12f), new Vector2(0.5f, 0.32f), W * 0.6f), Line(p, new Vector2(0.5f, 0.68f), new Vector2(0.5f, 0.88f), W * 0.6f)),
                       Mathf.Min(Line(p, new Vector2(0.12f, 0.5f), new Vector2(0.32f, 0.5f), W * 0.6f), Line(p, new Vector2(0.68f, 0.5f), new Vector2(0.88f, 0.5f), W * 0.6f))));
            case B.Weapon:                   // swap arrows
                return Mathf.Min(Mathf.Min(Line(p, new Vector2(0.22f, 0.38f), new Vector2(0.76f, 0.38f), W * 0.7f), Line(p, new Vector2(0.62f, 0.26f), new Vector2(0.78f, 0.38f), W * 0.7f)),
                       Mathf.Min(Line(p, new Vector2(0.24f, 0.62f), new Vector2(0.78f, 0.62f), W * 0.7f), Line(p, new Vector2(0.38f, 0.74f), new Vector2(0.22f, 0.62f), W * 0.7f)));
            case B.Mount:                    // horseshoe
            {   var q = p - new Vector2(0.5f, 0.46f); float u = q.y > 0f ? Mathf.Abs(Mathf.Abs(q.x) - 0.24f) - W : Ring(p, new Vector2(0.5f, 0.46f), 0.24f, W);
                if (q.y > 0.3f) u = Mathf.Max(u, q.y - 0.3f); return u; }
            default:                         // pause bars
                return Mathf.Min(Mathf.Max(Mathf.Abs(p.x - 0.38f) - 0.06f, Mathf.Abs(p.y - 0.5f) - 0.22f), Mathf.Max(Mathf.Abs(p.x - 0.62f) - 0.06f, Mathf.Abs(p.y - 0.5f) - 0.22f));
        }
    }

    static Texture2D Glass(int n)   // light from above: brighter top half fading out
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[n * n]; float h = n * 0.5f;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(h, h)) / h;
            float edge = Mathf.Clamp01((0.94f - d) * n * 0.5f), top = Mathf.Clamp01((y / (float)n - 0.45f) * 2.2f);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(edge * top * top * 255));
        }
        t.SetPixels32(px); t.Apply(); return t;
    }

    static void Circle(Texture2D tex, Vector2 c, float r, Color col)
    {
        var o = GUI.color; GUI.color = col; GUI.DrawTexture(new Rect(c.x - r, c.y - r, r * 2f, r * 2f), tex); GUI.color = o;
    }

    static Texture2D MakeCircle(int n, bool ringOnly)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px = new Color32[n * n]; float h = n * 0.5f;
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(h, h)) / h;
            float a = Mathf.Clamp01((1f - d) * n * 0.5f);
            if (ringOnly) a *= Mathf.Clamp01((d - 0.9f) * n * 0.5f);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
        }
        t.SetPixels32(px); t.Apply(); return t;
    }
}
