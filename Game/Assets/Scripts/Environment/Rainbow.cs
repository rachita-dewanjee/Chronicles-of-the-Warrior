using UnityEngine;

// A rainbow arc in the sky opposite the sun. It fades in when the storm clears (press K to stop the rain)
// and fades out again after a while, like the real thing.
public class Rainbow : MonoBehaviour
{
    public float distance = 300f, radius = 160f, showSeconds = 90f, maxAlpha = 0.55f;
    MeshRenderer mr; Material mat; RainStorm storm; float alpha, timer; bool wasRaining;   // becomes true once the storm is in full swing

    void Start()
    {
        storm = FindAnyObjectByType<RainStorm>();
        mat = new Material(Shader.Find("Chronicles/Rainbow"));
        gameObject.AddComponent<MeshFilter>().sharedMesh = BuildArc();
        mr = gameObject.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    Mesh BuildArc()
    {
        int seg = 96; var v = new Vector3[(seg + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[seg * 6];
        for (int i = 0; i <= seg; i++)
        {
            float a = Mathf.PI * i / seg, c = Mathf.Cos(a), s = Mathf.Sin(a);
            v[i * 2] = new Vector3(c, s, 0) * radius * 0.9f; v[i * 2 + 1] = new Vector3(c, s, 0) * radius;
            uv[i * 2] = new Vector2(i / (float)seg, 0); uv[i * 2 + 1] = new Vector2(i / (float)seg, 1);
            if (i < seg) { int k = i * 6, b = i * 2; tri[k] = b; tri[k + 1] = b + 1; tri[k + 2] = b + 2; tri[k + 3] = b + 1; tri[k + 4] = b + 3; tri[k + 5] = b + 2; }
        }
        var m = new Mesh { vertices = v, uv = uv, triangles = tri }; m.RecalculateBounds(); m.bounds = new Bounds(Vector3.zero, Vector3.one * radius * 3f);
        return m;
    }

    void LateUpdate()
    {
        var cam = Camera.main; if (!cam) return;
        bool raining = storm && storm.Intensity > 0.5f;
        if (wasRaining && storm && storm.Intensity < 0.2f) timer = showSeconds;   // storm just cleared
        if (raining) wasRaining = true; else if (timer > 0f) wasRaining = false;
        timer -= Time.deltaTime;
        // Visible after a storm clears, and whenever the sky is dry (rain toggled off with K)
        float target = (!storm || timer > 0f || storm.Intensity < 0.2f) ? maxAlpha : 0f;
        alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime * 0.08f);
        mat.SetFloat("_Alpha", alpha); mr.enabled = alpha > 0.001f;

        // Anti-solar point: opposite the sun, centred low so the arc rises above the horizon
        var sun = RenderSettings.sun ? RenderSettings.sun.transform.forward : Vector3.forward;
        var away = Vector3.ProjectOnPlane(sun, Vector3.up).normalized;
        transform.position = cam.transform.position + away * distance - Vector3.up * radius * 0.35f;
        transform.rotation = Quaternion.LookRotation(away, Vector3.up);
    }
}
