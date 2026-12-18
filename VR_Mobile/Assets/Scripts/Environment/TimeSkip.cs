using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Sunset shore: after ~2.5 min of fighting the Dread Knight tears time-space - violent shake + rumble, glare, colour
// distortion, a title - then both are flung into the Ruined Temple, where the fight carries on (boss health kept).
[DefaultExecutionOrder(1000)]   // shake applied after the follow camera
public class TimeSkip : MonoBehaviour
{
    public static bool Continuing; static float carryHealth = -1f;
    public float fightSeconds = 15f, dayAt = -1f; public string next = "KnightRuinedTemple"; public bool drowsy = true; bool dayDone;   // both warps: ripple + blur
    float shake, start = -1f; string title, sub; float cardA; Font serif;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Ensure(); Ensure(); }
    static void Ensure()
    {
        var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        DarkKnightAI.HealthFloor = sc == "KnightSunsetShore" ? 0.45f : sc == "KnightRuinedTemple" ? 0.2f : sc == "KnightChurch" ? 0.1f : 0f;   /* church: unkillable at 10% until the final showdown */
        if (sc == "KnightSunsetShore" && !FindAnyObjectByType<TimeSkip>()) new GameObject("Time Skip").AddComponent<TimeSkip>();
        if (sc == "KnightRuinedTemple" && !FindAnyObjectByType<MidnightGrade>()) new GameObject("Midnight Grade").AddComponent<MidnightGrade>();
        if (sc == "KnightRuinedTemple" && Continuing) new GameObject("Time Skip Arrival").AddComponent<TimeSkipArrival>().health = carryHealth;
        if (sc == "KnightRuinedTemple" && !FindAnyObjectByType<TimeSkip>())   // temple: dawn breaks after 35 s, then 30 s later time fractures again -> the church
        {   var ts = new GameObject("Time Skip").AddComponent<TimeSkip>(); ts.dayAt = 15f; ts.fightSeconds = 45f; ts.next = "KnightChurch"; ts.drowsy = true; }
        if (sc == "KnightChurch" && Continuing) { new GameObject("Time Skip Arrival").AddComponent<TimeSkipArrival>().health = carryHealth; new GameObject("Church Wrath").AddComponent<ChurchWrath>(); }
    }

    void Start() { serif = CoWFonts.OS(new[] { "Georgia", "Times New Roman" }, 64); }

    void Update()
    {
        if (TransformationArrival.Playing || TransformationArrival.Pending || MountedCombat.Active || next == "KnightRuinedTemple" && CharacterForm.IsSamurai && !MountedCombat.Finished) { start = -1f; return; }   // shore: the clock starts once he is unhorsed   // the clock starts once he is back on foot
        var boss = FindAnyObjectByType<DarkKnightAI>(); if (!boss || boss.IsDead) return;
        if (start < 0f) start = Time.time;
        if (Time.time - start > 4f && boss.Health <= boss.maxHealth * DarkKnightAI.HealthFloor + 0.5f) { start = Time.time - fightSeconds - 1f; dayAt = -1f; }   // beaten down to the floor: he tears time now
        if (!dayDone && dayAt > 0f && Time.time - start > dayAt) { dayDone = true; /* keep the health floor: he must not die before the church (was set to 0 here, which let him die in the temple and stalled the story) */ var dn = FindAnyObjectByType<DayNightToggle>(); if (dn) dn.SetNight(false); }
        if (Time.time - start > fightSeconds) { start = float.MaxValue; StartCoroutine(Tear(boss)); }
    }

    IEnumerator Tear(DarkKnightAI boss)
    {
        var cam = Camera.main; KnightInput.Locked = true; KnightInput.ScriptedDir = Vector3.zero; WeepingPortal.Held = true;
        boss.CinematicSwing("WarCry");
        var vg = new GameObject("Time Tear Grade"); var sv = FindAnyObjectByType<Volume>(); if (sv) vg.layer = sv.gameObject.layer;
        var vol = vg.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = sv ? sv.priority + 20f : 60f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>(); var ca = prof.Add<ChromaticAberration>(true); var ld = prof.Add<LensDistortion>(true);
        var adj = prof.Add<ColorAdjustments>(true); var bl = prof.Add<Bloom>(true); vol.profile = prof;
        title = "THE DREAD KNIGHT TEARS THROUGH TIME"; sub = "Centuries collapse in a single heartbeat...";
        if (next == "KnightChurch") { title = "TIME FRACTURES ONCE MORE"; sub = "The world ripples... and dissolves like a dream"; }
        var dof = prof.Add<DepthOfField>(drowsy); var vig = prof.Add<Vignette>(drowsy);
        if (drowsy) { dof.mode.Override(DepthOfFieldMode.Gaussian); DofCompat.nearFocus.Override(0f); DofCompat.nearFocus.Override(0.01f); }
        float T = 11f;
        for (float t = 0; t < T; t += Time.unscaledDeltaTime)
        {   float k = t / T, build = Mathf.Clamp01(t / 4f), peak = Mathf.Clamp01((t - 7f) / 3f);
            shake = Mathf.Lerp(0.05f, 0.35f, build) + peak * 0.3f;
            ca.intensity.Override(Mathf.Clamp01(0.4f + 0.6f * build));
            ld.intensity.Override(Mathf.Sin(t * 7f) * 0.35f * build + peak * -0.5f);
            adj.hueShift.Override(Mathf.Sin(t * 3.1f) * 60f * build); adj.saturation.Override(20f * build);
            adj.postExposure.Override(Mathf.PerlinNoise(t * 9f, 1f) * 1.5f * build + peak * 2.5f);              // glare flicker, white-out at the end
            bl.intensity.Override(0.6f + build * 1.2f + peak * 2f);
            cardA = Mathf.Clamp01((t - 1.5f) * 1.5f) * Mathf.Clamp01((T - 1f - t) * 2f);
            if (Mathf.Repeat(t, 0.45f) < Time.unscaledDeltaTime) { Haptics.Pulse(1f, 1f, 0.4f); Haptics.Flash(Random.value < 0.5f ? new Color(0.6f, 0.3f, 1f) : Color.white, 0.3f); }
            if (drowsy)   // heavy, drowsy ripple: slow lens wobble, deep focus blur closing in, sinking vignette, drained colour
            {   ld.intensity.Override(Mathf.Sin(t * 2.3f) * 0.6f * build + Mathf.Sin(t * 5.7f) * 0.12f * build);
                dof.gaussianStart.Override(Mathf.Lerp(40f, 0.2f, build)); dof.gaussianEnd.Override(Mathf.Lerp(80f, 1.5f, build));
                adj.hueShift.Override(0f); adj.saturation.Override(-45f * build); vig.intensity.Override(0.25f + 0.35f * build);
                adj.postExposure.Override(Mathf.Sin(t * 1.7f) * 0.4f * build + peak * 2.2f); shake *= 1.4f;
                Time.timeScale = Mathf.Lerp(1f, 0.45f, build); }
            else Time.timeScale = Mathf.Lerp(1f, 0.6f, peak);
            yield return null;
        }
        carryHealth = boss.Health; Continuing = true; title = null; Time.timeScale = 1f;
        KnightInput.Locked = false; WeepingPortal.Held = false;
        ScreenFader.Travel(next, drowsy ? new Color(0.9f, 0.85f, 1f) : Color.white);
    }

    void LateUpdate()
    {
        var cam = Camera.main; if (!cam || shake <= 0f) return;
        float tt = Time.unscaledTime * 30f;
        cam.transform.position += new Vector3(Mathf.PerlinNoise(tt, 0f) - 0.5f, Mathf.PerlinNoise(0f, tt) - 0.5f, Mathf.PerlinNoise(tt, tt) - 0.5f) * shake;
        cam.transform.rotation *= Quaternion.Euler(0f, 0f, (Mathf.PerlinNoise(tt * 0.5f, 3f) - 0.5f) * shake * 30f);
    }

    void OnGUI()
    {
        if (title == null || cardA < 0.01f) return;
        GUI.color = new Color(0f, 0f, 0f, 0.55f * cardA); GUI.DrawTexture(new Rect(0, Screen.height * 0.39f, Screen.width, Screen.height * 0.21f), Texture2D.whiteTexture); GUI.color = Color.white;   // dark band: readable through glare
        var st = new GUIStyle(GUI.skin.label) { font = serif, fontSize = Mathf.RoundToInt(Screen.height * 0.06f), alignment = TextAnchor.MiddleCenter };
        st.normal.textColor = new Color(0f, 0f, 0f, 0.6f * cardA); GUI.Label(new Rect(3, Screen.height * 0.42f + 3, Screen.width, Screen.height * 0.1f), title, st);
        st.normal.textColor = new Color(0.95f, 0.9f, 1f, cardA); GUI.Label(new Rect(0, Screen.height * 0.42f, Screen.width, Screen.height * 0.1f), title, st);
        var s2 = new GUIStyle(st) { fontSize = Mathf.RoundToInt(Screen.height * 0.036f), fontStyle = FontStyle.Italic }; s2.normal.textColor = new Color(0f, 0f, 0f, cardA * 0.8f);
        GUI.Label(new Rect(2, Screen.height * 0.52f + 2, Screen.width, Screen.height * 0.06f), sub, s2); s2.normal.textColor = new Color(0.92f, 0.88f, 1f, cardA);
        GUI.Label(new Rect(0, Screen.height * 0.52f, Screen.width, Screen.height * 0.05f), sub, s2);
    }
}

// Ruined Temple after the time-skip: the Dread Knight is already here, mid-fight, at the health he had on the shore.
public class TimeSkipArrival : MonoBehaviour
{
    public float health;
    IEnumerator Start()
    {
        yield return null;
        var boss = FindAnyObjectByType<DarkKnightAI>();
        if (boss) { if (health > 0f) boss.SetHealth(health); boss.CinematicEnd(); }
        Haptics.Pulse(0.8f, 0.8f, 0.5f);
        yield return new WaitForSeconds(3f);
        TimeSkip.Continuing = false;
    }
}

// Ruined Temple night: deep midnight-blue grade with a cold moon glow, weighted by the day/night toggle's night amount.
public class MidnightGrade : MonoBehaviour
{
    DayNightToggle dnt; Volume vol;
    void Start()
    {
        dnt = FindAnyObjectByType<DayNightToggle>();
        if (dnt) { dnt.moonKelvin = 13000f; dnt.moonHaloTint = new Color(0.45f, 0.6f, 1f, 1f); dnt.moonHalo = Mathf.Max(dnt.moonHalo, 0.6f); }
        var sv = FindAnyObjectByType<Volume>(); if (sv) gameObject.layer = sv.gameObject.layer;
        vol = gameObject.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 40f;
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        var wb = p.Add<WhiteBalance>(true); wb.temperature.Override(-25f); wb.tint.Override(4f);
        var ca = p.Add<ColorAdjustments>(true); ca.colorFilter.Override(new Color(0.72f, 0.82f, 1f)); ca.saturation.Override(-5f); ca.postExposure.Override(-0.6f); ca.contrast.Override(12f);
        var sh = p.Add<ShadowsMidtonesHighlights>(true); sh.shadows.Override(new Vector4(0.8f, 0.9f, 1.25f, 0f)); sh.highlights.Override(new Vector4(0.9f, 1f, 1.15f, 0f));
        var bl = p.Add<Bloom>(true); bl.intensity.Override(0.15f); bl.tint.Override(new Color(0.55f, 0.7f, 1f));
        vol.profile = p;
    }
    Light fill, rim; float fill0;
    void Update()
    {
        vol.weight = dnt && dnt.nightVolume ? dnt.nightVolume.weight : 1f;   // only as night falls
        if (!fill) { var g = GameObject.Find("Knight Fill Light"); if (g) { fill = g.GetComponent<Light>(); fill0 = fill.intensity; } }
        if (!rim) { var g = GameObject.Find("Combat Rim Light"); if (g) rim = g.GetComponent<Light>(); }
        if (rim) { rim.intensity = 16000f * Mathf.Lerp(1f, 0.004f, vol.weight); rim.colorTemperature = Mathf.Lerp(4200f, 11000f, vol.weight); }   // samurai rim light: cold and faint by moonlight
        if (fill) { fill.intensity = fill0 * Mathf.Lerp(1f, 0.0006f, vol.weight); fill.color = Color.Lerp(new Color(1f, 0.93f, 0.84f), new Color(0.6f, 0.72f, 1f), vol.weight); }   // daylight fill would blow out the night
    }
}

// Church, final showdown (~14 s cutscene, 6 s after arriving): letterboxed wide of the nave, push onto the samurai's face,
// a burst of light as he becomes the knight again - furious that the Dread Knight brought his darkness into a holy place -
// over-the-shoulder on the Dread Knight's war cry, then a side two-shot under the title.
public class ChurchWrath : MonoBehaviour
{
    public static bool Done; string who, line, title, sub, spoken; float lineA, cardA, bars, flash, shake; Font serif;
    IEnumerator Start()
    {
        serif = CoWFonts.OS(new[] { "Georgia", "Times New Roman" }, 64);
        yield return new WaitForSeconds(6f);
        var kc = FindAnyObjectByType<KnightController>(); var boss = FindAnyObjectByType<DarkKnightAI>(); var cam = Camera.main;
        if (!kc || !boss || !cam) yield break;
        var tpc = cam.GetComponent<ThirdPersonCamera>(); var k = kc.transform; var b = boss.transform; float fov0 = cam.fieldOfView;
        KnightInput.Locked = true; KnightInput.ScriptedDir = Vector3.zero; WeepingPortal.Held = true; if (tpc) tpc.enabled = false;
        var kb = b.position - k.position; kb.y = 0f; if (kb.sqrMagnitude < 0.01f) kb = k.forward;
        b.position = new Vector3(k.position.x, b.position.y, k.position.z) + kb.normalized * 7f; kb = kb.normalized * 7f;   // he may have closed in during the first seconds: square them off
        k.rotation = Quaternion.LookRotation(kb); b.rotation = Quaternion.LookRotation(-kb);
        var dirKB = kb.normalized; var side = Vector3.Cross(Vector3.up, dirKB);
        var head = kc.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        Vector3 H() => head ? head.position : k.position + Vector3.up * 1.7f;
        var vg = new GameObject("Wrath Grade"); var sv = FindAnyObjectByType<Volume>(); if (sv) vg.layer = sv.gameObject.layer;
        var vol = vg.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 70f; vol.weight = 0f;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>(); var adj = prof.Add<ColorAdjustments>(true);
        adj.colorFilter.Override(new Color(1f, 0.8f, 0.74f)); adj.contrast.Override(18f); adj.saturation.Override(-10f);
        prof.Add<Vignette>(true).intensity.Override(0.42f); vol.profile = prof;
        bool changed = false, cried = false, voiced = false; const float T = 27.5f; Light glow = null, shaft = null; ParticleSystem embers = null;
        for (float t = 0; t < T; t += Time.deltaTime)
        {
            bars = Mathf.Clamp01(t * 1.5f) * Mathf.Clamp01((T - t) * 1.5f);
            vol.weight = Mathf.Clamp01((t - 11.5f) / 1.5f) * Mathf.Clamp01(T - t);
            var mid = (k.position + b.position) * 0.5f; shake = 0f;
            if (t < 3f)   // 1: high in the nave, slow push toward the two of them
            {   var p0 = mid - side * 5.5f + Vector3.up * 3.8f - dirKB * 3f; cam.transform.position = Vector3.Lerp(p0, p0 + (mid - p0) * 0.25f, t / 3f);
                cam.transform.LookAt(mid + Vector3.up); cam.fieldOfView = 45f; }
            else if (t < 6.5f)   // 2: slow push onto the samurai's face
            {   float u = (t - 3f) / 3.5f; cam.transform.position = H() + k.forward * Mathf.Lerp(1.6f, 0.95f, u) + side * 0.25f + Vector3.up * 0.05f;
                cam.transform.LookAt(H()); cam.fieldOfView = Mathf.Lerp(35f, 28f, u); }
            else if (t < 11.5f)   // 3: re-entry - a shaft of holy light falls on him, embers rise, close on the mask, white-out, the knight revealed feet to face
            {   if (!glow)
                {   glow = new GameObject("Holy Light").AddComponent<Light>(); glow.type = LightType.Point; glow.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>(); glow.lightUnit = UnityEngine.Rendering.LightUnit.Lumen; glow.range = 12f; glow.color = new Color(1f, 0.85f, 0.55f);
                    shaft = new GameObject("Holy Shaft").AddComponent<Light>(); shaft.type = LightType.Spot; shaft.gameObject.AddComponent<UnityEngine.Rendering.HighDefinition.HDAdditionalLightData>(); shaft.lightUnit = UnityEngine.Rendering.LightUnit.Lumen; shaft.range = 20f; shaft.spotAngle = 22f; shaft.color = new Color(1f, 0.92f, 0.75f);
                    shaft.transform.SetPositionAndRotation(k.position + Vector3.up * 9f, Quaternion.LookRotation(Vector3.down));
                    embers = new GameObject("Holy Embers").AddComponent<ParticleSystem>(); embers.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); embers.transform.position = k.position;
                    var em = embers.main; em.startLifetime = 2.2f; em.startSpeed = 0.6f; em.startSize = 0.035f; em.maxParticles = 600; em.gravityModifier = -0.12f; em.simulationSpace = ParticleSystemSimulationSpace.World;
                    var sh = embers.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 1.1f; sh.rotation = new Vector3(90f, 0f, 0f);
                    var er = embers.emission; er.rateOverTime = 160f; var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); mat.SetColor("_BaseColor", new Color(1f, 0.8f, 0.4f)); mat.SetColor("_EmissiveColor", new Color(1f, 0.75f, 0.35f) * 40f); mat.EnableKeyword("_EMISSIVE_COLOR_MAP"); mat.SetFloat("_EmissiveExposureWeight", 0f);
                    embers.GetComponent<ParticleSystemRenderer>().material = mat; embers.Play(); }
                float sw = t < 9.6f ? Mathf.Pow(Mathf.Clamp01((t - 6.5f) / 3.1f), 2f) : Mathf.Clamp01((11.5f - t) / 1.9f);
                glow.transform.position = k.position + Vector3.up * 1.2f; glow.intensity = sw * 150000f; shaft.intensity = sw * 400000f;
                if (t < 8.5f)   // slow low orbit, light gathering
                {   float u = (t - 6.5f) / 2f; cam.transform.position = k.position + Quaternion.Euler(0, Mathf.Lerp(-80f, 20f, u), 0) * k.forward * 3f + Vector3.up * 0.6f; cam.transform.LookAt(k.position + Vector3.up * 1.4f); cam.fieldOfView = 42f; }
                else if (t < 9.6f)   // extreme close on the mask as it burns with light
                {   cam.transform.position = H() + k.forward * 0.55f + Vector3.up * 0.02f; cam.transform.LookAt(H()); cam.fieldOfView = Mathf.Lerp(30f, 22f, (t - 8.5f) / 1.1f); shake = 0.012f; }
                else   // revealed: tilt from his feet up to his face as the light ebbs and embers drift down
                {   float u = Mathf.SmoothStep(0f, 1f, (t - 9.6f) / 1.9f); cam.transform.position = k.position + k.forward * 2.3f + side * 0.4f + Vector3.up * Mathf.Lerp(0.25f, 1.5f, u);
                    cam.transform.LookAt(Vector3.Lerp(k.position + Vector3.up * 0.3f, H(), u)); cam.fieldOfView = 38f; if (embers) { var er = embers.emission; er.rateOverTime = 30f; } }
                if (Mathf.Repeat(t, 0.25f) < Time.deltaTime && t < 9.6f) Haptics.Pulse(Mathf.Clamp01((t - 6.5f) / 3.1f), 0.2f, 0.08f);
                if (!changed && t >= 9.6f) { changed = true; var fm = kc.GetComponent<CharacterForm>(); if (fm) fm.SetSamurai(false); Haptics.Pulse(1f, 1f, 0.6f); Haptics.Flash(new Color(1f, 0.85f, 0.5f), 0.9f); flash = 1f; } }            else if (t < 16f)   // 4: low-angle hero shot - his fury begins only now
            {   if (glow) { Destroy(glow.gameObject); Destroy(shaft.gameObject); } if (embers) { embers.Stop(); Destroy(embers.gameObject, 3f); embers = null; }
                if (!voiced) { voiced = true; var rc = Resources.Load<AudioClip>("Voice/knight_rage");
                    if (rc) { var rg = new GameObject("Knight Rage Voice"); var rs = rg.AddComponent<AudioSource>(); rs.clip = rc; rs.spatialBlend = 0f; rs.volume = 1f; rs.priority = 0;
                        var rv = rg.AddComponent<AudioReverbFilter>(); rv.reverbPreset = AudioReverbPreset.User; rv.dryLevel = 0f; rv.room = -1400f; rv.decayTime = 1.8f; rs.Play(); Destroy(rg, rc.length + 3f); } }
                float u = (t - 11.5f) / 4.5f; cam.transform.position = k.position + k.forward * 2.6f + side * Mathf.Lerp(0.8f, -0.8f, u) + Vector3.up * 0.35f;
                cam.transform.LookAt(H() + Vector3.up * 0.1f); cam.fieldOfView = 40f; }
            else if (t < 21.5f)   // 5: over his shoulder - the Dread Knight answers with a war cry
            {   title = null; if (!cried) { cried = true; boss.CinematicSwing("WarCry"); Haptics.Pulse(0.7f, 0.9f, 0.6f); }
                cam.transform.position = H() - k.forward * 0.9f + side * 0.55f + Vector3.up * 0.1f; cam.transform.LookAt(b.position + Vector3.up * 1.6f); cam.fieldOfView = 32f; }
            else   // 6: side two-shot, slow track, title
            {   float u = (t - 21.5f) / 6f; cam.transform.position = mid + side * Mathf.Lerp(6.5f, 5.5f, u) + dirKB * Mathf.Lerp(-1f, 1f, u) + Vector3.up * 1.3f;
                cam.transform.LookAt(mid + Vector3.up * 1.2f); cam.fieldOfView = 42f; title = "Final Showdown"; sub = "The Sanctum of Light"; }
            {   var eye = k.position + Vector3.up * 1.5f; var to = cam.transform.position - eye; float best = to.magnitude;   // keep the camera inside the church: pull in front of any wall between it and him
                foreach (var hit in Physics.RaycastAll(eye, to.normalized, to.magnitude + 0.3f, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(k) && !hit.transform.IsChildOf(b) && hit.distance < best) best = hit.distance;
                if (best < to.magnitude) cam.transform.position = eye + to.normalized * Mathf.Max(0.6f, best - 0.4f); }
            if (t >= 12f && t < 16f) { who = "THE HOLY KNIGHT RETURNS"; line = "His final vengeance begins in the Sanctum of Light"; lineA = Mathf.Clamp01((t - 12f) * 1.5f) * Mathf.Clamp01((16f - t) * 2f); } else lineA = 0f;   /* lower-third, bottom of frame */
            cardA = title == null ? 0f : t < 16f ? Mathf.Clamp01((t - 12f) * 1.5f) * Mathf.Clamp01((16f - t) * 2f) : Mathf.Clamp01((t - 21.5f) * 1.5f) * Mathf.Clamp01((T - t) * 2f);            flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 1.4f);
            if (shake > 0f) cam.transform.position += Random.insideUnitSphere * shake;
            yield return null;
        }
        Destroy(vg); title = null; line = null; bars = 0f; cam.fieldOfView = fov0;
        if (tpc) { tpc.enabled = true; tpc.SetYaw(k.eulerAngles.y); }
        KnightInput.Locked = false; WeepingPortal.Held = false; boss.SetHealth(boss.maxHealth); boss.CinematicEnd(); Done = true; DarkKnightAI.HealthFloor = 0f;   // the final showdown: he is whole again
    }

    void OnGUI()
    {
        float W = Screen.width, H = Screen.height;
        if (bars > 0f) { GUI.color = Color.black; GUI.DrawTexture(new Rect(0, 0, W, H * 0.11f * bars), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(0, H - H * 0.11f * bars, W, H * 0.11f * bars), Texture2D.whiteTexture); }
        if (flash > 0f) { GUI.color = new Color(1f, 0.93f, 0.75f, flash); GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture); }
        GUI.color = Color.white;
        if (line != null && lineA > 0.01f)
        {   var n = new GUIStyle(GUI.skin.label) { font = serif, fontSize = Mathf.RoundToInt(H * 0.022f), alignment = TextAnchor.MiddleCenter }; n.normal.textColor = new Color(0.9f, 0.75f, 0.45f, lineA);
            GUI.Label(new Rect(0, H * 0.79f, W, H * 0.03f), who, n);
            var l = new GUIStyle(n) { fontSize = Mathf.RoundToInt(H * 0.034f), fontStyle = FontStyle.Italic }; l.normal.textColor = new Color(0f, 0f, 0f, 0.7f * lineA);
            GUI.Label(new Rect(2, H * 0.82f + 2, W, H * 0.05f), line, l); l.normal.textColor = new Color(1f, 0.97f, 0.92f, lineA); GUI.Label(new Rect(0, H * 0.82f, W, H * 0.05f), line, l); }
        if (title != null && cardA > 0.01f)
        {   var st = new GUIStyle(GUI.skin.label) { font = serif, fontSize = Mathf.RoundToInt(H * 0.1f), alignment = TextAnchor.MiddleCenter };
            st.normal.textColor = new Color(0f, 0f, 0f, 0.7f * cardA); GUI.Label(new Rect(4, H * 0.38f + 4, W, H * 0.14f), title, st);
            st.normal.textColor = new Color(1f, 0.95f, 0.85f, cardA); GUI.Label(new Rect(0, H * 0.38f, W, H * 0.14f), title, st);
            var s2 = new GUIStyle(st) { fontSize = Mathf.RoundToInt(H * 0.03f), fontStyle = FontStyle.Italic }; s2.normal.textColor = new Color(0.9f, 0.8f, 0.6f, cardA);
            GUI.Label(new Rect(0, H * 0.54f, W, H * 0.05f), sub, s2); }
    }
}
