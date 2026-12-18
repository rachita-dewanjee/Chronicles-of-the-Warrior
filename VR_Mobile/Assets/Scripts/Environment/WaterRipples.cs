using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// HDRP water ripples around a wading character: a sphere WaterDeformer under him (a soft bulge/dip that travels with him)
// plus expanding ring deformers dropped behind as he moves, scaled by speed. Needs deformation enabled on the WaterSurface.
public class WaterRipples : MonoBehaviour
{
    public float waterHeight;
    WaterDeformer body; Vector3 last; float nextRing;
    readonly System.Collections.Generic.List<(WaterDeformer d, float t)> rings = new();

    WaterDeformer Make(string n, float size, float amp)
    {
        var d = new GameObject(n).AddComponent<WaterDeformer>(); d.type = WaterDeformerType.Sphere;
        d.regionSize = new Vector2(size, size); d.amplitude = amp; return d;
    }

    void Start() { body = Make("Ripple Body", 1.6f, 0f); last = transform.position; SplashFX.WaterHeight = waterHeight; }

    void Update()
    {
        var p = transform.position; float speed = (p - last).magnitude / Mathf.Max(Time.deltaTime, 1e-4f); last = p;
        bool wet = p.y < waterHeight + 0.05f && p.y > waterHeight - 1.6f;
        body.transform.position = new Vector3(p.x, waterHeight, p.z);
        body.amplitude = Mathf.Lerp(body.amplitude, wet ? -0.05f - Mathf.Min(speed, 6f) * 0.012f : 0f, 1f - Mathf.Exp(-8f * Time.deltaTime));
        if (wet && speed > 0.4f && Time.time > nextRing)
        {   // a ring left in his wake: grows and fades
            nextRing = Time.time + Mathf.Lerp(0.35f, 0.12f, Mathf.InverseLerp(0.4f, 6f, speed));
            var r = Make("Ripple Ring", 0.6f, 0.05f + Mathf.Min(speed, 6f) * 0.01f); r.transform.position = new Vector3(p.x, waterHeight, p.z); rings.Add((r, 0f));
        }
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            var (d, t) = rings[i]; t += Time.deltaTime; float u = t / 1.2f;
            if (u >= 1f || !d) { if (d) Destroy(d.gameObject); rings.RemoveAt(i); continue; }
            float s = Mathf.Lerp(0.6f, 3.2f, u); d.regionSize = new Vector2(s, s); d.amplitude *= 0.96f; rings[i] = (d, t);
        }
    }
    void OnDestroy() { if (body) Destroy(body.gameObject); foreach (var r in rings) if (r.d) Destroy(r.d.gameObject); }
}
