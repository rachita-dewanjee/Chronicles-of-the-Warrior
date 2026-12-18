using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// God rays through the canopy: soft additive beams angled along the real sun direction, each turning about its own axis to
// face the camera. They breathe slowly and fade out when the camera gets close so they never wash the screen.
public class LightShafts : MonoBehaviour
{
    public int count = 14; public float innerRadius = 12f, outerRadius = 30f, canopyHeight = 9f;
    public Color color = new Color(1f, 0.9f, 0.72f); public float intensity = 1.3f;
    Transform[] beams; Vector3[] feet; float[] widths, phase; Material[] mats; Vector3 toSun; Camera cam;

    static Texture2D Tex()
    {
        int w = 64, h = 256; var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float u = (x + 0.5f) / w * 2f - 1f, v = (y + 0.5f) / h;
            float across = Mathf.Exp(-u * u * 2.5f) * (0.75f + 0.25f * Mathf.PerlinNoise(x * 0.25f, 3.1f));    // soft edges, faint streaks
            float along = Mathf.SmoothStep(0f, 1f, v / 0.6f) * Mathf.SmoothStep(0f, 1f, (1f - v) / 0.35f);    // fades out near the ground, soft top
            float a = across * along; px[y * w + x] = new Color(a, a, a, a);
        }
        t.SetPixels(px); t.Apply(true); return t;
    }

    void Start()
    {
        Light sun = null; foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional) { sun = l; break; }
        if (!sun) { enabled = false; return; }
        toSun = -sun.transform.forward; var flat = new Vector3(toSun.x, 0f, toSun.z).normalized; toSun = (flat * 0.55f + Vector3.up * 0.85f).normalized;   // steep slanting shafts, leaning away from the sun
        var tex = Tex(); var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); var mesh = quad.GetComponent<MeshFilter>().sharedMesh; Destroy(quad);
        beams = new Transform[count]; feet = new Vector3[count]; widths = new float[count]; phase = new float[count]; mats = new Material[count];
        float groundY = transform.position.y;
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f), r = Random.Range(innerRadius, outerRadius);
            feet[i] = new Vector3(Mathf.Cos(a) * r, groundY, Mathf.Sin(a) * r * 0.8f); widths[i] = Random.Range(2.5f, 5.5f); phase[i] = Random.Range(0f, 10f);
            var m = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            m.SetFloat("_Surface", 1f); m.SetFloat("_BlendMode", 1f); m.SetFloat("_DoubleSidedEnable", 1f); m.SetFloat("_CullMode", 0f);
            m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", color * intensity); HDMaterial.ValidateMaterial(m); mats[i] = m;
            var g = new GameObject("Shaft " + i); g.transform.SetParent(transform, false);
            if (i == 0) Debug.Log($"[Shafts] sun {toSun} foot {feet[i]}");
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false; beams[i] = g.transform;
        }
    }

    void LateUpdate()
    {
        if (beams == null) return; if (!cam) cam = Camera.main; if (!cam) return;
        float len = canopyHeight / toSun.y;
        for (int i = 0; i < beams.Length; i++)
        {
            Vector3 foot = feet[i], top = foot + toSun * len, mid = (foot + top) * 0.5f, axis = toSun;
            Vector3 toCam = cam.transform.position - mid; Vector3 side = Vector3.Cross(axis, toCam).normalized;   // spin about the beam axis to face the camera
            Vector3 normal = Vector3.Cross(side, axis);
            beams[i].SetPositionAndRotation(mid, Quaternion.LookRotation(-normal, axis));
            beams[i].localScale = new Vector3(widths[i], len, 1f);
            float dist = Vector3.Cross(axis, cam.transform.position - foot).magnitude;                             // camera distance from the beam line
            float near = Mathf.InverseLerp(2.5f, 8f, dist), breathe = 0.65f + 0.35f * Mathf.PerlinNoise(Time.time * 0.15f, phase[i]);
            mats[i].SetColor("_BaseColor", color * intensity * near * breathe);
        }
    }
}
