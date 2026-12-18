using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Beat-driven arrival transformation (~9 s, all timings in real seconds; game speed ramps underneath):
//  1 WHIP (0-1.2)     fast 270 deg spiral helmet -> boots, motion-blur streak, he walks out of the portal light
//  2 IGNITE (1.2-3.5) slow-mo 30%: tight on the walking boots, golden arcs crackle, ground shockwave + scorch,
//                     letterbox bars slide in, focus on the boots
//  3 RISE (3.5-4.5)   fast 360 deg corkscrew up his body, arcs climbing with it
//  4 PEAK (4.5)       gold flash fills the frame, he becomes the samurai under it; zoom punch, shake,
//                     chromatic + lens-distortion pulse, second shockwave, burst of sparks
//  5 REVEAL (4.5-7)   low heroic angle on the gold samurai in the casting pose, focus pulls to the mask,
//                     speed eases 50% -> 100%, sparks rain down
//  6 SETTLE (7-9)     bars slide out, camera eases behind him, control returns
public class TransformationArrival : MonoBehaviour
{
    public static bool Pending, Playing;   // Playing: cinematic running (enemies hold off)
    public static int Beat; public static float BeatT;
    public static int Ambush; public static float AmbushT;   // ambush sub-beats, for tools/tests
    public AnimationClip blockClip;                          // samurai's cross-guard parry in the ambush   // progress, for tools/tests
    public Material sparkMaterial, arcMaterial, scorchMaterial;
    public AnimationClip powerUpClip;
    public AudioClip whoosh, ignite, crackle, rise, boom, gong, shimmer, bell, music, voice;
    public Material dustMaterial, leafMaterial, rippleMaterial, distortionMaterial;
    public Material shatterMaterial;   // polished gold for the knight's bursting armour plates
    string subtitle; float subtitleAlpha;

    // the samurai speaks as the light clears: deep, cavernous, with an echo; subtitles fade in/out
    IEnumerator Speak()
    {
        yield return new WaitForSecondsRealtime(0.7f);
        if (voice)
        {
            var go = new GameObject("Samurai Voice"); go.transform.SetParent(transform, false);
            var v = go.AddComponent<AudioSource>(); v.clip = voice; v.spatialBlend = 0f; v.pitch = 1f; v.volume = 1f;
            var ds = go.AddComponent<AudioDistortionFilter>(); ds.distortionLevel = 0.32f;           // snarling edge on the shout
            var rv = go.AddComponent<AudioReverbFilter>(); rv.reverbPreset = AudioReverbPreset.Hallway;
            v.Play(); Destroy(go, voice.length + 3f);
        }
        subtitle = "\u300C\u5F85\u305F\u305B\u305F\u306A\uFF01 \u6211\u306F\u9084\u3063\u305F\uFF01 \u8CB4\u69D8\u3089\u5168\u54E1\u2026\u2026 \u5730\u7344\u3078\u9001\u3063\u3066\u3084\u308B\uFF01\uFF01\u300D\nMataseta na! Ware wa kaetta! Kisamara zen\u2019in\u2026 jigoku e okutte yaru!!\n\u201CKept you waiting! I have returned! I\u2019ll send every one of you\u2026 to HELL!\u201D";
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.4f) { subtitleAlpha = t; yield return null; }
        yield return new WaitForSecondsRealtime(voice ? Mathf.Max(4.2f, voice.length - 1.5f) : 4.2f);
        for (float t = 1; t > 0f; t -= Time.unscaledDeltaTime / 0.6f) { subtitleAlpha = t; yield return null; }
        subtitleAlpha = 0f;
    }

    static IEnumerator FadeOut(AudioSource s, float secs)
    {
        float v0 = s.volume; for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / secs) { s.volume = v0 * (1f - t); yield return null; }
        s.Stop();
    }

    // two small gold points burning in the helmet's eye slits
    ParticleSystem EyeGlow(Animator anim)
    {
        var ps = Sparks("Eye Glow", 0.035f, 0f, new Vector2(0.01f, 0.05f), new Vector2(0.08f, 0.16f), 0f, false);
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(0.07f, 0.005f, 0.005f);
        var m = ps.main; m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.045f);
        return ps;
    }

    // the blast hits the world: dust blown outward, leaves whirled up, ripple rings on nearby puddles
    void GroundBurst(Vector3 at, float power)
    {
        ParticleSystem P(string n, Material mat, int count, Vector2 speed, Vector2 life, Vector2 size, float gravity, float up)
        {
            var go = new GameObject(n); go.transform.position = at + Vector3.up * 0.1f;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.loop = false; m.maxParticles = 2000;
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed.x * power, speed.y * power); m.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y); m.gravityModifier = gravity; m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.4f; sh.rotation = new Vector3(90 - up, 0, 0);
            var no = ps.noise; no.enabled = true; no.strength = 0.6f; no.frequency = 0.6f;
            var rl = ps.rotationOverLifetime; rl.enabled = true; rl.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.maxParticleSize = 0.18f;                                                        // no huge hard-edged puffs right at the lens
            ps.Emit(count); Destroy(go, life.y + 1f); return ps;
        }
        // 1) heat-distortion shockwave: a ring that bends the image as it races across the ground
        if (distortionMaterial)
        {
            var go = new GameObject("Shockwave Distortion"); go.transform.position = at + Vector3.up * 0.15f;
            var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
            var m = ps.main; m.loop = false; m.startSpeed = 0f; m.startLifetime = 0.7f; m.startSize = 1f;
            var sh = ps.shape; sh.enabled = false;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(14f * power, AnimationCurve.EaseInOut(0, 0.05f, 1, 1f));
            var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
            var pr = go.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.HorizontalBillboard; pr.sharedMaterial = distortionMaterial;
            ps.Play(); Destroy(go, 1.5f);
        }
        // 2) a heavy wall of dust billowing outward low over the ground, braking and hanging in the air
        if (dustMaterial)
        {
            var dust = P("Dust Wall", dustMaterial, Mathf.RoundToInt(260 * power), new Vector2(6f, 11f), new Vector2(2.5f, 4f), new Vector2(0.6f, 1.4f), -0.01f, 0f);
            var sz = dust.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.6f, 1, 2.6f));
            var vl = dust.limitVelocityOverLifetime; vl.enabled = true; vl.limit = 0.35f; vl.dampen = 0.22f;
            var sh = dust.shape; sh.radius = 0.6f; sh.radiusThickness = 0f;
        }
        // 3) clods of earth thrown up in arcs
        if (leafMaterial) P("Debris", leafMaterial, Mathf.RoundToInt(55 * power), new Vector2(3f, 6.5f), new Vector2(1f, 1.7f), new Vector2(0.03f, 0.08f), 1.1f, 60f);
        if (!rippleMaterial) return;
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!(r.name.StartsWith("Puddle") || (r.sharedMaterial && r.sharedMaterial.name.Contains("Puddle")))) continue;
            var c = r.bounds.center; if ((c - at).magnitude > 14f) continue;
            for (int i = 0; i < 3; i++)
            {
                var go = new GameObject("Ripple"); go.transform.position = new Vector3(c.x, r.bounds.max.y + 0.01f, c.z);
                var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
                var m = ps.main; m.loop = false; m.startSpeed = 0f; m.startLifetime = 1.4f; m.startSize = 0.2f; m.startDelay = 0.1f + i * 0.25f + (c - at).magnitude / 14f;
                var shp = ps.shape; shp.enabled = false;
                var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(Mathf.Min(r.bounds.size.x, r.bounds.size.z) * 0.9f, AnimationCurve.Linear(0, 0.1f, 1, 1f));
                var em = ps.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                var pr = go.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.HorizontalBillboard; pr.sharedMaterial = rippleMaterial;
                ps.Play(); Destroy(go, 3f);
            }
        }
    }
    AudioSource sfx, loop;
    void Sfx(AudioClip c, float vol = 1f, float pitch = 1f) { if (!c) return; sfx.pitch = pitch; sfx.PlayOneShot(c, vol); }
    public float walkSpeed = 1.1f;

    float letterbox, flash; Color flashColor = new Color(1f, 0.86f, 0.55f);
    Camera cam; Vector3 shake; float shakeAmp;

    // drums stay under the boss fight at a low level, then fade once he's dead (or straight away if there is no fight)
    IEnumerator FightDrums(AudioSource m)
    {
        var foe = FindAnyObjectByType<DarkKnightAI>();
        float v0 = m.volume; for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 2.5f) { m.volume = Mathf.Lerp(v0, foe && !foe.IsDead ? 0.3f : 0f, t); yield return null; }
        while (foe && !foe.IsDead) yield return null;
        v0 = m.volume; for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 3f) { m.volume = Mathf.Lerp(v0, 0f, t); yield return null; }
        m.Stop();
    }
    static IEnumerator Mirror(AudioSource a, AudioSource b)
    {
        while (a && b) { b.volume = a.volume * 0.85f; if (!a.isPlaying) { b.Stop(); yield break; } yield return null; }
    }
    // samurai arrival: eyes burn and the mask glows ember-red until the cinematic ends, then fade
    IEnumerator FaceGlow(Transform knight, CharacterForm form)
    {
        yield return null;
        var an = form && form.SamuraiObj ? form.SamuraiObj.GetComponentInChildren<Animator>() : null; if (!an || !an.isHuman) an = knight.GetComponent<Animator>();
        var head = an ? an.GetBoneTransform(HumanBodyBones.Head) : null; if (!head) yield break;
        var root = new GameObject("Samurai Face Glow").transform; root.SetParent(head, false);
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); m.SetColor("_BaseColor", Color.black);
        var eL = an.GetBoneTransform(HumanBodyBones.LeftEye); var eR = an.GetBoneTransform(HumanBodyBones.RightEye);
        Debug.Log($"[Glow] eyes {(bool)eL}/{(bool)eR} head {head.position} root {knight.position}"); m.SetColor("_EmissiveColor", new Color(1f, 0.25f, 0.05f) * 40f); m.SetFloat("_EmissiveExposureWeight", 0f); HDMaterial.ValidateMaterial(m);
        var eyes = new Transform[2];
        for (int i = 0; i < 2; i++) { var e = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(e.GetComponent<Collider>()); e.name = "Eye Glow"; e.GetComponent<Renderer>().sharedMaterial = m; e.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; eyes[i] = e.transform; e.transform.SetParent(root, false); e.transform.localScale = new Vector3(0.03f, 0.012f, 0.012f); }
        var lt = new GameObject("Mask Glow").AddComponent<Light>(); lt.transform.SetParent(root, false); lt.type = LightType.Point; lt.color = new Color(1f, 0.12f, 0.03f); lt.range = 1.5f; lt.shadows = LightShadows.None;
        while (Playing && Beat < 5) yield return null;
        for (float w = 0; w < 0.6f; w += Dt()) yield return null;
        var f = knight.forward; var r = knight.right; var up = Vector3.up;
        root.position = head.position; root.rotation = Quaternion.LookRotation(f);
        float a = 0f; bool placed = false;
        while (Playing || a > 0.01f)
        {   a = Mathf.MoveTowards(a, Playing ? 1f : 0f, Dt() * (Playing ? 1.5f : 0.6f));
            if (!placed) { placed = true; for (int i = 0; i < 2; i++) { var eb = i == 0 ? eL : eR; eyes[i].position = eb ? eb.position + f * 0.03f : head.position + up * 0.02f + f * 0.18f + r * (i == 0 ? -0.034f : 0.034f); eyes[i].rotation = Quaternion.LookRotation(f); } }   // then they ride the head bone
            lt.transform.position = head.position - up * 0.02f + f * 0.28f;
            float fl = 0.85f + 0.15f * Mathf.PerlinNoise(Time.unscaledTime * 6f, 2f);
            m.SetColor("_EmissiveColor", new Color(1f, 0f, 0f) * 25f * a * fl); lt.intensity = 0f; lt.enabled = false;   /* eyes only, no face light */
            yield return null;
        }
        Destroy(root.gameObject);
    }
    static float Ease(float x) => x * x * (3f - 2f * x);
    static float EaseInOutCubic(float x) => x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;
    static float Dt() => Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);

    IEnumerator Start()
    {
        if (!Pending) yield break;
        Pending = false; Playing = true;
        yield return null;
        var kc = FindAnyObjectByType<KnightController>(); if (!kc) yield break;
        var knight = kc.transform; var form = knight.GetComponent<CharacterForm>(); var anim = knight.GetComponent<Animator>();
        // companions sit the cutscene out (they kept walking into shots)
        var companions = new System.Collections.Generic.List<GameObject>();
        foreach (var h in FindObjectsByType<HorseFollow>(FindObjectsSortMode.None)) companions.Add(h.gameObject);
        foreach (var w in FindObjectsByType<WolfFollow>(FindObjectsSortMode.None)) companions.Add(w.gameObject);
        foreach (var c in companions) c.SetActive(false);
        var cc = knight.GetComponent<CharacterController>();
        kc.enabled = false;
        while (ScreenFader.Busy) yield return null;                                  // start as the portal fade clears
        cam = Camera.main; var tpc = cam.GetComponent<ThirdPersonCamera>(); if (tpc) tpc.enabled = false;
        float fov0 = cam.fieldOfView;

        // cinematic post stack (runtime volume above the scene's): DOF focus pulls, motion blur, CA, lens distortion, vignette
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        var dof = prof.Add<DepthOfField>(true); dof.mode.Override(DepthOfFieldMode.Gaussian);
        var mb = prof.Add<MotionBlur>(true); var ca = prof.Add<ChromaticAberration>(true); var ld = prof.Add<LensDistortion>(true);
        var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.3f); vg.smoothness.Override(0.6f);
        var exp = prof.Add<Exposure>(true); exp.mode.Override(ExposureMode.Automatic); exp.compensation.Override(0f); exp.limitMin.Override(9f); exp.limitMax.Override(15f);
        var vol = new GameObject("Cinematic Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 100f; vol.sharedProfile = prof;
        void Focus(float d, float depth)
        {
            DofCompat.nearFocus.value = 0f; DofCompat.nearFocus.value = Mathf.Max(0.05f, d - depth);
            dof.gaussianStart.value = d + depth; dof.gaussianEnd.value = d + depth * 6f;
        }

        anim.CrossFadeInFixedTime("Locomotion", 0.25f);
        // walk into open ground, never toward a portal or through a puddle
        var puddles = new System.Collections.Generic.List<Bounds>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            if (r.name.StartsWith("Puddle") || (r.sharedMaterial && r.sharedMaterial.name.Contains("Puddle"))) puddles.Add(r.bounds);
        float best = -1000f; var bestDir = knight.forward;
        for (int i = 0; i < 24; i++)
        {
            var d = Quaternion.Euler(0, i * 15f, 0) * knight.forward;
            float clear = Physics.SphereCast(knight.position + Vector3.up, 0.6f, d, out var hit, 22f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 22f;
            clear -= Vector3.Angle(d, knight.forward) * 0.01f;
            foreach (var pt in FindObjectsByType<PortalTravel>(FindObjectsSortMode.None))
            { var toP = pt.transform.position - knight.position; toP.y = 0; if (toP.magnitude < 30f && Vector3.Angle(d, toP) < 70f) clear -= 100f; }
            // puddles have no colliders: walk the path (and where the camera circles) and avoid any puddle footprint
            for (float s = 0f; s <= 6f; s += 0.4f)
            {
                var p = knight.position + d * s;
                foreach (var b in puddles)
                {
                    var q = b.ClosestPoint(new Vector3(p.x, b.center.y, p.z)); q.y = p.y;
                    if (Vector3.Distance(q, p) < 1.2f) { clear -= 60f; s = 99f; break; }
                }
            }
            if (clear > best) { best = clear; bestDir = d; }
        }
        knight.rotation = Quaternion.LookRotation(bestDir);
        float a = Mathf.Atan2(knight.forward.x, knight.forward.z) * Mathf.Rad2Deg;

        float walk = walkSpeed;
        void Walk()
        {
            anim.SetFloat("Speed", walk > 0.05f ? 0.5f * walk / 1.7f : 0f, 0.15f, Time.deltaTime);
            cc.Move((knight.forward * walk + Vector3.down * 2f) * Time.deltaTime);   // scaled time: slows in slow-mo
        }
        void Place(float angDeg, float h, float r, float lookH, float follow)
        {
            var c = knight.position; var pos = c + Quaternion.Euler(0, angDeg, 0) * Vector3.forward * r + Vector3.up * h;
            var from = c + Vector3.up * Mathf.Max(h, 0.4f); var to = pos - from;
            if (Physics.SphereCast(from, 0.2f, to.normalized, out var hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore) && hit.transform.root != knight.root)
                pos = from + to.normalized * Mathf.Max(0.5f, hit.distance - 0.15f);
            float k = follow <= 0f ? 1f : 1f - Mathf.Exp(-follow * Dt());
            cam.transform.position = Vector3.Lerp(cam.transform.position - shake, pos, k);
            shake = Random.insideUnitSphere * shakeAmp; shakeAmp = Mathf.MoveTowards(shakeAmp, 0f, Dt() * 0.25f);
            cam.transform.position += shake;
            var look = Quaternion.LookRotation(c + Vector3.up * lookH - cam.transform.position);
            cam.transform.rotation = follow <= 0f ? look : Quaternion.Slerp(cam.transform.rotation, look, 1f - Mathf.Exp(-12f * Dt()));
            Focus(Vector3.Distance(cam.transform.position, c + Vector3.up * lookH), 0.45f);
        }

        sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.spatialBlend = 0.15f;   // mostly 2D: it's the cinematic's score
        loop = gameObject.AddComponent<AudioSource>(); loop.playOnAwake = false; loop.spatialBlend = 0.15f; loop.loop = true;
        var mus = gameObject.AddComponent<AudioSource>(); mus.playOnAwake = false; mus.spatialBlend = 0f; mus.loop = true; mus.clip = music; mus.volume = 0f;
        if (music)
        {
            mus.Play();
            // second, sample-locked copy of the taiko track: ~+6 dB louder drums (a single source caps at volume 1)
            var mus2 = gameObject.AddComponent<AudioSource>(); mus2.playOnAwake = false; mus2.spatialBlend = 0f; mus2.loop = true; mus2.clip = music; mus2.volume = 0f;
            mus2.Play(); mus2.timeSamples = mus.timeSamples;
            StartCoroutine(Mirror(mus, mus2));
        }

        // ---- 0 OMEN: he stands; eyes ignite gold, gold light pulses through the armour, small arcs crawl over it ----
        Beat = 0;
        var body = knight.GetComponentsInChildren<SkinnedMeshRenderer>(); var mpb = new MaterialPropertyBlock();
        var eyes = EyeGlow(anim);
        var inner = new GameObject("Inner Glow").AddComponent<Light>(); inner.type = LightType.Point; inner.gameObject.AddComponent<HDAdditionalLightData>();
        inner.useColorTemperature = true; inner.colorTemperature = 2400f; inner.range = 3.5f; inner.lightUnit = LightUnit.Lumen; inner.intensity = 0f;
        var crawl = new GameObject("Armour Arcs").AddComponent<GoldenArcs>(); crawl.arcMaterial = arcMaterial; crawl.sparkMaterial = sparkMaterial;
        crawl.bolts = 4; crawl.reach = 0.35f; crawl.coreRadius = 0.25f; crawl.width = 0.004f; crawl.fuzzRate = 0f;
        // frame his face from the sun's side (sun behind the camera, lighting him) but no more than 70 deg off his front
        float aOmen = a;
        var sunL = RenderSettings.sun ? RenderSettings.sun : System.Linq.Enumerable.FirstOrDefault(FindObjectsByType<Light>(FindObjectsSortMode.None), l => l.type == LightType.Directional && l.enabled);
        if (sunL)
        {
            var toSun = -sunL.transform.forward; toSun.y = 0f;
            if (toSun.sqrMagnitude > 0.01f) aOmen = a + Mathf.Clamp(Mathf.DeltaAngle(a, Mathf.Atan2(toSun.x, toSun.z) * Mathf.Rad2Deg), -70f, 70f);
        }
        Place(aOmen, 1.55f, 1.6f, 1.5f, 0f); cam.fieldOfView = 34f;
        for (float t = 0; t < 1f; t += Dt() / 1.8f)
        { BeatT = t;
            mus.volume = Mathf.Lerp(0f, 1f, t);                                      // drums up front
            float pulse = Mathf.SmoothStep(0f, 1f, t) * (0.65f + 0.35f * Mathf.Sin(t * 40f));
            inner.intensity = 1400f * pulse;                                                  // power building inside the armour
            inner.transform.position = knight.position + Vector3.up * 1.25f + knight.forward * 0.25f;
            crawl.transform.position = knight.position + Vector3.up * Mathf.Lerp(0.6f, 1.35f, Mathf.PingPong(t * 3f, 1f));
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (eyes) { eyes.transform.position = head.position + knight.forward * 0.11f + Vector3.up * 0.03f; var em = eyes.emission; em.rateOverTime = 120f * t; }
            Place(aOmen, 1.55f, Mathf.Lerp(1.6f, 1.15f, Ease(t)), 1.5f, 6f);                   // slow push-in on his face
            yield return null;
        }
        crawl.emitting = false; Destroy(crawl.gameObject, 0.3f);
        if (eyes) { var hb = anim.GetBoneTransform(HumanBodyBones.Head); eyes.transform.SetParent(hb, true); }   // eyes keep burning as he walks
        Destroy(inner.gameObject);

        // ---- 1 WHIP ----
        Beat = 1;
        Sfx(whoosh, 0.9f, 1.15f);
        Place(a, 2.0f, 1.8f, 1.65f, 0f);
        cam.fieldOfView = 46f;
        for (float t = 0; t < 1f; t += Dt() / 1.2f)
        { BeatT = t;
            float e = EaseInOutCubic(t); Walk();
            mb.intensity.value = Mathf.Sin(t * Mathf.PI) * 0.9f;                           // streak at the fastest part of the whip
            Place(a + e * 270f, Mathf.Lerp(2.0f, 0.4f, e), Mathf.Lerp(1.8f, 1.5f, e), Mathf.Lerp(1.65f, 0.25f, e), 0f);
            yield return null;
        }
        mb.intensity.value = 0f;

        // ---- 2 IGNITE (slow-mo) ----
        Beat = 2;
        Sfx(ignite, 0.9f, 0.85f); if (crackle) { loop.clip = crackle; loop.volume = 0.55f; loop.pitch = 0.8f; loop.Play(); }
        var arcs = new GameObject("Golden Arcs").AddComponent<GoldenArcs>(); arcs.arcMaterial = arcMaterial; arcs.sparkMaterial = sparkMaterial;
        var embers = Sparks("Embers", 0.35f, 60f, new Vector2(0.2f, 0.6f), new Vector2(1.2f, 2.4f), -0.15f, false);
        var glow = new GameObject("Transformation Light").AddComponent<Light>(); glow.type = LightType.Point;
        glow.gameObject.AddComponent<HDAdditionalLightData>();
        glow.useColorTemperature = true; glow.colorTemperature = 2600f; glow.range = 6f; glow.lightUnit = LightUnit.Lumen; glow.intensity = 900f;
        Shockwave(knight.position, 500); GroundBurst(knight.position, 0.32f);   // light: the camera is down at his feet
        exp.compensation.value = 1.1f;                                                    // low in the grass, next to bright arcs: lift the exposure
        var scorch = Scorch(knight.position);
        float a1 = a + 270f;
        for (float t = 0; t < 1f; t += Dt() / 2.3f)
        { BeatT = t;
            Time.timeScale = Mathf.Lerp(Time.timeScale, 0.3f, 1f - Mathf.Exp(-10f * Dt()));
            letterbox = Mathf.MoveTowards(letterbox, 1f, Dt() * 2.5f);
            Walk();
            var feet = knight.position + Vector3.up * 0.12f;
            arcs.transform.position = feet; embers.transform.position = feet; glow.transform.position = feet + Vector3.up * 0.2f;
            Place(a1 + t * 70f, 0.42f, 1.55f, 0.25f, 9f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 40f, 1f - Mathf.Exp(-4f * Dt()));
            yield return null;
        }

        // ---- 3 RISE: fast corkscrew up the body, arcs climbing ----
        Beat = 3;
        Sfx(rise, 0.8f, 1f); Sfx(whoosh, 0.7f, 1.5f);
        float a2 = a1 + 70f;
        for (float t = 0; t < 1f; t += Dt() / 1.0f)
        { BeatT = t;
            float e = EaseInOutCubic(t);
            Time.timeScale = Mathf.Lerp(0.3f, 0.45f, e);
            Walk();
            float h = Mathf.Lerp(0.42f, 1.75f, e), lookH = Mathf.Lerp(0.25f, 1.45f, e);
            arcs.transform.position = knight.position + Vector3.up * lookH; embers.transform.position = arcs.transform.position;
            glow.transform.position = arcs.transform.position + knight.forward * 0.3f;
            Place(a2 + e * 360f, h, Mathf.Lerp(1.55f, 2.0f, e), lookH, 0f);
            yield return null;
        }

        // ---- 4 PEAK: flash, swap, punch ----
        Beat = 4; BeatT = 0f;
        loop.Stop(); Sfx(boom, 1f, 0.8f); Sfx(gong, 0.8f, 0.9f);
        flash = 1f; shakeAmp = 0.07f; glow.intensity = 60000f;
        /* armour-shatter plates removed: they read as blocks on his face */   // knight's plates burst away as gold
        if (form) form.SetSamurai(true);
        StartCoroutine(FaceGlow(knight, form));
        arcs.emitting = false; Destroy(arcs.gameObject, 0.3f); var ee = embers.emission; ee.rateOverTime = 0;
        walk = 0f; anim.SetFloat("Speed", 0f);
        PlayableGraph graph = default;
        if (powerUpClip) AnimationPlayableUtilities.PlayClip(anim, powerUpClip, out graph);
        Shockwave(knight.position, 900); GroundBurst(knight.position, 1f); exp.compensation.value = 0.3f; if (eyes) Destroy(eyes.gameObject);
        var rain = Sparks("Spark Rain", 0.4f, 0f, new Vector2(2f, 6f), new Vector2(0.8f, 1.8f), 1.2f, true);
        rain.transform.position = knight.position + Vector3.up * 1.4f;
        var rr = rain.GetComponent<ParticleSystemRenderer>(); rr.velocityScale = 0.012f; rr.lengthScale = 1f;   // short glints, not long bars near the lens
        rain.Emit(700);
        cam.fieldOfView = 54f;                                                             // punch: widen, then snap back in
        float a3 = Mathf.Atan2(knight.forward.x, knight.forward.z) * Mathf.Rad2Deg + 25f; // in front of him, slightly to the side

        // ---- 4b SHATTER HOLD: near-frozen time, camera drifts round as the gold plates tumble away ----
        for (float t = 0; t < 1f; t += Dt() / 2.6f)
        { BeatT = t;
            float e = Ease(t);
            Time.timeScale = Mathf.Lerp(0.08f, 0.3f, e * e);
            flash = Mathf.MoveTowards(flash, 0f, Dt() * 1.2f);
            glow.intensity = Mathf.Lerp(glow.intensity, 8000f, 1f - Mathf.Exp(-2f * Dt()));
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 46f, 1f - Mathf.Exp(-3f * Dt()));
            Place(a3 - 55f + e * 55f, Mathf.Lerp(1.5f, 0.8f, e), Mathf.Lerp(3.4f, 2.8f, e), Mathf.Lerp(1.3f, 1.4f, e), 3f);
            yield return null;
        }

        // ---- 5 REVEAL: heroic low angle, speed eases back ----
        Beat = 5;
        Sfx(shimmer, 0.9f, 1f); Sfx(bell, 0.5f, 0.7f);
        StartCoroutine(Speak());
        for (float t = 0; t < 1f; t += Dt() / 2.5f)
        { BeatT = t;
            float e = Ease(t);
            Time.timeScale = Mathf.Lerp(0.3f, 1f, e * e);
            flash = Mathf.MoveTowards(flash, 0f, Dt() * 1.6f);
            glow.intensity = Mathf.Lerp(glow.intensity, 0f, 1f - Mathf.Exp(-3f * Dt()));
            glow.transform.position = knight.position + Vector3.up * 1.3f + knight.forward * 0.6f;
            float pulse = Mathf.Clamp01(1f - t * 2.5f);
            ca.intensity.value = pulse; ld.intensity.value = -0.35f * pulse;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 34f, 1f - Mathf.Exp(-9f * Dt()));
            Place(a3 + e * 12f, Mathf.Lerp(0.55f, 0.7f, e), Mathf.Lerp(2.7f, 2.25f, e), 1.45f, t < 0.02f ? 0f : 4f);
            if (scorch) scorch.fadeFactor = Mathf.Lerp(1f, 0.6f, e);
            yield return null;
        }
        ca.intensity.value = 0f; ld.intensity.value = 0f;

        // ---- 5b AMBUSH (~12 s): he lets the power-up settle, the Dark Knight charges from behind, he spins round at the last
        //      moment and a three-blow exchange ends in a locked clash: crash-zoom in, zoom out as time comes back ----
        var boss = FindAnyObjectByType<DarkKnightAI>();
        if (boss && !boss.IsDead)
        {
            Ambush = 1; Time.timeScale = 1f;
            float aF = Mathf.Atan2(knight.forward.x, knight.forward.z) * Mathf.Rad2Deg;
            // hold: the casting pose plays out, slow drift round his front
            for (float t = 0; t < 1f; t += Dt() / 2.6f)
            { AmbushT = t * 0.25f;
                Place(aF + 18f - t * 22f, 1.45f, 2.6f, 1.45f, 3f);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 36f, 1f - Mathf.Exp(-2f * Dt()));
                yield return null;
            }
            var back = knight.position - knight.forward * 19f;
            if (Physics.Raycast(back + Vector3.up * 20f, Vector3.down, out var gh, 40f, ~0, QueryTriggerInteraction.Ignore)) back = gh.point;
            boss.CinematicBegin(back, knight);
            Sfx(rise, 0.7f, 0.6f);
            // shot A: his face in the foreground, the black knight thundering in behind him; focus racks from him to the threat
            for (float t = 0; t < 4f; t += Dt())
            { AmbushT = 0.25f + 0.35f * Mathf.Clamp01(t / 4f);
                float d = Vector3.Distance(boss.transform.position, knight.position); if (d < 9f) break;
                var head = knight.position + Vector3.up * 1.55f;
                cam.transform.position = knight.position + knight.forward * 1.45f + knight.right * 0.45f + Vector3.up * 1.6f;
                cam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(head, boss.transform.position + Vector3.up * 1.3f, 0.3f) - cam.transform.position);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 30f, 1f - Mathf.Exp(-1.2f * Dt()));
                Focus(Mathf.Lerp(Vector3.Distance(cam.transform.position, head), Vector3.Distance(cam.transform.position, boss.transform.position), Mathf.InverseLerp(18f, 10f, d)), 0.5f);
                yield return null;
            }
            // shot B: tracking low beside the charge, ground shaking, the samurai still with his back to it
            Sfx(whoosh, 0.7f, 0.5f);
            for (float t = 0; t < 4f; t += Dt())
            { AmbushT = 0.6f + 0.4f * Mathf.Clamp01(t / 4f);
                float d = Vector3.Distance(boss.transform.position, knight.position); if (d < 5.5f) break;   // close: he launches into the air, the samurai still hasn't turned
                var dir = (knight.position - boss.transform.position).normalized; var sideB = Vector3.Cross(Vector3.up, dir);
                cam.transform.position = boss.transform.position + sideB * 2.4f - dir * 1.2f + Vector3.up * 0.7f + Random.insideUnitSphere * 0.03f;
                cam.transform.rotation = Quaternion.LookRotation(Vector3.Lerp(boss.transform.position, knight.position, 0.6f) + Vector3.up * 1.3f - cam.transform.position);
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 40f, 1f - Mathf.Exp(-3f * Dt()));
                Focus(2.5f, 1.2f);
                yield return null;
            }
            // shot C: he comes down out of the air; the samurai whips round in a single frame into an overhead guard,
            // a flash, and time freezes with the Dark Knight above him. Low-angle swirl looking up, then time returns.
            // shot C - HIS EYES: he springs up in a swirl; first-person from inside his helm, diving at the samurai's back.
            // The samurai turns and draws his sword up into a cinematic cross-guard, time slows on it, cut - no clash.
            Ambush = 2;
            if (graph.IsValid()) graph.Destroy();
            var bossAnim = boss.GetComponent<Animator>(); var bHead = bossAnim ? bossAnim.GetBoneTransform(HumanBodyBones.Head) : null;
            var guard = knight.GetComponent<GuardLookUp>(); if (!guard) guard = knight.gameObject.AddComponent<GuardLookUp>();
            { var fromK = boss.transform.position - knight.position; fromK.y = 0f; boss.CinematicLeap(knight.position + fromK.normalized * 2.4f, 1.1f, 2.2f); }
            Sfx(whoosh, 1f, 0.45f);
            float near0 = cam.nearClipPlane; cam.nearClipPlane = 0.05f;
            var bHand = bossAnim ? bossAnim.GetBoneTransform(HumanBodyBones.RightHand) : null; var hidden = new System.Collections.Generic.List<Renderer>();
            foreach (var hr in boss.GetComponentsInChildren<Renderer>()) if (hr.enabled && !(bHand && hr.transform.IsChildOf(bHand)) && !(hr is ParticleSystemRenderer)) { hr.enabled = false; hidden.Add(hr); }   // his eyes: body hidden, blade stays in view
            bool turned = false; float turnT = 0f; Quaternion kr0 = knight.rotation; AnimationClipPlayable cp = default;
            float hold = 0f;
            for (float t = 0; t < 6f; t += Dt())
            {   AmbushT = boss.LeapT * 0.6f;
                float L = boss.LeapT;
                Time.timeScale = hold > 0f ? 0.12f : L < 0.35f ? 0.7f : 0.3f;
                // first-person from the boss: eye point just in front of his helm, aimed at the samurai, rolling through the swirl
                var eye = (bHead ? bHead.position : boss.transform.position + Vector3.up * 1.7f);
                var tgt = knight.position + Vector3.up * 1.35f; var fwd = (tgt - eye).normalized;
                float roll = Mathf.Sin(Mathf.Clamp01(L / 0.7f) * Mathf.PI) * 28f * (1f - hold);
                cam.transform.position = eye + fwd * 0.35f;
                cam.transform.rotation = Quaternion.LookRotation(fwd) * Quaternion.Euler(0f, 0f, roll);
                if (turnT > 0.5f)
                {   // he has turned: the camera rushes in to his glowing face
                    var kh2 = anim.GetBoneTransform(HumanBodyBones.Head); var face = kh2 ? kh2.position + Vector3.up * 0.05f : knight.position + Vector3.up * 1.65f;
                    float z = Ease(Mathf.Clamp01((turnT - 0.5f) / 0.5f * 0.5f + hold / 1.3f * 0.5f));
                    var close = face + knight.forward * 1.2f - knight.right * 0.45f + Vector3.up * 0.22f;   // 3/4, clear of the raised guard
                    cam.transform.position = Vector3.Lerp(cam.transform.position, close, z);
                    cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(face - cam.transform.position), z);
                    cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 30f, z); Focus(Vector3.Distance(cam.transform.position, face), 1.2f);
                }
                cam.fieldOfView = Mathf.Lerp(62f, 50f, Mathf.Clamp01(L / 0.8f)); Focus(Vector3.Distance(eye, tgt), 1.2f);
                ca.intensity.value = 0.35f; ld.intensity.value = -0.1f * (1f - hold);
                // the samurai senses him: turns round and draws the sword up into guard
                if (!turned && L > 0.4f)
                {   turned = true; Sfx(whoosh, 1f, 1.3f);
                    if (blockClip) { cp = AnimationPlayableUtilities.PlayClip(anim, blockClip, out graph); cp.SetTime(0); cp.SetSpeed(1.4f); }
                }
                if (turned)
                {   turnT += Dt() / 0.45f; var toB = boss.transform.position - knight.position; toB.y = 0f;
                    knight.rotation = Quaternion.Slerp(kr0, Quaternion.LookRotation(toB), Ease(Mathf.Clamp01(turnT)));
                    guard.weight = Mathf.Clamp01(turnT);
                    if (cp.IsValid() && cp.GetTime() >= blockClip.length * 0.32f) cp.SetSpeed(0f);   // freeze at the top of the guard
                    if (hold == 0f && turnT >= 1f) { hold = 0.0001f; Sfx(ignite, 0.7f, 1.5f); Sfx(gong, 0.6f, 1.3f); flash = 0.25f; }
                }
                if (hold > 0f) { hold += Dt(); flash = Mathf.MoveTowards(flash, 0f, Dt()); if (hold > 1.3f) break; }
                yield return null;
            }
            // cut: back to normal time, he lands short of the guard, both squared up
            ca.intensity.value = 0f; ld.intensity.value = 0f; flash = 0f; cam.nearClipPlane = near0; Time.timeScale = 1f;
            foreach (var hr in hidden) if (hr) hr.enabled = true;
            for (float t = 0; t < 1.5f && boss.LeapT < 1f; t += Dt()) yield return null;
            guard.weight = 0f;
            { var toB = boss.transform.position - knight.position; toB.y = 0f; if (toB.sqrMagnitude > 0.01f) knight.rotation = Quaternion.LookRotation(toB); }
            boss.CinematicEnd(); Ambush = 5;
        }

        // ---- 6 SETTLE: bars out, camera behind him, control back ----
        Beat = 6;
        if (graph.IsValid()) graph.Destroy();
        float aBehind = Mathf.Atan2(knight.forward.x, knight.forward.z) * Mathf.Rad2Deg + 180f;
        for (float t = 0; t < 1f; t += Dt() / 2f)
        { BeatT = t;
            float e = Ease(t);
            Time.timeScale = 1f;
            letterbox = 1f - e;
            cam.fieldOfView = Mathf.Lerp(34f, fov0, e);
            Place(Mathf.LerpAngle(a3 + 12f, aBehind, e), Mathf.Lerp(0.7f, 1.9f, e), Mathf.Lerp(2.25f, 3.2f, e), Mathf.Lerp(1.45f, 1.4f, e), 5f);
            DofCompat.nearFocus.value = 0f; dof.gaussianStart.value = Mathf.Lerp(dof.gaussianStart.value, 90f, e);
            if (scorch) scorch.fadeFactor = Mathf.Lerp(0.6f, 0.25f, e);
            yield return null;
        }
        Time.timeScale = 1f; letterbox = 0f; flash = 0f;
        StartCoroutine(FightDrums(mus));
        Destroy(glow.gameObject); Destroy(vol.gameObject); Destroy(embers.gameObject, 3f); Destroy(rain.gameObject, 4f);
        if (scorch) Destroy(scorch.gameObject, 20f);
        cam.fieldOfView = fov0; if (tpc) tpc.enabled = true; kc.enabled = true; Beat = 7; Playing = false;
        // companions stay out of the fight: they come back once the Dark Knight is dead
        var foe = FindAnyObjectByType<DarkKnightAI>();
        while (foe && !foe.IsDead) yield return new WaitForSeconds(0.5f);
        if (foe) yield return new WaitForSeconds(2.5f);
        for (int i = 0; i < companions.Count; i++)   // back in, a few metres behind him
        {
            var c = companions[i]; if (!c) continue;
            var p = knight.position - knight.forward * 4f + knight.right * (i % 2 == 0 ? 2.2f : -2.2f);
            if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var gh2, 40f, ~0, QueryTriggerInteraction.Ignore)) p = gh2.point;
            c.transform.position = p; c.SetActive(true);
        }
    }

    // Golden ring of sparks racing out across the ground
    void Shockwave(Vector3 at, int count)
    {
        var ps = Sparks("Shockwave", 0.15f, 0f, new Vector2(6f, 10f), new Vector2(0.2f, 0.45f), 0.2f, true);
        ps.transform.position = at + Vector3.up * 0.05f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.rotation = new Vector3(90, 0, 0); sh.radius = 0.15f; sh.radiusThickness = 0f;
        ps.Emit(count); Destroy(ps.gameObject, 2f);
    }

    DecalProjector Scorch(Vector3 at)
    {
        if (!scorchMaterial) return null;
        var go = new GameObject("Scorch"); go.transform.SetPositionAndRotation(at + Vector3.up * 0.3f, Quaternion.Euler(90, Random.Range(0, 360f), 0));
        var d = go.AddComponent<DecalProjector>(); d.material = scorchMaterial; d.size = new Vector3(2.4f, 2.4f, 1f); d.fadeFactor = 1f;
        return d;
    }

    ParticleSystem Sparks(string n, float radius, float rate, Vector2 speed, Vector2 life, float gravity, bool streak)
    {
        var go = new GameObject(n);
        var ps = go.AddComponent<ParticleSystem>(); ps.Stop();
        var m = ps.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 4000;
        m.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y); m.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        m.startSize = streak ? new ParticleSystem.MinMaxCurve(0.006f, 0.014f) : new ParticleSystem.MinMaxCurve(0.012f, 0.025f);
        m.gravityModifier = gravity;
        var sh = ps.shape;
        if (streak) { sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius; }
        else { sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = radius; sh.rotation = new Vector3(90, 0, 0); }
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1f, 1, 0f));
        var e = ps.emission; e.rateOverTime = rate;
        var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = sparkMaterial; r.shadowCastingMode = ShadowCastingMode.Off;
        if (streak) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1.2f; }
        ps.Play(); return ps;
    }

    void OnGUI()
    {
        if (letterbox > 0.001f)
        {
            float h = Screen.height * 0.11f * Mathf.SmoothStep(0f, 1f, letterbox);
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(0, Screen.height - h, Screen.width, h), Texture2D.whiteTexture);
        }
        if (flash > 0.001f)
        {
            var c = flashColor; c.a = Mathf.Clamp01(flash * 1.15f); GUI.color = c;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        }
        if (subtitleAlpha > 0.001f && !string.IsNullOrEmpty(subtitle))
        {
            var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Screen.height * 0.028f), wordWrap = true };
            var rect = new Rect(Screen.width * 0.1f, Screen.height * 0.75f, Screen.width * 0.8f, Screen.height * 0.16f);
            GUI.color = new Color(0f, 0f, 0f, subtitleAlpha * 0.8f); GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), subtitle, st);
            GUI.color = new Color(1f, 0.92f, 0.7f, subtitleAlpha); GUI.Label(rect, subtitle, st);
        }
        GUI.color = Color.white;
    }
}
