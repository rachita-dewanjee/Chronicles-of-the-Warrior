using UnityEngine;

// Spatial wind: procedurally synthesised (no clips needed) gusty leaf-rustle loops on 3D sources up in the tree ring around the
// glade, plus a soft low wind bed. Each source starts at a different point of the loop so gusts roll around the listener.
public class WindAudio : MonoBehaviour
{
    public float radius = 30f, height = 7f; public int treeSources = 6;
    public float rustleVolume = 0.55f, bedVolume = 0.35f, gustVolume = 0.9f;
    public Vector2 gustEvery = new Vector2(6f, 14f);
    public static float Gust;   // 0..1 current gust strength near the player (cape, sway, etc. can read it)
    AudioClip[] gustClips; float nextGust; Transform listener;

    // A gust: band-passed noise that swells, peaks and dies away, with a rising-then-falling "howl" band
    static AudioClip MakeGust(string name, float seconds, float seed)
    {
        int sr = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100, n = (int)(sr * seconds); var d = new float[n];
        var rnd = new System.Random((int)(seed * 977)); float b1 = 0f, b2 = 0f, lo = 0f, prev = 0f, hp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n, x = (float)(rnd.NextDouble() * 2.0 - 1.0);
            float env = Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)), 1.6f) * (0.8f + 0.2f * Mathf.PerlinNoise(t * 12f, seed));
            float fc = Mathf.Lerp(250f, 900f, env) * (0.9f + 0.2f * Mathf.PerlinNoise(t * 5f, seed * 2f));     // howl pitch follows the swell
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * fc / sr);
            hp = 0.995f * (hp + x - prev); prev = x;
            b1 += a * (hp - b1); b2 += a * (b1 - b2);                                                              // resonant-ish band
            lo += 0.02f * (x - lo);                                                                               // low rumble body
            d[i] = (b2 * 2.2f + lo * 1.4f) * env;
        }
        var c = AudioClip.Create(name, n, 1, sr, false); c.SetData(d, 0); return c;
    }

    void Update()
    {
        Gust = Mathf.MoveTowards(Gust, 0f, Time.deltaTime * 0.25f);
        if (gustClips == null || Time.time < nextGust) return;
        nextGust = Time.time + Random.Range(gustEvery.x, gustEvery.y);
        if (!listener) { var l = FindAnyObjectByType<AudioListener>(); if (l) listener = l.transform; }
        Vector3 c = listener ? listener.position : Vector3.zero;
        var wz = FindAnyObjectByType<WindZone>(); Vector3 dir = wz ? wz.transform.forward : new Vector3(1f, 0f, 0.4f).normalized; dir.y = 0f; dir.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, dir) * Random.Range(-8f, 8f);
        var clip = gustClips[Random.Range(0, gustClips.Length)];
        StartCoroutine(Sweep(clip, c - dir * 28f + side + Vector3.up * 5f, c + dir * 28f + side + Vector3.up * 3f));
    }

    // the gust source travels downwind through the glade, so you hear it arrive, rush past and fade away
    System.Collections.IEnumerator Sweep(AudioClip clip, Vector3 from, Vector3 to)
    {
        var s = new GameObject("Wind Gust").AddComponent<AudioSource>(); s.transform.SetParent(transform, false);
        s.clip = clip; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 10f; s.maxDistance = 90f; s.dopplerLevel = 0f; s.spread = 90f;
        s.volume = gustVolume * Random.Range(0.75f, 1f); s.pitch = Random.Range(0.85f, 1.1f); s.Play();
        float dur = clip.length / s.pitch, t = 0f;
        while (t < dur) { t += Time.deltaTime; float k = t / dur; s.transform.position = Vector3.Lerp(from, to, k); Gust = Mathf.Max(Gust, Mathf.Sin(Mathf.PI * k)); yield return null; }
        Destroy(s.gameObject);
    }

    static AudioClip Make(string name, int seconds, float hp, float lp, float flutter, float seed)
    {
        int sr = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 44100, n = sr * seconds; var d = new float[n];
        var rnd = new System.Random((int)(seed * 1000)); float l1 = 0f, l2 = 0f, h = 0f, prevIn = 0f;
        float aL = 1f - Mathf.Exp(-2f * Mathf.PI * lp / sr), aH = Mathf.Exp(-2f * Mathf.PI * hp / sr);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)sr, x = (float)(rnd.NextDouble() * 2.0 - 1.0);
            h = aH * (h + x - prevIn); prevIn = x;                             // high-pass
            l1 += aL * (h - l1); l2 += aL * (l1 - l2);                         // 2-pole low-pass
            // gusts: slow layered swells, plus quick leaf flutter on the rustle
            float g = 0.45f + 0.35f * Mathf.Sin(t * 0.37f + seed) + 0.25f * Mathf.Sin(t * 0.91f + seed * 2f) + 0.15f * Mathf.Sin(t * 2.3f + seed * 3f);
            g = Mathf.Clamp01(g); g *= g;
            float fl = 1f - flutter + flutter * Mathf.PerlinNoise(t * 9f, seed);
            d[i] = l2 * g * fl * 3f;
        }
        int fade = sr / 2; for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * k + d[n - fade + i] * (1f - k); }   // seamless loop
        var c = AudioClip.Create(name, n - fade, 1, sr, false); var outD = new float[n - fade]; System.Array.Copy(d, outD, n - fade); c.SetData(outD, 0); return c;
    }

    void Start()
    {
        var rustle = Make("Wind Rustle", 24, 700f, 5200f, 0.55f, 1.7f);
        var bed = Make("Wind Bed", 30, 60f, 420f, 0.1f, 4.2f);
        for (int i = 0; i < treeSources; i++)
        {
            float a = i * Mathf.PI * 2f / treeSources + Random.Range(-0.3f, 0.3f);
            var s = new GameObject("Wind Rustle " + i).AddComponent<AudioSource>(); s.transform.SetParent(transform, false);
            s.transform.position = new Vector3(Mathf.Cos(a) * radius, height, Mathf.Sin(a) * radius * 0.8f);
            s.clip = rustle; s.loop = true; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 8f; s.maxDistance = 70f; s.dopplerLevel = 0f;
            s.volume = rustleVolume; s.pitch = Random.Range(0.85f, 1.15f); s.time = Random.Range(0f, rustle.length * 0.95f); s.Play();
        }
        gustClips = new[] { MakeGust("Gust A", 4.5f, 1.1f), MakeGust("Gust B", 6f, 2.7f), MakeGust("Gust C", 3.5f, 5.3f) }; nextGust = Time.time + 3f;
        var b = gameObject.AddComponent<AudioSource>(); b.clip = bed; b.loop = true; b.spatialBlend = 0.25f; b.volume = bedVolume; b.Play();
    }
}
