using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

// Press N for a cinematic day <-> night time-lapse. One directional "sky light" travels the whole way: the sun sinks toward
// the horizon, warms to golden hour and fades (exponentially, so auto-exposure follows naturally), then rises again as a
// cool blue moon on the other side. Sky/fog/grading volumes and the fireflies blend over the same eased timeline.
public class DayNightToggle : MonoBehaviour
{
    public Light skyLight;
    public Volume dayVolume, nightVolume;
    public ParticleSystem fireflies;
    public bool startAtNight = true;
    public float seconds = 8f;
    [Header("Day (sun)")] public Vector3 sunTravelDir = new Vector3(-0.78f, -0.55f, -0.3f); public float sunLux = 100000f, sunKelvin = 4300f;
    [Header("Night (moon)")] public Vector3 moonTravelDir = new Vector3(0.72f, -0.5f, -0.35f); public float moonLux = 3f, moonKelvin = 9500f;
    public float horizonKelvin = 2300f, horizonElevation = 1.5f;

    public float nightShaftBoost = 3.5f;
    [Tooltip("Lights that carry the sky light in (e.g. stained-glass window projectors): they dim and recolour with it")]
    public Light[] linkedLights;
    [Tooltip("Shown only by day (e.g. rainbow, gulls) / only at night")]
    public GameObject[] dayOnly, nightOnly;
    [Tooltip("Sky disc size in degrees: sun -> moon (0 = leave unchanged)")]
    public float sunDiscDeg = 0f, moonDiscDeg = 0f;
    [Tooltip("Sky halo around the disc (0 = leave unchanged)")]
    public float sunHalo = 0f, moonHalo = 0.4f;
    public Color sunHaloTint = new Color(0, 0, 0, 0), moonHaloTint = new Color(0.55f, 0.6f, 0.7f, 1f);
    float t, target, fireRate, dayDimmer = 1f; float[] linkedBase; UnityEngine.Rendering.HighDefinition.HDAdditionalLightData hd;

    void Start()
    {
        if (fireflies) fireRate = fireflies.emission.rateOverTime.constant;
        linkedBase = linkedLights == null ? new float[0] : System.Array.ConvertAll(linkedLights, l => l ? l.intensity : 0f);
        hd = skyLight.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
        if (hd) dayDimmer = hd.volumetricDimmer;          // keep the scene's own daytime haze glow (forcing 1 washed the forest out)
        t = target = startAtNight ? 1f : 0f; Apply();
    }

    public void SetNight(bool night) => target = night ? 1f : 0f;   // scripted dawn / dusk (fades over `seconds`)

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.nKey.wasPressedThisFrame) target = 1f - target;
        if (Mathf.Approximately(t, target)) return;
        t = Mathf.MoveTowards(t, target, Time.deltaTime / seconds); Apply();
    }

    static float Ease(float x) => x * x * (3f - 2f * x);
    static void ElevAz(Vector3 travel, out float e, out float a) { var s = -travel.normalized; e = Mathf.Asin(s.y) * Mathf.Rad2Deg; a = Mathf.Atan2(s.x, s.z) * Mathf.Rad2Deg; }

    void Apply()
    {
        ElevAz(sunTravelDir, out var es, out var az0); ElevAz(moonTravelDir, out var em, out var az1);
        // elevation: dip to the horizon at the midpoint; azimuth: swing across smoothly
        float h = t < 0.5f ? Mathf.Lerp(es, horizonElevation, Ease(t * 2f)) : Mathf.Lerp(horizonElevation, em, Ease(t * 2f - 1f));
        float az = Mathf.LerpAngle(az0, az1, Ease(t)) * Mathf.Deg2Rad, hr = h * Mathf.Deg2Rad;
        var sky = new Vector3(Mathf.Cos(hr) * Mathf.Sin(az), Mathf.Sin(hr), Mathf.Cos(hr) * Mathf.Cos(az));
        skyLight.transform.rotation = Quaternion.LookRotation(-sky);
        // intensity: exponential (log-space) blend sun -> moon, colour: daylight -> golden hour -> moonlight blue
        skyLight.intensity = Mathf.Exp(Mathf.Lerp(Mathf.Log(sunLux), Mathf.Log(moonLux), Ease(t)));
        skyLight.colorTemperature = t < 0.5f ? Mathf.Lerp(sunKelvin, horizonKelvin, Ease(t * 2f)) : Mathf.Lerp(horizonKelvin, moonKelvin, Ease(t * 2f - 1f));
        float n = Ease(Mathf.Clamp01((t - 0.15f) / 0.7f));
        float ratio = skyLight.intensity / sunLux;
        for (int i = 0; i < linkedBase.Length; i++)
            if (linkedLights[i]) { linkedLights[i].intensity = linkedBase[i] * ratio; linkedLights[i].colorTemperature = skyLight.colorTemperature; }
        if (!hd) hd = skyLight.GetComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>();
        if (hd) hd.volumetricDimmer = Mathf.Lerp(startAtNight ? 1f : dayDimmer, nightShaftBoost, n);          // moon shafts glow stronger in the night haze
        if (hd && sunDiscDeg > 0f) hd.angularDiameter = Mathf.Lerp(sunDiscDeg, moonDiscDeg, Ease(t));
        if (hd && sunHalo > 0f)
        {
            if (sunHaloTint.a == 0f) sunHaloTint = hd.flareTint;
            hd.flareSize = Mathf.Lerp(sunHalo, moonHalo, Ease(t));                 // big golden sun halo -> small cool moon glow
            hd.flareTint = Color.Lerp(sunHaloTint, moonHaloTint, Ease(t));
        }
        if (dayOnly != null) foreach (var g in dayOnly) if (g) g.SetActive(t < 0.5f);
        if (nightOnly != null) foreach (var g in nightOnly) if (g) g.SetActive(t >= 0.5f);
        dayVolume.weight = 1f - n; nightVolume.weight = n;
        if (fireflies) { var e = fireflies.emission; e.rateOverTime = fireRate * Mathf.Clamp01((t - 0.6f) / 0.4f); }
    }
}
