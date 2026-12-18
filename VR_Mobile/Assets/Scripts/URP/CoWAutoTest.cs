#if UNITY_EDITOR
// EDITOR-ONLY automatic play-test (not in builds). Runs only when "<project>/../_playtest/on.txt" exists.
// Goes through every main scene: starts the game from the title menu, lets the knight fight on autopilot,
// turns on VR test mode, opens the pause menu, and saves screenshots + every console error/warning to
// "<project>/../_playtest/" (autotest_log.txt, shot_*.png).
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CoWAutoTest : MonoBehaviour
{
    static string dir;
    static StreamWriter log;
    static readonly Dictionary<string, int> seen = new Dictionary<string, int>();
    static readonly string[] Scenes = { "PondGlade", "KnightSunsetShore", "KnightRuinedTemple", "KnightChurch" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_playtest"));
        if (!File.Exists(Path.Combine(dir, "on.txt"))) return;
        Directory.CreateDirectory(dir);
        foreach (var f in Directory.GetFiles(dir, "shot_*.png")) File.Delete(f);
        log = new StreamWriter(Path.Combine(dir, "autotest_log.txt"), false) { AutoFlush = true };
        seen.Clear();
        Application.logMessageReceived += OnLog;
        var go = new GameObject("CoW AutoTest"); DontDestroyOnLoad(go); go.AddComponent<CoWAutoTest>();
    }

    static void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Log) { if (msg.StartsWith("[")) Write("LOG  " + msg); return; }
        string key = type + msg;
        seen.TryGetValue(key, out int n); seen[key] = n + 1;
        if (n == 0) Write((type == LogType.Warning ? "WARN " : "ERR  ") + msg + "\n      " + FirstLines(stack, 3));
    }

    static string FirstLines(string s, int n)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var l = s.Split('\n'); return string.Join(" | ", l, 0, Mathf.Min(n, l.Length)).Trim();
    }

    static void Write(string s) { if (log != null) log.WriteLine("[" + Time.realtimeSinceStartup.ToString("0.0") + "s] " + s); }

    int shot;
    IEnumerator Shot(string label)
    {
        yield return new WaitForEndOfFrame();
        string name = "shot_" + (shot++).ToString("00") + "_" + label + ".png";
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
        Write("SHOT " + name + Status());
    }

    static string Status()
    {
        var kc = FindAnyObjectByType<KnightController>();
        var cam = Camera.main;
        var sun = RenderSettings.sun;
        return "  scene=" + SceneManager.GetActiveScene().name + " fps=" + (1f / Mathf.Max(0.0001f, Time.smoothDeltaTime)).ToString("0") +
               " knight=" + (kc ? kc.transform.position.ToString("F1") + " hp=" + kc.HealthFraction.ToString("0.00") : "none") +
               " cam=" + (cam ? cam.transform.position.ToString("F1") : "none") + " vr=" + CoWVR.Active +
               " menu=" + GameMenu.IsOpen + " sun=" + (sun ? sun.intensity.ToString("0.00") : "none") + " timeScale=" + Time.timeScale;
    }

    IEnumerator Start()
    {
        Write("AUTOTEST start  unity=" + Application.unityVersion + " gpu=" + SystemInfo.graphicsDeviceName);
        if (File.Exists(Path.Combine(dir, "vrflow.txt"))) { yield return VRFlow(); Write("AUTOTEST done"); yield break; }
        for (int s = 0; s < Scenes.Length; s++)
        {
            if (s > 0)
            {
                Write("---- loading " + Scenes[s]);
                SceneManager.LoadScene(Scenes[s]);
                yield return null; yield return null;
            }
            yield return Wait(2.5f);
            yield return Shot(Scenes[s] + "_start");
            // leave the title menu: choose "New Game" the way a player would (Enter)
            if (GameMenu.IsOpen) { GameMenu.TestChoose("New Game"); Write("title -> New Game"); }
            if (GameMenu.IsOpen) { GameMenu.TestChoose("Resume"); }
            KnightInput.Locked = false;
            yield return Wait(4f);
            yield return Shot(Scenes[s] + "_play");

            if (CoWMobile.Active && s == 0) { yield return MobileTest(Scenes[s]); yield return Shot(Scenes[s] + "_touchtest"); }
            // autopilot fight
            KnightInput.BotOn = true;
            float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 8f)
            {
                float k = Time.unscaledTime - t0;
                KnightInput.BotMove = new Vector2(Mathf.Sin(k * 0.7f), 0.8f);
                KnightInput.BotSprint = k > 4f;
                if (Random.value < 0.06f) KnightInput.BotLight = true;
                if (Random.value < 0.02f) KnightInput.BotHeavy = true;
                if (Random.value < 0.01f) KnightInput.BotDodge = true;
                yield return null;
            }
            KnightInput.BotMove = Vector2.zero; KnightInput.BotSprint = false;
            Effects();
            yield return Shot(Scenes[s] + "_fight");
            KnightInput.BotOn = false;

            // VR test mode: third person, then first person
            CoWVR.TestSim(true);
            yield return Wait(2f);
            yield return Shot(Scenes[s] + "_vr3rd");
            CoWVR.TestFirstPerson(true);
            yield return Wait(1.5f);
            CoWVR.TestHandsUp = true; yield return null; yield return null;
            yield return Shot(Scenes[s] + "_vr1st");
            if (s == 3) { CineFx.PlayHeroIntro(); yield return Wait(2.5f); yield return Shot(Scenes[s] + "_vrcutscene"); yield return Wait(2.5f); yield return Shot(Scenes[s] + "_vrcutscene2"); yield return Wait(4f); }
            if (s == 0) { var cf = Object.FindAnyObjectByType<CharacterForm>(); if (cf) { cf.SetSamurai(true); yield return Wait(1.5f); yield return Shot(Scenes[s] + "_vr1st_samurai"); CoWVR.TestFirstPerson(false); yield return Wait(1f); yield return Shot(Scenes[s] + "_vr3rd_samurai"); CoWVR.TestFirstPerson(true); cf.SetSamurai(false); yield return Wait(1f); } }
            CoWVR.TestHandsUp = false;
            CoWVR.TestFirstPerson(false);
            GameMenu.TestPause();
            yield return Wait(1f);
            yield return Shot(Scenes[s] + "_vrmenu");
            GameMenu.TestChoose("Resume");
            CoWVR.TestSim(false);
            yield return Wait(1f);
        }
        Write("---- summary: " + seen.Count + " distinct warnings/errors");
        foreach (var kv in seen) Write("x" + kv.Value + "  " + (kv.Key.Length > 220 ? kv.Key.Substring(0, 220) : kv.Key));
        Write("AUTOTEST done");
        log.Flush();
        UnityEditor.EditorApplication.isPlaying = false;
    }

    // ---------------- phone controls: simulated finger touches on every button ----------------
    static UnityEngine.InputSystem.Touchscreen ts;
    static void Touch(int id, Vector2 p, UnityEngine.InputSystem.TouchPhase ph)
    {
        UnityEngine.InputSystem.InputSystem.QueueStateEvent(ts, new UnityEngine.InputSystem.LowLevel.TouchState { touchId = id, phase = ph, position = p });
    }
    static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
    static int pass, fail;
    static void Check(string what, bool ok) { if (ok) pass++; else fail++; Write((ok ? "PASS " : "FAIL ") + what); }

    IEnumerator Tap(string button, string expectInput, System.Func<bool> reaction, string reactionName, float hold = 0.08f)
    {
        CoWMobile.TestLastPress = ""; KnightInput.TestSeen = "";
        var p = CoWMobile.TestButton(button);
        Touch(7, p, UnityEngine.InputSystem.TouchPhase.Began); yield return Frames(2);
        bool react = false; float t = 0f;
        while (t < hold) { if (reaction != null && reaction()) react = true; t += Time.unscaledDeltaTime; yield return null; }
        Touch(7, p, UnityEngine.InputSystem.TouchPhase.Ended); yield return null;
        for (float w = 0f; w < 0.7f && reaction != null && !react; w += Time.unscaledDeltaTime) { if (reaction()) react = true; yield return null; }
        string pressed = CoWMobile.TestLastPress, seen = KnightInput.TestSeen;
        Check("button " + button + " -> touch registered (" + pressed + ")", pressed == button);
        if (expectInput != null) Check("button " + button + " -> knight got " + expectInput + " (" + seen.TrimEnd(',') + ")", seen.Contains(expectInput));
        if (reaction != null) Check("button " + button + " -> " + reactionName, react);
        yield return Wait(0.6f);
    }

    IEnumerator MobileTest(string scene)
    {
        if (ts == null) ts = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Touchscreen>();
        ts.MakeCurrent(); pass = fail = 0;
        Write("---- phone controls test (" + scene + ")");
        var kc = Object.FindAnyObjectByType<KnightController>(); var tpc = Object.FindAnyObjectByType<ThirdPersonCamera>();
        if (!kc) { Write("FAIL no knight"); yield break; }
        KnightInput.Locked = false; yield return Wait(0.5f);

        // joystick: drag right/up -> knight walks
        Vector3 p0 = kc.transform.position; Vector2 c = CoWMobile.TestStick; float R = CoWMobile.TestStickR;
        KnightInput.TestSeen = "";
        Touch(3, c, UnityEngine.InputSystem.TouchPhase.Began); yield return Frames(2);
        for (int i = 1; i <= 10; i++) { Touch(3, c + new Vector2(R * 0.08f * i, R * 0.06f * i), UnityEngine.InputSystem.TouchPhase.Moved); yield return null; }
        var ki = kc.GetComponent<KnightInput>(); bool moving = ki && ki.Move.sqrMagnitude > 0.2f;
        yield return Wait(1.2f);
        Check("joystick -> knight input Move (" + (ki ? ki.Move.ToString("0.00") : "-") + ")", moving);
        Check("joystick -> knight walked " + Vector3.Distance(p0, kc.transform.position).ToString("0.0") + " m", Vector3.Distance(p0, kc.transform.position) > 0.5f);
        // push to the edge -> sprint
        Touch(3, c + new Vector2(R * 1.5f, 0f), UnityEngine.InputSystem.TouchPhase.Moved); yield return Frames(3);
        Check("joystick to edge -> sprint", ki && ki.Sprint);
        Touch(3, c + new Vector2(R * 1.5f, 0f), UnityEngine.InputSystem.TouchPhase.Ended); yield return Frames(3);
        Check("joystick released -> knight stops", ki && ki.Move.sqrMagnitude < 0.01f);
        // sprint lock: slide up past the top, let go -> keeps running
        Touch(4, c, UnityEngine.InputSystem.TouchPhase.Began); yield return Frames(2);
        for (int i = 1; i <= 8; i++) { Touch(4, c + new Vector2(0f, R * 0.3f * i), UnityEngine.InputSystem.TouchPhase.Moved); yield return null; }
        Touch(4, c + new Vector2(0f, R * 2.4f), UnityEngine.InputSystem.TouchPhase.Ended); yield return Frames(3);
        Vector3 p1 = kc.transform.position; yield return Wait(1f);
        Check("sprint lock -> keeps running with no finger (" + Vector3.Distance(p1, kc.transform.position).ToString("0.0") + " m)", CoWMobile.TestSprintLock && ki.Sprint && Vector3.Distance(p1, kc.transform.position) > 1f);
        Touch(5, c, UnityEngine.InputSystem.TouchPhase.Began); yield return Frames(2); Touch(5, c, UnityEngine.InputSystem.TouchPhase.Ended); yield return Frames(3);
        Check("tap left side -> sprint lock off", !CoWMobile.TestSprintLock);
        // camera: drag on the empty right side
        var cam = Camera.main; float y0 = cam ? cam.transform.eulerAngles.y : 0f; Vector2 r0 = new Vector2(Screen.width * 0.6f, Screen.height * 0.55f);
        Touch(6, r0, UnityEngine.InputSystem.TouchPhase.Began); yield return Frames(2);
        float lookSum = 0f; for (int i = 1; i <= 12; i++) { Touch(6, r0 + new Vector2(Screen.width * 0.02f * i, 0f), UnityEngine.InputSystem.TouchPhase.Moved); yield return null; lookSum += ki ? Mathf.Abs(ki.Look.x) : 0f; }
        Write("     look total during drag = " + lookSum.ToString("0.0") + " mobileLook=" + CoWMobile.Look);
        Touch(6, r0 + new Vector2(Screen.width * 0.24f, 0f), UnityEngine.InputSystem.TouchPhase.Ended); yield return Wait(0.4f);
        float dy = cam ? Mathf.Abs(Mathf.DeltaAngle(y0, cam.transform.eulerAngles.y)) : 0f;
        Write("     cam=" + (cam ? cam.name : "-") + " tpc=" + (tpc ? tpc.enabled.ToString() : "-") + " lock=" + (tpc && tpc.LockTarget ? tpc.LockTarget.name : "none") + " look=" + (ki ? ki.Look.ToString("0.00") : "-") + " cine=" + KnightInput.Locked);
        Check("camera drag -> camera turned " + dy.ToString("0") + " deg", dy > 10f);

        // buttons
        yield return Tap("Attack", "Light", () => kc.Attacking, "knight attacks");
        yield return Wait(0.6f);
        yield return Tap("AttackL", "Light", () => kc.Attacking, "knight attacks");
        yield return Wait(0.6f);
        yield return Tap("Heavy", "Heavy", () => kc.Attacking, "knight heavy-attacks");
        yield return Wait(0.8f);
        Vector3 pd = kc.transform.position;
        yield return Tap("Dodge", "Dodge", () => Vector3.Distance(pd, kc.transform.position) > 0.4f, "knight dodges");
        yield return Wait(1.5f);
        yield return Tap("Block", "Block", () => kc.IsBlocking, "knight blocks (hold)", 1.0f);
        yield return Tap("Kick", "Kick", () => kc.Attacking, "knight kicks");
        yield return Wait(0.6f);
        yield return Tap("Spin", "Spin", () => kc.Attacking || kc.SpinAmount > 0.1f, "knight spins");
        yield return Wait(1f);
        yield return Wait(2f); float hy = kc.transform.position.y;
        yield return Tap("Slam", "JumpSlam", () => kc.Attacking || kc.transform.position.y > hy + 0.3f, "knight jump-slams");
        yield return Wait(1.2f);
        yield return Tap("Lock", "LockOn", () => tpc && tpc.LockTarget, "camera locks on the boss");
        if (tpc && tpc.LockTarget) yield return Tap("Lock", "LockOn", null, null);   // unlock again
        int w0 = kc.CurrentWeapon;
        yield return Tap("Weapon", "Weapon", () => kc.CurrentWeapon != w0, "weapon changed");
        yield return Tap("Mount", "Mount", null, null);
        // mini-map
        var mp = CoWMobile.TestMap;
        Touch(8, mp, UnityEngine.InputSystem.TouchPhase.Began); yield return Frames(2); Touch(8, mp, UnityEngine.InputSystem.TouchPhase.Ended); yield return Frames(3);
        Check("tap mini-map -> big map opens", CoWMobile.TestBigMap);
        yield return Shot(scene + "_bigmap");
        Touch(8, mp, UnityEngine.InputSystem.TouchPhase.Began); yield return Frames(2); Touch(8, mp, UnityEngine.InputSystem.TouchPhase.Ended); yield return Frames(3);
        Check("tap again -> big map closes", !CoWMobile.TestBigMap);
        // pause button, then tap RESUME in the menu
        yield return Tap("Pause", null, () => GameMenu.IsOpen, "pause menu opens");
        yield return Wait(1f);
        var rr = GameMenu.TestItemRect(0); var rp = new Vector2(rr.center.x, Screen.height - rr.center.y);
        Touch(9, rp, UnityEngine.InputSystem.TouchPhase.Began); yield return Frames(2); Touch(9, rp, UnityEngine.InputSystem.TouchPhase.Ended); yield return Frames(4);
        Check("tap RESUME in the pause menu -> game resumes", !GameMenu.IsOpen);
        Write("---- phone controls: " + pass + " passed, " + fail + " failed");
    }

    // lists the see-through effects near the camera (to find effects drawn as solid squares)
    static readonly HashSet<string> seenFx = new HashSet<string>();
    static void Effects()
    {
        var cam = Camera.main; if (!cam) return;
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.isVisible || r is SkinnedMeshRenderer) continue;
            if (Vector3.Distance(r.bounds.center, cam.transform.position) > 12f) continue;
            var m = r.sharedMaterial; if (!m) { Write("FX   " + r.name + " NO MATERIAL"); continue; }
            bool ps = r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer;
            var mf = r.GetComponent<MeshFilter>(); string mesh = mf && mf.sharedMesh ? mf.sharedMesh.name : "";
            if (!ps && m.renderQueue < 2900 && mesh != "Quad" && mesh != "Plane") continue;
            if (!seenFx.Add(r.name + m.name + SceneManager.GetActiveScene().name)) continue;
            Write("FXM  mesh=" + mesh + " mat=" + m.name);
            Texture t = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.mainTexture : null;
            string bl = m.HasProperty("_SrcBlend") ? m.GetFloat("_SrcBlend") + "/" + m.GetFloat("_DstBlend") : "-";
            Write("FX   " + r.GetType().Name + " '" + r.name + "' (" + (r.transform.parent ? r.transform.parent.name : "") + ") shader=" + m.shader.name + " tex=" + (t ? t.name + (t is Texture2D t2 && t2.isReadable ? "(a00=" + t2.GetPixel(0, 0).a.ToString("0.00") + " fmt=" + t2.format + ")" : "(nr)") : "NONE") + " q=" + m.renderQueue + " blend=" + bl + " surf=" + (m.HasProperty("_Surface") ? m.GetFloat("_Surface") : -1));
        }
    }


    // VR story-flow test: the Pond Glade rip cutscene and the Sunset Shore transformation + horse duel, in VR first person
    IEnumerator VRFlow()
    {
        Write("VRFLOW start");
        yield return Wait(2.5f);
        if (GameMenu.IsOpen) GameMenu.TestChoose("New Game"); if (GameMenu.IsOpen) GameMenu.TestChoose("Resume");
        KnightInput.Locked = false; yield return Wait(3f);
        CoWVR.TestSim(true); yield return Wait(1.5f); CoWVR.TestFirstPerson(true); yield return Wait(1.5f);
        yield return Shot("flow_pond_vr1st");
        var boss = FindAnyObjectByType<DarkKnightAI>();
        if (boss) { boss.SetHealth(boss.maxHealth * 0.08f); Write("boss health -> 8% (rip cutscene)"); }
        for (int i = 0; i < 8; i++) { yield return Wait(1.5f); yield return Shot("flow_rip_" + i); Write("state cine=" + CoWVR.InCutscene + " locked=" + KnightInput.Locked); }
        Write("---- loading KnightSunsetShore (flow, through the rip)"); TransformationArrival.Pending = true;
        SceneManager.LoadScene("KnightSunsetShore"); yield return null; yield return null;
        yield return Wait(1f); CoWVR.TestSim(true); yield return Wait(1f); CoWVR.TestFirstPerson(true);
        bool sawMount = false;
        for (int i = 0; i < 22; i++)
        {
            yield return Wait(5f);
            if (MountedCombat.Active) sawMount = true;
            if (MountedCombat.Active && !MountedCombat.Finished && i % 2 == 0) KnightInput.BotOn = false;
            yield return Shot("flow_shore_" + i.ToString("00"));
            Write("state samurai=" + CharacterForm.IsSamurai + " mounted=" + MountedCombat.Active + " finished=" + MountedCombat.Finished + " cine=" + CoWVR.InCutscene + " locked=" + KnightInput.Locked + " transf=" + TransformationArrival.Playing);
            if (sawMount && MountedCombat.Finished && i > 4) break;
        }
        Write("VRFLOW end mounted_seen=" + sawMount);
    }

    static IEnumerator Wait(float s) { float t = Time.unscaledTime; while (Time.unscaledTime - t < s) yield return null; }

    void OnApplicationQuit() { if (log != null) { log.Flush(); log.Close(); log = null; } Application.logMessageReceived -= OnLog; }
}
#endif
