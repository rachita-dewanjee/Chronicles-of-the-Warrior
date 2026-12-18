using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Church finale: the Dread Knight falls -> music swells, a shaft of holy light marks the high altar,
// the knight walks up the nave -> cinematic, fade to white, epilogue cards, THE END, back to the title menu.
public class ChurchEnding : MonoBehaviour
{
    public static bool Playing, Fading;
    bool started; float bars, objA, white, black; string[] card; float cardA; bool cardTitle; Font serif, sans; Texture2D px;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { Playing = Fading = false; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "KnightChurch" && !FindAnyObjectByType<ChurchEnding>()) new GameObject("Church Ending").AddComponent<ChurchEnding>();
    }

    void Start()
    {
        Playing = Fading = false;
        serif = CoWFonts.OS(new[] { "Georgia", "Times New Roman" }, 64); sans = CoWFonts.OS(new[] { "Segoe UI Light", "Segoe UI", "Arial" }, 32);
        px = new Texture2D(1, 1); px.SetPixel(0, 0, Color.white); px.Apply();
    }

    void Update()
    {
        if (started) return; var boss = FindAnyObjectByType<DarkKnightAI>();
        if (boss && boss.IsDead && (ChurchWrath.Done || !TimeSkip.Continuing)) { started = true; StartCoroutine(Run()); }
    }

    static Light MakeLight(string n, LightType t, float range, Color c)
    {
        var l = new GameObject(n).AddComponent<Light>(); l.type = t; l.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
        l.lightUnit = UnityEngine.Rendering.LightUnit.Lumen; l.range = range; l.color = c; l.intensity = 0f; return l;
    }

    IEnumerator Run()
    {
        var kc = FindAnyObjectByType<KnightController>(); if (!kc) yield break; var k = kc.transform;
        for (float t = 0; t < 4f; t += Time.unscaledDeltaTime) yield return null;   // let him fall

        // objective: climb the altar steps, then press Pray (Share / Q) wherever the player chooses
        float wait = 0f;
        while (true)
        {   wait += Time.unscaledDeltaTime; objA = Mathf.Clamp01(wait - 1f) * (GameMenu.IsOpen ? 0f : 1f);
            var kb = Keyboard.current; var gp = Gamepad.current;
            if (wait > 1.5f && !GameMenu.IsOpen && ((kb != null && kb.qKey.wasPressedThisFrame) || (gp != null && gp.selectButton.wasPressedThisFrame) || CoWVR.Pray || CoWMobile.Light)) break;
            yield return null; }
        KnightInput.Locked = true; KnightInput.ScriptedDir = Vector3.zero;
        Vector3 dir = k.forward; dir.y = 0f; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.forward;
        var altar = k.position + dir * 0.6f;
        var shaft = MakeLight("Holy Devotion Shaft", LightType.Spot, 30f, new Color(1f, 0.92f, 0.75f)); shaft.spotAngle = 24f;
        shaft.transform.position = k.position + Vector3.up * 14f; shaft.transform.rotation = Quaternion.LookRotation(Vector3.down);
        var glow = MakeLight("Holy Devotion Glow", LightType.Point, 10f, new Color(1f, 0.85f, 0.55f)); glow.transform.position = k.position + Vector3.up * 1.6f;
        // cinematic
        Playing = true; objA = 0f; KnightInput.Locked = true; var cam = Camera.main; var tpc = cam ? cam.GetComponent<ThirdPersonCamera>() : null; if (tpc) tpc.enabled = false;
        Haptics.Pulse(0.5f, 0.3f, 0.8f); float fov0 = cam.fieldOfView;
        for (float t = 0; t < 12f; t += Time.unscaledDeltaTime)
        {   bars = Mathf.MoveTowards(bars, 1f, Time.unscaledDeltaTime * 1.5f);
            var to = dir; KnightInput.ScriptedDir = Vector3.zero; glow.intensity = Mathf.Min(1f, t / 3f) * 150000f;
            var f = to.sqrMagnitude > 0.01f ? to.normalized : dir; var side = Vector3.Cross(Vector3.up, f);
            if (t < 5f) { float u = t / 5f; cam.transform.position = k.position - f * Mathf.Lerp(6f, 3.5f, u) + side * 1.2f + Vector3.up * Mathf.Lerp(0.6f, 1.4f, u); cam.transform.LookAt(altar + Vector3.up * Mathf.Lerp(3f, 1.8f, u)); cam.fieldOfView = 42f; }   // low behind him: the light ahead
            else { float u = (t - 5f) / 7f, a = Mathf.Lerp(-50f, 40f, u * u * (3f - 2f * u)); cam.transform.position = k.position + Quaternion.Euler(0, a, 0) * f * 3.2f + Vector3.up * Mathf.Lerp(1.2f, 2.6f, u); cam.transform.LookAt(k.position + Vector3.up * Mathf.Lerp(1.6f, 3.5f, u)); cam.fieldOfView = Mathf.Lerp(38f, 30f, u); }   // slow orbit, tilting up into the light
            shaft.intensity = Mathf.Lerp(0f, 2500000f, Mathf.Min(1f, t / 6f));
            if (t > 9f) { Fading = true; white = Mathf.Clamp01((t - 9f) / 3f); }
            yield return null; }
        KnightInput.ScriptedDir = Vector3.zero; cam.fieldOfView = fov0;
        for (float t = 0; t < 1.5f; t += Time.unscaledDeltaTime) { black = Mathf.Clamp01(t / 1.5f); yield return null; }
        white = 0f;

        // epilogue
        yield return Card(4f, false, "The Dread Knight has fallen.");
        yield return Card(5f, false, "Before the altar, the warrior laid down his blade", "and returned his devotion to the Lord.");
        yield return Card(5.5f, false, "Across shattered time, knight and samurai fought as one —", "two faces of a single, unbroken warrior.");
        yield return Card(5f, false, "In the Sanctum of Light, his long war finds its rest.", "For now.");
        yield return Card(6f, true, "CHRONICLES OF THE WARRIOR", "THE END");
        yield return Card(5.5f, false, "Thank you for playing.", "Made with 0 budget and 100% pure passion.");
        card = new[] { "", "Press any button to return to the main menu" }; cardTitle = false;
        for (float t = 0; t < 30f; t += Time.unscaledDeltaTime)
        {   cardA = Mathf.Clamp01(t); var kb = Keyboard.current; var gp = Gamepad.current;
            if (t > 1f && ((kb != null && kb.anyKey.wasPressedThisFrame) || (gp != null && (gp.buttonSouth.wasPressedThisFrame || gp.startButton.wasPressedThisFrame)))) break;
            yield return null; }
        Playing = Fading = false; KnightInput.Locked = false; GameMenu.ReturnToTitle();
    }

    IEnumerator Card(float hold, bool title, params string[] lines)
    {
        card = lines; cardTitle = title;
        for (float t = 0; t < hold; t += Time.unscaledDeltaTime) { cardA = Mathf.Clamp01(t / 1.2f) * Mathf.Clamp01((hold - t) / 1.2f); yield return null; }
        cardA = 0f;
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    void OnGUI()
    {
#if UNITY_EDITOR
        { float ppp = UnityEditor.EditorGUIUtility.pixelsPerPoint; if (ppp > 0f && Mathf.Abs(ppp - 1f) > 0.01f) GUI.matrix = Matrix4x4.Scale(new Vector3(1f / ppp, 1f / ppp, 1f)); }   /* HiDPI editor: lay out in pixels */
#endif
        if (!started) return; GUI.depth = -50; float W = Screen.width, H = Screen.height;
        if (objA > 0f)
        {   Txt(W * 0.5f, H * 0.12f, "OBJECTIVE", sans, H * 0.018f, new Color(0.93f, 0.8f, 0.55f, objA * 0.9f));
            Txt(W * 0.5f, H * 0.145f, "Ascend the altar steps  ·  " + InputHints.Prompt(InputHints.Act.Pray, "Pray"), serif, H * 0.032f, new Color(1f, 1f, 1f, objA)); }
        float b = H * 0.11f * bars; Fill(0, 0, W, b, Color.black); Fill(0, H - b, W, b, Color.black);
        if (white > 0f) Fill(0, 0, W, H, new Color(1f, 0.97f, 0.9f, white));
        if (black > 0f) Fill(0, 0, W, H, new Color(0, 0, 0, black));
        if (card != null && cardA > 0f)
        {   var gold = new Color(0.93f, 0.8f, 0.55f, cardA);
            if (cardTitle) { Txt(W * 0.5f, H * 0.42f, card[0], serif, H * 0.07f, gold); Fill(W * 0.5f - W * 0.12f * cardA, H * 0.53f, W * 0.24f * cardA, Mathf.Max(1f, H * 0.002f), gold); Txt(W * 0.5f, H * 0.56f, card[1], sans, H * 0.035f, new Color(1f, 1f, 1f, cardA)); }
            else for (int i = 0; i < card.Length; i++) Txt(W * 0.5f, H * (0.46f + i * 0.06f), card[i], i == 0 ? serif : sans, H * (i == 0 ? 0.04f : 0.03f), i == 0 ? new Color(0.95f, 0.95f, 0.97f, cardA) : new Color(0.8f, 0.8f, 0.85f, cardA * 0.9f)); }
    }
    void Fill(float x, float y, float w, float h, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), px); GUI.color = o; }
    void Txt(float cx, float y, string s, Font f, float size, Color c)
    {
        var st = new GUIStyle(GUI.skin.label) { font = f, fontSize = Mathf.RoundToInt(size), alignment = TextAnchor.UpperCenter, wordWrap = false, clipping = TextClipping.Overflow };
        st.normal.textColor = new Color(0, 0, 0, c.a * 0.6f); GUI.Label(new Rect(size * 0.05f, y + size * 0.05f, Screen.width, size * 1.6f), s, st);
        st.normal.textColor = c; GUI.Label(new Rect(0, y, Screen.width, size * 1.6f), s, st);
    }
}
