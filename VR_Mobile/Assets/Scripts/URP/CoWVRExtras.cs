// VR polish in the style of the phone version:
//  - WRIST MAP: a PUBG-style mini-map strapped to your left forearm (next to the health bar). It turns with you:
//    the gold arrow (you) always points up, the red dot is the boss.
//  - BUTTON CARDS: bring a controller up near your face and a little card appears beside it with the same icons
//    as the phone buttons (ATTACK, HEAVY, SLAM ...) and which Quest button does what. Also shown for the first 25 s.
using UnityEngine;

public class CoWVRExtras : MonoBehaviour
{
    const int MarkerLayer = 31;   // markers only the map camera sees

    Camera mapCam; RenderTexture mapRT; Transform mapQuad, youMarker, bossMarker; DarkKnightAI boss;
    Transform rightCard, leftCard; float startT;
    Font font; Material fontMat;

    void Start()
    {
        startT = Time.unscaledTime;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        fontMat = new Material(font.material) { shader = Shader.Find("GUI/Text Shader"), renderQueue = 4010 };
    }

    static Material Sprite(Texture t, Color c, int queue = 4000)
    {
        var m = new Material(Shader.Find("Sprites/Default")) { mainTexture = t, color = c, renderQueue = queue };
        return m;
    }
    static Transform Quad(string n, Transform parent, Material m, float size)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = n;
        q.transform.SetParent(parent, false); q.transform.localScale = Vector3.one * size;
        var r = q.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return q.transform;
    }
    TextMesh Text(Transform parent, string s, Vector3 pos, float size, Color c, TextAnchor a)
    {
        var g = new GameObject("Text"); g.transform.SetParent(parent, false); g.transform.localPosition = pos;
        var t = g.AddComponent<TextMesh>(); t.font = font; t.text = s; t.fontSize = 64; t.characterSize = size / 10f; t.anchor = a; t.color = c; t.fontStyle = FontStyle.Bold;
        g.GetComponent<MeshRenderer>().sharedMaterial = fontMat; return t;
    }

    // ---------------- wrist map ----------------
    void BuildMap(Transform knight)
    {
        mapRT = new RenderTexture(256, 256, 16) { name = "VR MiniMap" };
        mapCam = new GameObject("VR Map Camera").AddComponent<Camera>(); mapCam.transform.SetParent(transform, false);
        mapCam.orthographic = true; mapCam.orthographicSize = 20f; mapCam.targetTexture = mapRT; mapCam.stereoTargetEye = StereoTargetEyeMask.None;
        mapCam.clearFlags = CameraClearFlags.SolidColor; mapCam.backgroundColor = new Color(0.07f, 0.09f, 0.07f); mapCam.nearClipPlane = 0.1f; mapCam.farClipPlane = 60f; mapCam.depth = -20;
        var ad = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(mapCam); ad.renderPostProcessing = false; ad.renderShadows = false;
        var vr = CoWVR.Cam; if (vr) vr.cullingMask &= ~(1 << MarkerLayer);   // the headset never sees the markers
        foreach (var c in Camera.allCameras) if (c != mapCam) c.cullingMask &= ~(1 << MarkerLayer);
        // markers floating above you / the boss, seen from the map camera only
        youMarker = Quad("Map You", transform, Sprite(CoWMobile.ArrowTex(), new Color(1f, 0.85f, 0.35f), 3000), 3.2f); youMarker.gameObject.layer = MarkerLayer;
        bossMarker = Quad("Map Boss", transform, Sprite(CoWMobile.DiscTex(), new Color(1f, 0.15f, 0.15f), 3000), 2.6f); bossMarker.gameObject.layer = MarkerLayer;
        // the map screen on the forearm: dark frame + map + "N"-style heading tick
        mapQuad = new GameObject("Wrist Map").transform; mapQuad.SetParent(transform, false);
        Quad("Frame", mapQuad, Sprite(Texture2D.whiteTexture, new Color(0f, 0f, 0f, 0.7f), 3998), 1.08f).localPosition = new Vector3(0f, 0f, 0.002f);
        Quad("Map", mapQuad, Sprite(mapRT, Color.white, 3999), 1f);
        var tick = Quad("Up", mapQuad, Sprite(Texture2D.whiteTexture, new Color(1f, 0.85f, 0.35f, 0.9f), 4001), 1f); tick.localScale = new Vector3(0.06f, 0.02f, 1f); tick.localPosition = new Vector3(0f, 0.47f, -0.001f);
    }

    void UpdateMap(Transform knight, Transform head, Transform lh)
    {
        if (!mapCam) BuildMap(knight);
        float yaw = head.eulerAngles.y;
        // track-up map: your view direction is always up on the map
        mapCam.transform.SetPositionAndRotation(knight.position + Vector3.up * 4.5f, Quaternion.Euler(90f, yaw, 0f));
        mapCam.enabled = Time.frameCount % 3 == 0;
        youMarker.SetPositionAndRotation(knight.position + Vector3.up * 3.2f, Quaternion.Euler(90f, yaw, 0f));
        if (!boss) boss = FindAnyObjectByType<DarkKnightAI>();
        bool bossOn = boss && boss.isActiveAndEnabled && !boss.IsDead;
        bossMarker.gameObject.SetActive(bossOn);
        if (bossOn)
        {   // keep the dot on the map edge when the boss is far away
            var d = boss.transform.position - knight.position; d.y = 0f; float max = mapCam.orthographicSize * 0.88f;
            if (d.magnitude > max) d = d.normalized * max;
            bossMarker.SetPositionAndRotation(knight.position + d + Vector3.up * 3.3f, Quaternion.Euler(90f, 0f, 0f));
        }
        // strap it to the forearm, a bit toward the elbow from the health bar, facing your eyes
        bool show = lh && lh.gameObject.activeInHierarchy && !GameMenu.IsOpen && !KnightInput.Locked;
        mapQuad.gameObject.SetActive(show);
        if (!show) return;
        Vector3 at = lh.position + lh.up * 0.07f - lh.forward * 0.17f;
        Vector3 toEye = head.position - at;
        mapQuad.SetPositionAndRotation(at, Quaternion.LookRotation(-toEye, Vector3.up));
        mapQuad.localScale = Vector3.one * 0.12f;
    }

    // ---------------- controller button cards (phone icons) ----------------
    Transform BuildCard(string title, (string icon, string key, string label)[] rows, bool right)
    {
        var card = new GameObject(title + " Card").transform; card.SetParent(transform, false);
        float h = 0.03f * rows.Length + 0.03f;
        Quad("Back", card, Sprite(Texture2D.whiteTexture, new Color(0.03f, 0.03f, 0.05f, 0.82f), 3998), 1f).localScale = new Vector3(0.17f, h, 1f);
        Quad("Line", card, Sprite(Texture2D.whiteTexture, new Color(0.93f, 0.78f, 0.45f, 0.9f), 3999), 1f).localScale = new Vector3(0.17f, 0.002f, 1f);
        card.Find("Line").localPosition = new Vector3(0f, h * 0.5f - 0.024f, -0.001f);
        Text(card, title, new Vector3(0f, h * 0.5f - 0.012f, -0.001f), 0.012f, new Color(0.93f, 0.78f, 0.45f), TextAnchor.MiddleCenter);
        for (int i = 0; i < rows.Length; i++)
        {
            float y = h * 0.5f - 0.042f - i * 0.03f;
            var ic = Quad("Icon", card, Sprite(CoWMobile.IconTex(rows[i].icon, 96), Color.white, 4002), 0.022f); ic.localPosition = new Vector3(-0.07f, y, -0.001f);
            Text(card, rows[i].key, new Vector3(-0.052f, y, -0.001f), 0.0105f, new Color(0.93f, 0.78f, 0.45f), TextAnchor.MiddleLeft);
            Text(card, rows[i].label, new Vector3(0.0f, y, -0.001f), 0.0105f, Color.white, TextAnchor.MiddleLeft);
        }
        return card;
    }

    void UpdateCard(ref Transform card, Transform hand, Transform head, bool right)
    {
        if (!card)
            card = right ? BuildCard("RIGHT HAND", new[] { ("Attack", "RT", "ATTACK"), ("Heavy", "GRIP", "HEAVY"), ("Slam", "A", "JUMP SLAM"), ("Kick", "B", "KICK"), ("Dodge", "STICK", "PULL BACK = DODGE") }, true)
                         : BuildCard("LEFT HAND", new[] { ("Block", "LT", "BLOCK / RAISE SHIELD"), ("Mount", "GRIP", "HORSE"), ("Spin", "X", "SPIN"), ("Lock", "Y", "SEND WOLF"), ("Pause", "MENU", "PAUSE") }, false);
        bool near = hand && hand.gameObject.activeInHierarchy && Vector3.Distance(hand.position, head.position) < 0.42f;
        bool show = !GameMenu.IsOpen && hand && hand.gameObject.activeInHierarchy && (near || Time.unscaledTime - startT < 25f);
        card.gameObject.SetActive(show);
        if (!show) return;
        Vector3 side = Vector3.ProjectOnPlane(head.right, Vector3.up).normalized * (right ? 1f : -1f);
        Vector3 at = hand.position + side * 0.13f + Vector3.up * 0.06f;
        card.SetPositionAndRotation(at, Quaternion.LookRotation(at - head.position, Vector3.up));
    }

    void LateUpdate()
    {
        var knight = CoWVR.Knight; var head = CoWVR.Head;
        if (!CoWVR.Active || !knight || !head) return;
        bool fp = CoWVR.FirstPerson;
        UpdateMap(knight, head, fp ? CoWVR.LeftHand : null);
        UpdateCard(ref rightCard, fp ? CoWVR.RightHand : null, head, true);
        UpdateCard(ref leftCard, fp ? CoWVR.LeftHand : null, head, false);
    }

    void OnDestroy() { if (mapRT) mapRT.Release(); }
}
