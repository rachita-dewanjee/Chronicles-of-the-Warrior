using UnityEngine;

// Holds HDRP effect prefabs wired by editor setup: Vefects fire / Pyro flames for the fire sword, and Vefects Zap lightning
// (+ its SFX) for clashes and hits.
public class FireSwordAssets : MonoBehaviour
{
    public GameObject firePrefab;
    public GameObject zapKnight, zapSamurai;
    public AudioClip[] zapSmall, zapBig;
    public static GameObject Fire;
    static FireSwordAssets I;
    AudioSource src;

    void Awake()
    {
        I = this; if (firePrefab) Fire = firePrefab;
        src = gameObject.AddComponent<AudioSource>(); src.spatialBlend = 0.6f; src.playOnAwake = false;
    }

    // lightning burst at a blade contact: crackling arcs + zap sound layered under the steel clash
    public static void Zap(Vector3 at, bool big)
    {
        if (!I) return; var pf = CharacterForm.IsSamurai && I.zapSamurai ? I.zapSamurai : I.zapKnight; if (!pf) return;
        var z = Instantiate(pf, at, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        foreach (Transform t in z.GetComponentsInChildren<Transform>(true)) { var n = t.name; if (n == "Flare" || n == "Zap Add Floor" || n == "Scorch") t.gameObject.SetActive(false); }   // mid-air clash: no ground flash / scorch / flare bar
        z.transform.localScale = Vector3.one * (big ? 0.6f : 0.4f); Destroy(z, 2f); Haptics.Pulse(0.25f, big ? 1f : 0.8f, big ? 0.14f : 0.08f); Haptics.Flash(new Color(1f, 0.95f, 0.5f), 0.15f);   // electric snap
        foreach (var l in z.GetComponentsInChildren<Light>(true)) l.intensity *= 0.35f;   // softer bloom on the bolt
        foreach (var ps in z.GetComponentsInChildren<ParticleSystem>(true)) { var mm = ps.main; var c = mm.startColor; if (c.mode == ParticleSystemGradientMode.Color) { var col = c.color * 0.7f; col.a = c.color.a * 0.7f; mm.startColor = col; } }
        var clips = big && I.zapBig != null && I.zapBig.Length > 0 ? I.zapBig : I.zapSmall;
        if (clips != null && clips.Length > 0) { I.src.transform.position = at; I.src.pitch = Random.Range(0.92f, 1.1f); I.src.PlayOneShot(clips[Random.Range(0, clips.Length)], big ? 0.55f : 0.35f); }
    }
}
