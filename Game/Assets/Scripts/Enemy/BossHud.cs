using UnityEngine;
using UnityEngine.UI;

// Cinematic boss HUD on a screen-space canvas: name card fades in centre-screen, then a long bar slides up with a gold
// frame, a pale chip that trails the damage, and a red pulse when he's enraged. Fades out after his death.
public class BossHud : MonoBehaviour
{
    public DarkKnightAI boss; public string epithet = "Sworn Blade of the Hollow Crown";
    CanvasGroup cardG, barG; RectTransform barRoot, fill, chipR; Image fillImg; float t = -1f, chip = 1f, chipHold, lastHp = 1f, fade = 1f;

    static Image Rect(Transform p, string n, Color c, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        var g = new GameObject(n, typeof(RectTransform), typeof(Image)); g.transform.SetParent(p, false);
        var r = (RectTransform)g.transform; r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = oMin; r.offsetMax = oMax;
        var i = g.GetComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
    }
    static Text Label(Transform p, string s, int size, FontStyle st, Color c, Vector2 aMin, Vector2 aMax, TextAnchor al)
    {
        var g = new GameObject("Text", typeof(RectTransform), typeof(Text)); g.transform.SetParent(p, false);
        var r = (RectTransform)g.transform; r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = r.offsetMax = Vector2.zero;
        var x = g.GetComponent<Text>(); x.text = s; x.fontSize = size; x.fontStyle = st; x.color = c; x.alignment = al; x.raycastTarget = false;
        x.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); x.horizontalOverflow = HorizontalWrapMode.Overflow;
        g.AddComponent<Shadow>().effectDistance = new Vector2(2, -2); return x;
    }

    void Start()
    {
        var cv = gameObject.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 50;
        var sc = gameObject.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
        var gold = new Color(0.85f, 0.65f, 0.3f, 0.95f);
        // name card
        var card = new GameObject("Card", typeof(RectTransform), typeof(CanvasGroup)); card.transform.SetParent(transform, false);
        var cr = (RectTransform)card.transform; cr.anchorMin = new Vector2(0, 0.6f); cr.anchorMax = new Vector2(1, 0.78f); cr.offsetMin = cr.offsetMax = Vector2.zero;
        cardG = card.GetComponent<CanvasGroup>(); cardG.alpha = 0f;
        Label(card.transform, boss.displayName, 64, FontStyle.Bold, new Color(0.93f, 0.89f, 0.8f), new Vector2(0, 0.35f), new Vector2(1, 1), TextAnchor.MiddleCenter);
        Rect(card.transform, "Rule", gold, new Vector2(0.32f, 0.3f), new Vector2(0.68f, 0.3f), new Vector2(0, -1), new Vector2(0, 1));
        Label(card.transform, epithet, 24, FontStyle.Italic, gold, new Vector2(0, 0f), new Vector2(1, 0.28f), TextAnchor.MiddleCenter);
        // bar
        var bar = new GameObject("Bar", typeof(RectTransform), typeof(CanvasGroup)); bar.transform.SetParent(transform, false);
        barRoot = (RectTransform)bar.transform; barRoot.anchorMin = barRoot.anchorMax = new Vector2(0.5f, 0f); barRoot.sizeDelta = new Vector2(960, 14); barRoot.anchoredPosition = new Vector2(0, 60);
        barG = bar.GetComponent<CanvasGroup>(); barG.alpha = 0f;
        Rect(bar.transform, "Frame", gold, Vector2.zero, Vector2.one, new Vector2(-5, -5), new Vector2(5, 5));
        Rect(bar.transform, "Back", new Color(0.05f, 0.03f, 0.03f, 0.95f), Vector2.zero, Vector2.one, new Vector2(-3, -3), new Vector2(3, 3));
        chipR = Rect(bar.transform, "Chip", new Color(0.95f, 0.82f, 0.55f, 0.85f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).rectTransform;
        fillImg = Rect(bar.transform, "Fill", new Color(0.6f, 0.04f, 0.03f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); fill = fillImg.rectTransform;
        foreach (var x in new[] { -0.5f, 0.5f }) { var cap = Rect(bar.transform, "Cap", gold, new Vector2(0.5f + x, 0.5f), new Vector2(0.5f + x, 0.5f), new Vector2(-6, -12), new Vector2(6, 12)); cap.rectTransform.localRotation = Quaternion.Euler(0, 0, 45); }
        var nm = Label(bar.transform, boss.displayName, 26, FontStyle.Bold, new Color(0.93f, 0.89f, 0.8f), new Vector2(0, 1), new Vector2(1, 1), TextAnchor.LowerLeft);
        ((RectTransform)nm.transform).offsetMin = new Vector2(0, 8); ((RectTransform)nm.transform).offsetMax = new Vector2(0, 42);
    }

    void Update()
    {
        if (!boss) { Destroy(gameObject); return; }
        bool live = boss.InFight;
        if (live && t < 0f) t = 0f;
        if (t < 0f) return;
        float dt = Time.unscaledDeltaTime; t += dt;
        float hp = boss.Health / boss.maxHealth;
        if (hp < lastHp) chipHold = 0.6f; lastHp = hp;
        chipHold -= dt; if (chipHold <= 0f) chip = Mathf.MoveTowards(chip, hp, dt * 0.35f); chip = Mathf.Max(chip, hp);
        if (boss.IsDead) fade = Mathf.MoveTowards(fade, 0f, dt * 0.4f);
        cardG.alpha = Mathf.Clamp01(t / 0.6f) * Mathf.Clamp01((3.2f - t) / 0.8f);
        float slide = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.6f) / 0.7f));
        barG.alpha = slide * fade; barRoot.anchoredPosition = new Vector2(0, 70f + 50f * slide);   // well clear of the screen edge
        fill.anchorMax = new Vector2(hp, 1f); chipR.anchorMax = new Vector2(chip, 1f);
        float pulse = boss.Enraged ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f) : 0f;
        fillImg.color = new Color(Mathf.Lerp(0.6f, 0.9f, pulse), 0.04f, 0.03f);
        if (boss.IsDead && fade <= 0f) Destroy(gameObject);
    }
}
