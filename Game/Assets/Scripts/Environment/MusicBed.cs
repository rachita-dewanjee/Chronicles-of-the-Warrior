using UnityEngine;

// Combat music: Ruined Temple - taiko war drums; Church (after the wrath cutscene) - a synthesized dark cathedral bed:
// minor organ chords, a low choir hum and slow, heavy war drums.
public class MusicBed : MonoBehaviour
{
    AudioSource src, drums; float target;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure()
    {
        var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        if ((sc == "KnightRuinedTemple" || sc == "KnightChurch") && !FindAnyObjectByType<MusicBed>()) new GameObject("Music Bed").AddComponent<MusicBed>();
    }
    void Start()
    {
        bool church = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "KnightChurch"; ChurchWrath.Done = false;
        src = gameObject.AddComponent<AudioSource>(); src.loop = true; src.spatialBlend = 0f; src.volume = 0f; src.priority = 10;
        src.clip = Resources.Load<AudioClip>(church ? "Music/ChurchChant" : "Music/Taiko"); if (!src.clip && church) src.clip = Cathedral(); if (src.clip) src.Play();
        target = church ? 0f : 0.35f;
    }
    void Update()
    {
        if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "KnightChurch") target = ChurchWrath.Done ? 0.45f : 0f;
        if (KnightInput.Locked && !ChurchWrath.Done) target = Mathf.Min(target, 0.12f);   // duck under cutscenes / the warp
        src.volume = Mathf.MoveTowards(src.volume, target, Time.unscaledDeltaTime * 0.25f);
        var boss = FindAnyObjectByType<DarkKnightAI>();
        if (boss && boss.IsDead)
        {   if (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name != "KnightChurch") target = 0f;
            else {   /* victory: the holy chant swells */
                target = 1f; src.volume = Mathf.MoveTowards(src.volume, 1f, Time.unscaledDeltaTime * 0.3f);
                if (ChurchEnding.Fading) src.volume = Mathf.MoveTowards(src.volume, 0.25f, Time.unscaledDeltaTime * 0.15f); } }
    }
    static AudioClip Cathedral()
    {
        int sr = 32000; float len = 16f; int n = (int)(sr * len); var d = new float[n];
        float[][] chords = { new[] { 73.4f, 87.3f, 110f }, new[] { 58.3f, 73.4f, 87.3f }, new[] { 49f, 58.3f, 73.4f }, new[] { 55f, 69.3f, 82.4f } };   // Dm Bb Gm A
        var rnd = new System.Random(7); float beat = 60f / 84f;
        for (int i = 0; i < n; i++)
        {   float t = i / (float)sr; int ci = (int)(t / 4f) % 4; float ct = t % 4f; float env = Mathf.Clamp01(ct / 0.8f) * Mathf.Clamp01((4f - ct) / 0.6f);
            float v = 0f;
            foreach (var f0 in chords[ci]) for (int h = 1; h <= 4; h++) for (int o = 1; o <= 2; o++) v += Mathf.Sin(2f * Mathf.PI * f0 * o * h * t * (1f + 0.002f * Mathf.Sin(t * 5f))) / (h * o * 2f);
            v *= 0.05f * env;
            v += Mathf.Sin(2f * Mathf.PI * chords[ci][0] * 4f * t + Mathf.Sin(t * 5.5f) * 0.4f) * 0.04f * env;   // choir hum
            float bt = t % (beat * 4f); foreach (var (at, amp) in new[] { (0f, 1f), (beat * 2f, 0.85f), (beat * 3f, 0.45f), (beat * 3.5f, 0.35f) })
            {   float dt = bt - at; if (dt >= 0f && dt < 0.9f) { float fq = Mathf.Lerp(42f, 85f, Mathf.Exp(-dt * 18f)); v += Mathf.Sin(2f * Mathf.PI * fq * dt) * Mathf.Exp(-dt * 6f) * 0.55f * amp + ((float)rnd.NextDouble() * 2f - 1f) * Mathf.Exp(-dt * 40f) * 0.12f * amp; } }
            d[i] = Mathf.Clamp(v, -1f, 1f); }
        var c = AudioClip.Create("Cathedral War", n, 1, sr, false); c.SetData(d, 0); return c;
    }
}
