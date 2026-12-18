using UnityEngine;

// A loose flock of seabirds circling over the water: simple body + two flapping wings each, alternating flap and glide,
// banking into their turns. Silhouettes read well against the sunset sky.
public class BirdFlock : MonoBehaviour
{
    public Material birdMaterial;
    public int count = 14;
    public float radius = 45f, height = 30f, speed = 9f, wingspan = 1.3f;

    public AudioClip[] calls;   // 3D gull calls from each bird (Doppler + distance rolloff + stereo panning)
    class Bird { public Transform t, wl, wr; public AudioSource src; public float ang, r, h, phase, flapRate, dir, nextCall; public Vector3 last; }
    Bird[] birds;

    void Start()
    {
        birds = new Bird[count];
        for (int i = 0; i < count; i++)
        {
            var b = new Bird { ang = Random.value * Mathf.PI * 2f, r = radius * Random.Range(0.6f, 1.2f), h = height + Random.Range(-8f, 10f),
                phase = Random.value * 10f, flapRate = Random.Range(5f, 7f), dir = i % 4 == 0 ? -1f : 1f };
            b.t = new GameObject("Bird " + i).transform; b.t.SetParent(transform, false);
            Part(PrimitiveType.Capsule, b.t, Vector3.zero, new Vector3(0.09f, 0.09f, 0.42f) * wingspan, Quaternion.Euler(90, 0, 0));
            b.wl = Wing(b.t, -1); b.wr = Wing(b.t, 1);
            b.src = b.t.gameObject.AddComponent<AudioSource>(); b.src.spatialBlend = 1f; b.src.spatialize = true; b.src.dopplerLevel = 1f;
            b.src.rolloffMode = AudioRolloffMode.Logarithmic; b.src.minDistance = 25f; b.src.maxDistance = 300f; b.src.spread = 20f; b.src.playOnAwake = false;
            b.nextCall = Random.Range(1f, 12f);
            birds[i] = b;
        }
    }

    Transform Wing(Transform parent, float side)
    {
        var pivot = new GameObject("Wing").transform; pivot.SetParent(parent, false);
        Part(PrimitiveType.Quad, pivot, new Vector3(side * wingspan * 0.25f, 0, -0.03f), new Vector3(wingspan * 0.5f, 0.2f * wingspan, 1f), Quaternion.Euler(90, 0, 0));
        return pivot;
    }

    void Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot)
    {
        var g = GameObject.CreatePrimitive(type); Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localRotation = rot; g.transform.localScale = scale;
        var r = g.GetComponent<Renderer>(); if (birdMaterial) r.sharedMaterial = birdMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void Update()
    {
        float t = Time.time;
        foreach (var b in birds)
        {
            b.ang += b.dir * speed / b.r * Time.deltaTime;
            var p = transform.position + new Vector3(Mathf.Cos(b.ang) * b.r, b.h + Mathf.Sin(t * 0.4f + b.phase) * 3f, Mathf.Sin(b.ang) * b.r);
            var v = p - b.last; b.last = p; b.t.position = p;
            if (v.sqrMagnitude > 1e-6f) b.t.rotation = Quaternion.LookRotation(v, Vector3.up) * Quaternion.Euler(0, 0, -b.dir * 18f);   // bank into the turn
            // flap for a few seconds, then glide with wings held slightly up
            bool glide = Mathf.Sin(t * 0.5f + b.phase) > 0.3f;
            float a = glide ? 8f : Mathf.Sin(t * b.flapRate + b.phase) * 38f;
            b.wl.localRotation = Quaternion.Euler(0, 0, -a); b.wr.localRotation = Quaternion.Euler(0, 0, a);
            if (calls != null && calls.Length > 0 && t > b.nextCall)
            {
                b.src.pitch = Random.Range(0.88f, 1.12f); b.src.PlayOneShot(calls[Random.Range(0, calls.Length)], Random.Range(0.8f, 1f));
                b.nextCall = t + Random.Range(5f, 16f);
            }
        }
    }
}
