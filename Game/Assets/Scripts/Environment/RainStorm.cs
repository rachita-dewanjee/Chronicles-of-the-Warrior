using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Storm: camera-following rain with ground splashes, darker overcast mood, lightning flashes and
// distance-delayed thunder (spatial audio). K toggles it for demos.
public class RainStorm : MonoBehaviour
{
    public bool raining = true;
    public float rainRate = 14000f, areaSize = 40f;
    public Vector2 lightningInterval = new Vector2(7f, 18f);
    public Material rainMaterialOverride;   // HDRP: editor-made material asset (runtime-made ones render wrong)
    public AudioClip rainLoop; public AudioClip[] thunderClips;

    ParticleSystem rain; Light sun; AudioSource rainAudio;
    float sunBase, ambientBase, fogBase; Color sunColor;
    static readonly int RainId = Shader.PropertyToID("_RainIntensity");
    float intensity;
    public float Intensity => intensity;
    public static float FlashAmount; public static bool Hold;   // Hold: no strikes (e.g. while a title card is up)   // 0..1 while a lightning flash is lit (screen flash overlay reads it)

    void Start()
    {
        sun = RenderSettings.sun;
        if (!sun) foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.shadows != LightShadows.None && l.name != "Lightning Light") { sun = l; break; }   // HDRP often leaves RenderSettings.sun empty
        if (sun) { sunBase = sun.intensity; sunColor = sun.color; }
        Debug.Log($"[Storm] sun {(sun ? sun.name : "none")}");
        ambientBase = RenderSettings.ambientIntensity; fogBase = RenderSettings.fogDensity;
        rain = BuildRain();
        if (rainLoop) { rainAudio = gameObject.AddComponent<AudioSource>(); rainAudio.clip = rainLoop; rainAudio.loop = true; rainAudio.spatialBlend = 0f; rainAudio.volume = 0.6f; rainAudio.Play(); }
        StartCoroutine(Lightning());
    }

    ParticleSystem BuildRain()
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        mat.SetColor("_BaseColor", new Color(0.82f, 0.86f, 0.92f, 0.38f));   // a bit more visible
        // Soft streak texture: thin bright core, feathered sides, tapered ends (no hard rectangles)
        var tex = new Texture2D(16, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 128; y++) for (int x = 0; x < 16; x++)
        {
            float across = Mathf.Exp(-Mathf.Pow((x - 7.5f) / 2.2f, 2)), along = Mathf.Sin(Mathf.PI * y / 127f);
            tex.SetPixel(x, y, new Color(1, 1, 1, across * along * along));
        }
        tex.Apply(); mat.SetTexture("_BaseMap", tex);
        // Fade drops that pass right in front of the lens
        mat.SetFloat("_CameraFadingEnabled", 1f); mat.EnableKeyword("_FADING_ON");
        mat.SetFloat("_CameraNearFadeDistance", 0.5f); mat.SetFloat("_CameraFarFadeDistance", 3f);
        mat.SetVector("_CameraFadeParams", new Vector4(0.5f, 1f / 2.5f, 0, 0));
        mat.SetFloat("_Surface", 1f); mat.SetFloat("_Blend", 0f);
        mat.SetOverrideTag("RenderType", "Transparent"); mat.renderQueue = 3000;
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0); mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        var go = new GameObject("Rain"); go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
        var main = ps.main; main.loop = true; main.startLifetime = 1.4f; main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.016f);          // fine, varied drops
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1, 1, 1, 0.5f), Color.white); main.maxParticles = 30000; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-1f, -0.5f); vel.y = new ParticleSystem.MinMaxCurve(-22f, -18f); vel.z = new ParticleSystem.MinMaxCurve(0.2f, 0.6f);
        var em = ps.emission; em.rateOverTime = rainRate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(areaSize, 1f, areaSize);
        var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 1f; mat = rainMaterialOverride ? rainMaterialOverride : FxMaterial.ToPipeline(mat, false); r.material = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        // Splashes where drops hit the ground or puddles
        var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.quality = ParticleSystemCollisionQuality.Low;
        col.lifetimeLoss = 1f; col.bounce = 0f; col.maxCollisionShapes = 64;
        var splashGo = new GameObject("Splash"); splashGo.transform.SetParent(go.transform, false);
        var sp = splashGo.AddComponent<ParticleSystem>(); sp.Stop();
        var sm = sp.main; sm.startLifetime = 0.25f; sm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f); sm.startSize = 0.03f; sm.gravityModifier = 1.5f; sm.maxParticles = 6000;
        var se = sp.emission; se.rateOverTime = 0; se.SetBursts(new[] { new ParticleSystem.Burst(0f, 2, 4) });
        var ss = sp.shape; ss.shapeType = ParticleSystemShapeType.Hemisphere; ss.radius = 0.02f;
        var sr = splashGo.GetComponent<ParticleSystemRenderer>(); sr.material = mat;
        var sub = ps.subEmitters; sub.enabled = true; sub.AddSubEmitter(sp, ParticleSystemSubEmitterType.Collision, ParticleSystemSubEmitterProperties.InheritNothing);
        ps.Play();
        return ps;
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.kKey.wasPressedThisFrame) raining = !raining;
        intensity = Mathf.MoveTowards(intensity, raining ? 1f : 0f, Time.deltaTime * 0.5f);
        Shader.SetGlobalFloat(RainId, intensity);

        var cam = Camera.main;
        if (cam) rain.transform.position = cam.transform.position + Vector3.up * 14f + cam.transform.forward * 6f;
        var em = rain.emission; em.rateOverTime = rainRate * intensity;

        // Overcast mood scales with intensity
        if (sun && sun == RenderSettings.sun && !flashing) sun.intensity = Mathf.Lerp(sunBase, sunBase * 0.4f, intensity);
        RenderSettings.ambientIntensity = Mathf.Lerp(ambientBase, ambientBase * 0.6f, intensity);
        RenderSettings.fogDensity = Mathf.Lerp(fogBase, fogBase * 2.2f, intensity);
        if (rainAudio) rainAudio.volume = 0.6f * intensity;
    }

    bool flashing;
    IEnumerator Lightning()
    {
        while (true)
        {
            yield return new WaitForSeconds(Random.Range(lightningInterval.x, lightningInterval.y));
            if (intensity < 0.5f || !sun || Hold) continue;
            yield return StrikeOnce(Random.Range(300f, 1400f));
        }
    }

    // phase-2 barrage: rapid strikes close by, thunder cracking almost on top of them
    public void Barrage(int count) { StartCoroutine(BarrageRoutine(count)); }
    IEnumerator BarrageRoutine(int count)
    {
        for (int i = 0; i < count; i++)
        {   while (flashing) yield return null;
            yield return StrikeOnce(Random.Range(60f, 250f));
            yield return new WaitForSeconds(Random.Range(0.15f, 0.6f));
        }
    }

    IEnumerator StrikeOnce(float thunderDistance)
    {
        {
            if (!sun) yield break;
            flashing = true;
            float baseI = sun.intensity;
            var cam = Camera.main ? Camera.main.transform : transform;
            // Strike somewhere in front of the player so the bolt is visible in the sky
            var dir = Quaternion.Euler(0, Random.Range(-60f, 60f), 0) * Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            var strike = cam.position + dir * Random.Range(120f, 220f);
            BuildBolt(strike);
            if (!flashLight) { flashLight = new GameObject("Lightning Light").AddComponent<Light>(); flashLight.type = LightType.Directional; flashLight.shadows = LightShadows.None; /* HDRP: only the sun casts shadows */ flashLight.color = new Color(0.78f, 0.85f, 1f); }
            flashLight.transform.rotation = Quaternion.LookRotation((cam.position - (strike + Vector3.up * 120f)).normalized);
            var sky = RenderSettings.skybox; float skyBase = sky && sky.HasProperty("_Exposure") ? sky.GetFloat("_Exposure") : 1f;
            for (int i = 0; i < Random.Range(2, 4); i++)       // flicker: 2-3 sudden, short flashes
            {
                bolt.enabled = true; flashLight.enabled = true; flashLight.intensity = Mathf.Max(sunBase, 1000f) * Random.Range(0.2f, 0.32f); FlashAmount = Random.Range(0.25f, 0.4f);   /* HDRP lux: scale to the sun, plus a screen flash */   // bright rim on the knight
                sun.color = new Color(0.8f, 0.85f, 1f); sun.intensity = baseI * Random.Range(1.08f, 1.2f);
                RenderSettings.ambientIntensity = ambientBase * 2.5f;
                if (sky && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", skyBase * 3.5f);   // whole sky lights up
                yield return new WaitForSeconds(Random.Range(0.03f, 0.055f));
                bolt.enabled = i == 0; flashLight.enabled = false; FlashAmount = 0f;
                sun.color = sunColor; sun.intensity = baseI; RenderSettings.ambientIntensity = ambientBase * 0.6f;
                if (sky && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", skyBase);
                yield return new WaitForSeconds(Random.Range(0.05f, 0.15f));
            }
            bolt.enabled = false;
            flashing = false;
            // Thunder arrives later the farther the strike (sound ~340 m/s)
            float distance = thunderDistance;
            if (thunderClips != null && thunderClips.Length > 0 && Camera.main) StartCoroutine(Thunder(distance));
        }
    }

    Light flashLight; LineRenderer bolt;

    // Jagged branching bolt from the clouds down to the horizon, drawn as a bright additive line
    void BuildBolt(Vector3 ground)
    {
        if (!bolt)
        {
            bolt = new GameObject("Lightning Bolt").AddComponent<LineRenderer>();
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetColor("_BaseColor", new Color(0.85f, 0.9f, 1f, 1f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);   // additive
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
            m.SetInt("_ZWrite", 0); m.renderQueue = 3100; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            bolt.material = FxMaterial.ToPipeline(m, true); bolt.widthMultiplier = 1.6f; bolt.numCapVertices = 2;
            bolt.widthCurve = AnimationCurve.Linear(0, 1f, 1, 0.3f);
            bolt.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        int n = 18; var pts = new Vector3[n];
        var top = ground + Vector3.up * 160f + Random.insideUnitSphere * 30f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)(n - 1);
            pts[i] = Vector3.Lerp(top, ground, t) + (i > 0 && i < n - 1 ? Random.insideUnitSphere * 9f : Vector3.zero);
        }
        bolt.positionCount = n; bolt.SetPositions(pts); bolt.enabled = false;
    }

    // original thunder: one clip, spatial, delayed by distance. Rapid strikes share one rumble (overlapping clips sounded broken).
    static float lastThunder = -99f;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetThunder() { lastThunder = -99f; }   /* domain reload is off: a stale timestamp from the last play muted the storm every other run */
    IEnumerator Thunder(float distance)
    {
        yield return new WaitForSeconds(distance / 340f);
        if (Time.time - lastThunder < 3f) yield break;
        lastThunder = Time.time;
        var cam = Camera.main.transform;
        var src = new GameObject("Thunder").AddComponent<AudioSource>();
        src.transform.position = cam.position + Quaternion.Euler(0, Random.Range(0f, 360f), 0) * Vector3.forward * 60f + Vector3.up * 40f;
        src.clip = thunderClips[Random.Range(0, thunderClips.Length)];
        src.spatialBlend = 1f; src.minDistance = 40f; src.maxDistance = 600f; src.volume = Mathf.Lerp(1f, 0.5f, distance / 1400f);
        src.Play(); Destroy(src.gameObject, src.clip.length + 0.5f);
    }
}