// Everything you read in VR, drawn as 3D panels in the world (a headset cannot see the PC-screen HUD and menus):
//  - HEALTH: your health bar and the boss bar float low in your view and gently follow where you look.
//  - MENUS : title / pause / controls appear on a screen in front of you, mirroring GameMenu (which still
//            handles the choices: stick up/down to move, A to confirm, B to go back).
using UnityEngine;

public class CoWVRHud : MonoBehaviour
{
    Transform head;                    // the VR camera
    Transform hud, menu;               // follow-panels
    Transform pFill, pGhost, bFill, bGhost, bRoot, pRoot;
    TextMesh pName, bName, menuTitle, menuHint, ctlText, ctlKeys;
    TextMesh[] items = new TextMesh[6];
    Transform selBar;
    float pShown = 1f, bShown = 1f;
    Font font; Material fontMat;
    static readonly Color Gold = new Color(0.93f, 0.78f, 0.45f), Crimson = new Color(0.72f, 0.08f, 0.08f), Violet = new Color(0.5f, 0.3f, 0.85f);

    public static CoWVRHud Make(Transform head)
    {
        var h = new GameObject("VR HUD").AddComponent<CoWVRHud>();
        h.head = head;
        h.Build();
        return h;
    }

    // ------------------------------------------------------------------ building blocks

    Material Flat(Color c)
    {
        var m = new Material(Shader.Find("Hidden/Internal-Colored"));
        m.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
        m.SetInt("_ZWrite", 0); m.SetInt("_Cull", 0);
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.color = c; m.renderQueue = 4000;
        return m;
    }

    Transform Rect(Transform parent, string n, Vector3 pos, Vector2 size, Color c, int order)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(q.GetComponent<Collider>());
        q.name = n; q.transform.SetParent(parent, false);
        q.transform.localPosition = pos; q.transform.localScale = new Vector3(size.x, size.y, 1f);
        var r = q.GetComponent<MeshRenderer>(); var m = Flat(c); m.renderQueue = 4000 + order; r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return q.transform;
    }

    // a bar whose fill grows from the left edge
    Transform Fill(Transform parent, string n, Vector3 leftCentre, Vector2 size, Color c, int order)
    {
        var pivot = new GameObject(n).transform; pivot.SetParent(parent, false); pivot.localPosition = leftCentre;
        Rect(pivot, n + " quad", new Vector3(size.x * 0.5f, 0f, 0f), size, c, order);
        return pivot;
    }

    TextMesh Text(Transform parent, string n, string s, Vector3 pos, float size, Color c, TextAnchor a, FontStyle st = FontStyle.Normal)
    {
        var g = new GameObject(n); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
        var t = g.AddComponent<TextMesh>();
        t.font = font; t.text = s; t.fontSize = 64; t.characterSize = size / 10f; t.anchor = a; t.alignment = a == TextAnchor.MiddleLeft || a == TextAnchor.UpperLeft ? TextAlignment.Left : TextAlignment.Center;
        t.color = c; t.fontStyle = st;
        var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = fontMat;
        return t;
    }

    void Build()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        fontMat = new Material(font.material);
        fontMat.shader = Shader.Find("GUI/Text Shader");
        fontMat.renderQueue = 4010;

        // ---- health HUD (1.4 m ahead, a little below eye level)
        hud = new GameObject("HUD").transform; hud.SetParent(transform, false);
        pRoot = new GameObject("Player").transform; pRoot.SetParent(hud, false); pRoot.localPosition = new Vector3(-0.34f, -0.30f, 0f);   // on the left wrist when hands are tracked
        Rect(pRoot, "Player Back", Vector3.zero, new Vector2(0.46f, 0.075f), new Color(0f, 0f, 0f, 0.55f), 0);
        pName = Text(pRoot, "Player Name", "SIR KNIGHT", new Vector3(-0.22f, 0.025f, 0f), 0.022f, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
        Rect(pRoot, "Player Track", new Vector3(0f, -0.015f, 0f), new Vector2(0.42f, 0.018f), new Color(0.15f, 0.04f, 0.04f, 0.9f), 1);
        pGhost = Fill(pRoot, "Player Ghost", new Vector3(-0.21f, -0.015f, 0f), new Vector2(0.42f, 0.018f), new Color(1f, 0.85f, 0.6f, 0.8f), 2);
        pFill = Fill(pRoot, "Player Fill", new Vector3(-0.21f, -0.015f, 0f), new Vector2(0.42f, 0.018f), Crimson, 3);

        bRoot = new GameObject("Boss").transform; bRoot.SetParent(hud, false);
        Rect(bRoot, "Boss Back", new Vector3(0f, 0.34f, 0f), new Vector2(0.7f, 0.08f), new Color(0f, 0f, 0f, 0.55f), 0);
        bName = Text(bRoot, "Boss Name", "THE DREAD KNIGHT", new Vector3(0f, 0.365f, 0f), 0.024f, new Color(0.9f, 0.88f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
        Rect(bRoot, "Boss Track", new Vector3(0f, 0.325f, 0f), new Vector2(0.64f, 0.016f), new Color(0.08f, 0.05f, 0.12f, 0.9f), 1);
        bGhost = Fill(bRoot, "Boss Ghost", new Vector3(-0.32f, 0.325f, 0f), new Vector2(0.64f, 0.016f), new Color(1f, 0.95f, 0.8f, 0.8f), 2);
        bFill = Fill(bRoot, "Boss Fill", new Vector3(-0.32f, 0.325f, 0f), new Vector2(0.64f, 0.016f), Violet, 3);

        // ---- menu screen (1.6 m ahead)
        menu = new GameObject("Menu").transform; menu.SetParent(transform, false);
        Rect(menu, "Menu Back", Vector3.zero, new Vector2(1.5f, 1.0f), new Color(0.02f, 0.02f, 0.03f, 0.86f), 0);
        Rect(menu, "Menu Line", new Vector3(0f, 0.27f, 0f), new Vector2(0.4f, 0.004f), Gold, 1);
        menuTitle = Text(menu, "Menu Title", "CHRONICLES OF THE WARRIOR", new Vector3(0f, 0.36f, 0f), 0.06f, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
        selBar = Rect(menu, "Selection", Vector3.zero, new Vector2(0.62f, 0.085f), new Color(0.93f, 0.78f, 0.45f, 0.18f), 1);
        for (int i = 0; i < items.Length; i++)
            items[i] = Text(menu, "Item " + i, "", new Vector3(0f, 0.16f - i * 0.1f, 0f), 0.04f, Color.white, TextAnchor.MiddleCenter);
        ctlText = Text(menu, "Controls", "", new Vector3(-0.62f, 0.2f, 0f), 0.026f, Color.white, TextAnchor.UpperLeft);
        ctlKeys = Text(menu, "Control Keys", "", new Vector3(0.05f, 0.2f, 0f), 0.026f, Gold, TextAnchor.UpperLeft);
        menuHint = Text(menu, "Hint", "Stick up / down  -  A  confirm  -  B  back", new Vector3(0f, -0.43f, 0f), 0.024f, new Color(0.8f, 0.8f, 0.85f), TextAnchor.MiddleCenter);
    }

    // ------------------------------------------------------------------ every frame

    Vector3 hudFwd = Vector3.forward, menuFwd = Vector3.forward; bool menuWasOpen;

    void LateUpdate()
    {
        if (!head) { Destroy(gameObject); return; }
        float dt = Time.unscaledDeltaTime;
        Vector3 f = head.forward; f.y = 0f; if (f.sqrMagnitude < 0.01f) f = hudFwd; f.Normalize();

        // HUD lazily follows the way you look, so it stays readable without being glued to your face
        hudFwd = Vector3.Slerp(hudFwd, f, 1f - Mathf.Exp(-2.5f * dt)).normalized;
        hud.position = head.position + hudFwd * 1.4f;
        hud.rotation = Quaternion.LookRotation(hudFwd, Vector3.up);

        // graveyard-style: your health sits on your left wrist (look at your wrist to read it); boss bar stays up in view
        var lh = CoWVR.LeftHand;
        if (lh && lh.gameObject.activeInHierarchy)
        {
            if (pRoot.parent != transform) pRoot.SetParent(transform, false);
            // a small level bar floating just above your left fist, always turned to face you (never an edge-on "red stick")
            Vector3 toEye = (head.position - lh.position).normalized;
            Vector3 at = lh.position + toEye * 0.05f + Vector3.up * 0.1f;
            pRoot.SetPositionAndRotation(at, Quaternion.LookRotation(at - head.position, Vector3.up));
            pRoot.localScale = Vector3.one * 0.38f;
        }
        else if (pRoot.parent != hud) { pRoot.SetParent(hud, false); pRoot.localPosition = new Vector3(-0.34f, -0.30f, 0f); pRoot.localRotation = Quaternion.identity; pRoot.localScale = Vector3.one; }

        bool open = GameMenu.IsOpen;
        // menu: straight ahead at YOUR eye height, and it keeps following your head (never stuck down at the floor)
        if (open && !menuWasOpen) menuFwd = f;
        if (open)
        {
            menuFwd = Vector3.Slerp(menuFwd, f, 1f - Mathf.Exp(-3f * dt)).normalized;
            Vector3 want = head.position + menuFwd * 1.6f;
            menu.position = menuWasOpen ? Vector3.Lerp(menu.position, want, 1f - Mathf.Exp(-6f * dt)) : want;
            menu.rotation = Quaternion.LookRotation(menu.position - head.position, Vector3.up);
        }
        menuWasOpen = open;
        menu.gameObject.SetActive(open);
        hud.gameObject.SetActive(!open && !KnightInput.Locked); pRoot.gameObject.SetActive(!open && !KnightInput.Locked);

        if (open) DrawMenu(); else DrawHud(dt);
    }

    KnightController kc; DarkKnightAI boss;

    void DrawHud(float dt)
    {
        if (!kc) kc = FindAnyObjectByType<KnightController>();
        if (!boss) boss = FindAnyObjectByType<DarkKnightAI>();
        float hp = kc ? kc.HealthFraction : 1f;
        pShown = hp;
        pFill.localScale = new Vector3(Mathf.Clamp01(hp), 1f, 1f);
        float g = Mathf.MoveTowards(pGhost.localScale.x, hp, dt * 0.35f); if (g < hp) g = hp;
        pGhost.localScale = new Vector3(g, 1f, 1f);
        pName.text = CharacterForm.IsSamurai ? "THE SAMURAI" : "THE HOLY KNIGHT";

        bool bossOn = boss && boss.isActiveAndEnabled && !boss.IsDead;
        bRoot.gameObject.SetActive(bossOn);
        if (bossOn)
        {
            float bh = Mathf.Clamp01(boss.Health / Mathf.Max(1f, boss.maxHealth));
            bFill.localScale = new Vector3(bh, 1f, 1f);
            float bg = Mathf.MoveTowards(bGhost.localScale.x, bh, dt * 0.35f); if (bg < bh) bg = bh;
            bGhost.localScale = new Vector3(bg, 1f, 1f);
            bName.text = boss.displayName;
        }
    }

    void DrawMenu()
    {
        bool ctl = GameMenu.ShowingControls;
        selBar.gameObject.SetActive(!ctl);
        ctlText.gameObject.SetActive(ctl); ctlKeys.gameObject.SetActive(ctl);
        if (ctl)
        {
            menuTitle.text = "CONTROLS";
            var b = GameMenu.VRBinds; var sa = new System.Text.StringBuilder(); var sk = new System.Text.StringBuilder();
            for (int i = 0; i < b.GetLength(0); i++) { sa.Append(b[i, 0]).Append('\n'); sk.Append(b[i, 1]).Append('\n'); }
            ctlText.text = sa.ToString(); ctlKeys.text = sk.ToString();
            foreach (var t in items) t.text = "";
            menuHint.text = "A / B  back";
            return;
        }
        menuTitle.text = GameMenu.IsTitleMenu ? "CHRONICLES OF THE WARRIOR" : "PAUSED";
        menuHint.text = "Stick up / down  -  A  confirm  -  B  back";
        var list = GameMenu.Items; int sel = GameMenu.Selected;
        for (int i = 0; i < items.Length; i++)
        {
            bool has = i < list.Length;
            items[i].text = has ? list[i].ToUpperInvariant() : "";
            items[i].color = i == sel ? Gold : new Color(0.85f, 0.85f, 0.9f);
            items[i].fontStyle = i == sel ? FontStyle.Bold : FontStyle.Normal;
        }
        selBar.localPosition = new Vector3(0f, 0.16f - sel * 0.1f, 0.001f);
    }
}
