using System.Reflection;
using UnityEngine;

// VR: the story title cards, subtitles and on-screen prompts are drawn with OnGUI, which only reaches the PC
// window, never the headset. This reads the same text from the scripts that draw it (by field name) and shows it
// in the world in front of you: big title cards centre stage, subtitles and prompts lower down. Same flow as PC.
public class CoWVRCaptions : MonoBehaviour
{
    // type, title field, subtitle field, alpha field ("" = always on while the text is set)
    // type, title field, subtitle field ("@..." = fixed text), alpha field ("" = on while set), kind (card / prompt)
    static readonly string[][] Specs =
    {
        new[] { "CineFx", "title", "sub", "cardA", "card" },
        new[] { "TimeSkip", "title", "sub", "cardA", "card" },
        new[] { "TransformationArrival", "", "subtitle", "subtitleAlpha", "card" },
        new[] { "ChurchEnding", "card", "", "cardA", "card" },
        new[] { "MountedCombat", "jp", "en", "subA", "card" },
        new[] { "MountedCombat", "", "prompt", "", "prompt" },
        new[] { "WeepingPortal", "", "hint", "hintA", "prompt" },
        new[] { "ChurchEnding", "", "@OBJECTIVE:  Ascend the altar steps  \u00b7  [Y]  Pray", "objA", "prompt" },
    };
    class Src { public Component c; public FieldInfo t, s, a; public string lit; public bool prompt; }
    Src[] srcs = new Src[0]; float rescan;
    Transform root; TextMesh title, sub, line; Material fontMat; Font font; Vector3 fwd = Vector3.forward;

    void Start()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        fontMat = new Material(font.material) { shader = Shader.Find("GUI/Text Shader"), renderQueue = 4012 };
        root = new GameObject("VR Captions").transform; root.SetParent(transform, false); root.gameObject.layer = 30;
        title = T("Title", new Vector3(0f, -0.42f, 0f), 0.09f, new Color(0.96f, 0.9f, 0.75f), FontStyle.Bold);
        sub = T("Sub", new Vector3(0f, -0.54f, 0f), 0.045f, new Color(0.93f, 0.78f, 0.45f), FontStyle.Italic);
        line = T("Prompt", new Vector3(0f, -0.66f, 0f), 0.042f, Color.white, FontStyle.Bold);
    }

    TextMesh T(string n, Vector3 p, float size, Color c, FontStyle st)
    {
        var g = new GameObject(n); g.layer = 30; g.transform.SetParent(root, false); g.transform.localPosition = p;
        var t = g.AddComponent<TextMesh>(); t.font = font; t.fontSize = 64; t.characterSize = size / 10f;
        t.anchor = TextAnchor.MiddleCenter; t.alignment = TextAlignment.Center; t.color = c; t.fontStyle = st;
        g.GetComponent<MeshRenderer>().sharedMaterial = fontMat; return t;
    }

    static string Str(object o) => o is string s ? s : o is string[] a ? string.Join("\n", a) : null;

    void Rescan()
    {
        var list = new System.Collections.Generic.List<Src>();
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var sp in Specs)
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (!mb || mb.GetType().Name != sp[0]) continue;
                var ty = mb.GetType();
                list.Add(new Src { c = mb, t = sp[1] != "" ? ty.GetField(sp[1], F) : null, s = sp[2] != "" && !sp[2].StartsWith("@") ? ty.GetField(sp[2], F) : null, lit = sp[2].StartsWith("@") ? sp[2].Substring(1) : null, a = sp[3] != "" ? ty.GetField(sp[3], F) : null, prompt = sp[4] == "prompt" });
            }
        srcs = list.ToArray();
    }

    void LateUpdate()
    {
        var cam = CoWVR.Cam;
        bool on = CoWVR.Active && cam && !GameMenu.IsOpen;
        root.gameObject.SetActive(on);
        if (!on) return;
        if ((rescan -= Time.unscaledDeltaTime) <= 0f) { rescan = 1f; Rescan(); }
        string tt = null, ss = null, pl = null; float ta = 0f, pa = 1f;
        foreach (var sr in srcs)
        {
            if (!sr.c || !((Behaviour)sr.c).isActiveAndEnabled) continue;
            float a = 1f; if (sr.a != null) { var av = sr.a.GetValue(sr.a.IsStatic ? null : sr.c); a = av is float fv ? fv : 1f; }
            if (a < 0.03f) continue;
            string tx = sr.t != null ? Str(sr.t.GetValue(sr.t.IsStatic ? null : sr.c)) : null, u = sr.lit ?? (sr.s != null ? Str(sr.s.GetValue(sr.s.IsStatic ? null : sr.c)) : null);
            if (sr.prompt) { if (!string.IsNullOrEmpty(u)) { pl = u; pa = Mathf.Clamp01(a); } continue; }   // a prompt / objective line
            if (!string.IsNullOrEmpty(tx) || !string.IsNullOrEmpty(u)) { tt = tx; ss = u; ta = Mathf.Clamp01(a); }
        }
        Set(title, tt, ta); Set(sub, ss, ta); Set(line, pl, pa);
        // lazily follows where you look, at a comfortable 2.2 m
        var head = cam.transform; var f = head.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = Vector3.forward; f.Normalize();
        fwd = Vector3.Slerp(fwd, f, 1f - Mathf.Exp(-2f * Time.unscaledDeltaTime)).normalized;
        root.position = head.position + fwd * 2.2f + Vector3.up * 0.05f;
        root.rotation = Quaternion.LookRotation(fwd, Vector3.up);
    }

    static void Set(TextMesh m, string s, float a)
    {
        bool show = !string.IsNullOrEmpty(s) && a > 0.03f;
        m.gameObject.SetActive(show); if (!show) return;
        m.text = s; var c = m.color; c.a = a; m.color = c;
    }
}
