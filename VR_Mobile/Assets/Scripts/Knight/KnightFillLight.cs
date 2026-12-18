using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Soft camera-side key/fill on the knight so his armour texture reads even when he stands in tree shadow.
public class KnightFillLight : MonoBehaviour
{
    public float intensity = 70000f;   // lumens
    Light l; Camera cam;
    void Start()
    {
        l = new GameObject("Knight Fill Light").AddComponent<Light>(); l.type = LightType.Point; l.range = 7f; l.color = new Color(1f, 0.93f, 0.84f); l.shadows = LightShadows.None;
        var hd = l.gameObject.AddComponent<HDAdditionalLightData>(); l.intensity = intensity; hd.affectsVolumetric = false;
        cam = Camera.main;
    }
    void LateUpdate()
    {
        if (!l) return; if (!cam) cam = Camera.main; if (!cam) return;
        var toCam = cam.transform.position - transform.position; toCam.y = 0f;
        l.transform.position = transform.position + Vector3.up * 1.7f + toCam.normalized * 3f + cam.transform.right * 1.2f;   // high, camera-side, slightly off-axis
    }
    void OnDestroy() { if (l) Destroy(l.gameObject); }
}
