using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Top HUD: player bar top-left (crimson/gold), Dread Knight bar top-right (violet/silver). Replaces the old bottom boss bar.
// Heavy hits on the player: drowsy daze - bloom/flare bloom-out, chromatic fringe, lens wobble, vignette.
public class PlayerHud : MonoBehaviour
{
    KnightController kc; DarkKnightAI boss; float pGhost = 1f, pShown = 1f, pFlash, bGhost = 1f, bShown = 1f, bFlash, alpha, bAlpha, daze;
    Font serif; Texture2D px; Volume vol; LensDistortion ld; ChromaticAberration chr; Bloom bloom; Vignette vg; ColorAdjustments ca;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure() { if (!FindAnyObjectByType<PlayerHud>() && FindAnyObjectByType<KnightController>()) new GameObject("Player HUD").AddComponent<PlayerHud>(); }

    void Start()
    {
        serif = CoWFonts.OS(new[] { "Georgia", "Times New Roman" }, 32);
        px = new Texture2D(1, 1); px.SetPixel(0, 0, Color.white); px.Apply();
        var sv = FindAnyObjectByType<Volume>(); if (sv) gameObject.layer = sv.gameObject.layer;
        vol = gameObject.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 200f; vol.weight = 0f;
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        ld = p.Add<LensDistortion>(true); chr = p.Add<ChromaticAberration>(true); chr.intensity.Override(1f);
        bloom = p.Add<Bloom>(true); bloom.intensity.Override(0.9f); bloom.scatter.Override(0.85f);
        vg = p.Add<Vignette>(true); vg.intensity.Override(0.5f); vg.color.Override(new Color(0.15f, 0.02f, 0.02f));
        ca = p.Add<ColorAdjustments>(true); ca.saturation.Override(-35f); ca.postExposure.Override(0.5f);
        vol.profile = p;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (!kc) kc = CineFx.Hero(); if (!boss) boss = FindAnyObjectByType<DarkKnightAI>();
        foreach (var bh in FindObjectsByType<BossHud>(FindObjectsSortMode.None)) bh.enabled = false;   // old bottom bar off
        if (kc)
        {   float hp = kc.HealthFraction;
            if (hp < pShown - 0.001f) { pFlash = 1f; if (pShown - hp > 0.025f) { daze = 1f; Blood(); } }   // a heavy blow: drowsy daze
            pShown = hp; pGhost = pGhost > hp ? Mathf.MoveTowards(pGhost, hp, dt * (pFlash > 0.2f ? 0.05f : 0.45f)) : hp; pFlash = Mathf.MoveTowards(pFlash, 0f, dt * 2.5f); }
        if (boss)
        {   float hp = boss.Health / boss.maxHealth; if (hp < bShown - 0.001f) bFlash = 1f;
            bShown = hp; bGhost = bGhost > hp ? Mathf.MoveTowards(bGhost, hp, dt * (bFlash > 0.2f ? 0.05f : 0.45f)) : hp; bFlash = Mathf.MoveTowards(bFlash, 0f, dt * 2.5f); }
        bool hide = KnightInput.Locked || GameMenu.IsOpen || ChurchEnding.Playing;
        alpha = Mathf.MoveTowards(alpha, hide ? 0f : 1f, dt * 3f);
        bAlpha = Mathf.MoveTowards(bAlpha, hide || !boss || !boss.isActiveAndEnabled || boss.IsDead ? 0f : 1f, dt * (boss && boss.IsDead ? 0.5f : 3f));

        daze = Mathf.MoveTowards(daze, 0f, dt / 1.8f); float k = daze * daze * (3f - 2f * daze);
        if (vol) { vol.weight = k; ld.intensity.Override(Mathf.Sin(Time.unscaledTime * 7f) * 0.35f * k); ld.scale.Override(1f - 0.04f * k); }
    }

    ParticleSystem blood; float splat;
    Texture2D splatTex; readonly Rect[] splats = new Rect[5]; readonly float[] splatRot = new float[5];
    static Texture2D MakeSplat()
    {   int n = 256; var t = new Texture2D(n, n, TextureFormat.RGBA32, false); var px = new Color32[n * n]; var rnd = new System.Random(3);
        var blobs = new System.Collections.Generic.List<Vector3> { new Vector3(128, 128, 60) };
        for (int i = 0; i < 26; i++) { float a = (float)rnd.NextDouble() * 6.283f, d = 40f + (float)rnd.NextDouble() * 75f; blobs.Add(new Vector3(128 + Mathf.Cos(a) * d, 128 + Mathf.Sin(a) * d, 4f + (float)rnd.NextDouble() * 16f)); }
        for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {   float v = 0f; foreach (var b in blobs) { float dx = x - b.x, dy = y - b.y; v += b.z * b.z / (dx * dx + dy * dy + 1f); }
            float a = Mathf.Clamp01((v - 0.9f) * 3f) * (0.75f + 0.25f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f)); float dk = Mathf.Clamp01(v * 0.25f);
            px[y * n + x] = new Color(Mathf.Lerp(0.45f, 0.22f, dk), 0.01f, 0.01f, a * 0.9f); }
        t.SetPixels32(px); t.Apply(); return t; }
    void Blood()
    {   splat = 1f; if (!splatTex) splatTex = MakeSplat();
        float W = Screen.width, H = Screen.height;
        for (int i = 0; i < splats.Length; i++) { float s = H * Random.Range(0.18f, 0.38f); bool l = Random.value < 0.5f; float x = l ? Random.Range(-s * 0.3f, W * 0.22f) : Random.Range(W * 0.72f, W - s * 0.7f); splats[i] = new Rect(x, Random.Range(-s * 0.3f, H - s * 0.6f), s, s); splatRot[i] = Random.Range(0f, 360f); } if (!kc) return;
        if (!blood)
        {   blood = new GameObject("Blood Spill").AddComponent<ParticleSystem>(); blood.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = blood.main; m.loop = false; m.playOnAwake = false; m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.1f); m.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 6.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.09f); m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.35f, 0.01f, 0.01f), new Color(0.6f, 0.03f, 0.02f)); m.gravityModifier = 2.2f; m.maxParticles = 400; m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = blood.emission; em.rateOverTime = 0f; var sh = blood.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.08f;
            var sz = blood.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            var col = blood.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.dampen = 0.9f; col.bounce = 0.05f; col.lifetimeLoss = 0.3f;
            var r = blood.GetComponent<ParticleSystemRenderer>(); var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); mat.SetColor("_BaseColor", new Color(0.45f, 0.02f, 0.02f)); r.material = mat; }
        var t = kc.transform; var dir = boss ? (t.position - boss.transform.position) : -t.forward; dir.y = 0f; dir = dir.sqrMagnitude > 0.01f ? dir.normalized : -t.forward;
        blood.transform.SetPositionAndRotation(t.position + Vector3.up * 1.3f + dir * 0.2f, Quaternion.LookRotation(dir + Vector3.up * 0.5f));
        blood.Emit(Random.Range(70, 110));
    }

    void OnGUI()
    {
#if UNITY_EDITOR
        float ppp = UnityEditor.EditorGUIUtility.pixelsPerPoint; if (ppp > 0f && Mathf.Abs(ppp - 1f) > 0.01f) GUI.matrix = Matrix4x4.Scale(new Vector3(1f / ppp, 1f / ppp, 1f));   // HiDPI editor: lay out in pixels
#endif
        float H = Screen.height, W = Screen.width; GUI.depth = 10;
        if (daze > 0.05f) Fill(0, 0, W, H, new Color(1f, 0.9f, 0.75f, 0.25f * daze * daze));   // flare wash
        splat = Mathf.MoveTowards(splat, 0f, Time.unscaledDeltaTime / 1.5f);
        if (splat > 0f) for (int i = 0; i < 10; i++) { float e = (10 - i) / 10f, a = 0.07f * splat * e; Fill(0, 0, W, H * 0.02f * i, new Color(0.35f, 0f, 0f, a)); Fill(0, H - H * 0.02f * i, W, H * 0.02f * i, new Color(0.35f, 0f, 0f, a)); Fill(0, 0, W * 0.012f * i, H, new Color(0.35f, 0f, 0f, a)); Fill(W - W * 0.012f * i, 0, W * 0.012f * i, H, new Color(0.35f, 0f, 0f, a)); }   // blood at the screen edges
        if (splat > 0f && splatTex) { var o = GUI.color; var m = GUI.matrix; GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(splat * 1.4f));
            for (int i = 0; i < splats.Length; i++) { GUIUtility.RotateAroundPivot(splatRot[i], splats[i].center); GUI.DrawTexture(splats[i], splatTex); GUI.matrix = m; } GUI.color = o; }   // splatters on the lens
        if (kc && alpha > 0f) Bar(W * 0.06f, H * 0.09f, W * 0.27f, CharacterForm.IsSamurai ? "SAMURAI" : "HOLY KNIGHT", pShown, pGhost, pFlash, alpha, false,
            new Color(0.78f, 0.58f, 0.18f), new Color(0.85f, 0.25f, 0.1f), new Color(0.95f, 0.82f, 0.5f));
        if (boss && bAlpha > 0f) Bar(W * 0.94f - W * 0.29f, H * 0.09f, W * 0.29f, "THE DREAD KNIGHT", bShown, bGhost, bFlash, bAlpha * alpha, true,
            new Color(0.42f, 0.12f, 0.62f), new Color(0.6f, 0.25f, 0.85f), new Color(0.72f, 0.55f, 0.9f));
    }

    void Bar(float x, float y, float w, string name, float v, float ghost, float flash, float a, bool right, Color fill, Color lowCol, Color trim)
    {
        float H = Screen.height, h = Mathf.Max(6f, H * 0.011f); trim.a = a * 0.75f;
        var st = new GUIStyle(GUI.skin.label) { font = serif, fontSize = Mathf.RoundToInt(H * 0.024f), wordWrap = false, clipping = TextClipping.Overflow, alignment = right ? TextAnchor.LowerRight : TextAnchor.LowerLeft };
        var r = new Rect(x, y - H * 0.05f, w, H * 0.045f);
        st.normal.textColor = new Color(0, 0, 0, 0.7f * a); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), name, st); st.normal.textColor = trim; GUI.Label(r, name, st);
        Fill(x - 1, y - 1, w + 2, h + 2, new Color(0f, 0f, 0f, 0.55f * a)); Fill(x - 1, y + h + 2, w + 2, 1, trim);
        float gx = right ? x + w * (1f - ghost) : x, fx = right ? x + w * (1f - v) : x;   // boss bar drains toward the right edge
        Fill(gx, y, w * ghost, h, new Color(0.75f, 0.6f, 0.4f, 0.45f * a));
        float low = v < 0.25f && !right ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8f) : 0f; var c = Color.Lerp(fill, lowCol, low); c.a = a;
        Fill(fx, y, w * v, h, c);
        if (flash > 0f) Fill(fx, y, w * v, h, new Color(1f, 0.9f, 0.8f, flash * 0.15f * a));
    }

    void Fill(float x, float y, float w, float h, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(new Rect(x, y, w, h), px); GUI.color = o; }
}
