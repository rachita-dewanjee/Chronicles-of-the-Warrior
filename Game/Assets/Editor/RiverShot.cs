using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RiverShot
{
    public static void Run() { EditorSceneManager.OpenScene(System.Environment.GetEnvironmentVariable("SHOT_SCENE") ?? "Assets/Scenes/RiverDuel.unity"); new GameObject("Shot").AddComponent<RiverShotProbe>(); EditorApplication.EnterPlaymode(); }
}
public class RiverShotProbe : MonoBehaviour
{
    IEnumerator Start()
    {
        for (int i = 0; i < 150; i++) yield return null;
        var cam = Camera.main; var k = FindAnyObjectByType<KnightController>().transform;
        cam.GetComponent<ThirdPersonCamera>().enabled = false; 
        cam.transform.position = k.position + k.forward * 2.4f - k.right * 1.2f + Vector3.up * 1.5f; cam.transform.LookAt(k.position + Vector3.up * 1.1f);
        for (int i = 0; i < 40; i++) yield return null;
        if (System.Environment.GetEnvironmentVariable("SHOT_HAPTIC") == "1")
        {   // controller test: list pads, then a short feedback sequence
            foreach (var d in UnityEngine.InputSystem.InputSystem.devices) Debug.Log($"[Pad] device {d.name} {d.GetType().Name} iface {d.description.interfaceName} product {d.description.product}");
            Debug.Log($"[Pad] current {(UnityEngine.InputSystem.Gamepad.current != null ? UnityEngine.InputSystem.Gamepad.current.GetType().Name : "none")}");
            Haptics.Pulse(0.1f, 0.4f, 0.4f); yield return new WaitForSecondsRealtime(0.8f);
            Haptics.Pulse(1f, 0.6f, 0.5f); yield return new WaitForSecondsRealtime(0.9f);
            Haptics.Crackle(1.5f); Haptics.Flash(new Color(1f, 0.35f, 0.02f), 1.5f); yield return new WaitForSecondsRealtime(1.8f);
            Haptics.Flash(Color.red, 1f); yield return new WaitForSecondsRealtime(1.2f);
            Debug.Log($"[Pad] done");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_MOUNT") == "1")
        {   MountedCombat.delay = 1.2f; var fm = k.GetComponent<CharacterForm>(); if (fm) fm.SetSamurai(true);
            yield return new WaitForSecondsRealtime(2.5f); Grab(Camera.main, "s0"); yield return new WaitForSecondsRealtime(3f); Grab(Camera.main, "s1"); yield return new WaitForSecondsRealtime(3.5f); Grab(Camera.main, "m0");
            yield return new WaitForSecondsRealtime(2.2f); Grab(Camera.main, "m1");
            yield return new WaitForSecondsRealtime(2.1f); Grab(Camera.main, "m2");
            yield return new WaitForSecondsRealtime(2.0f); Grab(Camera.main, "m3");
            yield return new WaitForSecondsRealtime(9f); Grab(Camera.main, "m4"); { var bb = Object.FindAnyObjectByType<DarkKnightAI>(); var ba = bb.GetComponentInChildren<Animator>(); var hz0 = Object.FindAnyObjectByType<HorseFollow>(); float mn = 99f, mx = 0f; var b0 = ba.GetBoneTransform(HumanBodyBones.Hips).position;
                for (float ww = 0; ww < 6f; ww += Time.unscaledDeltaTime) { var hp = ba.GetBoneTransform(HumanBodyBones.Hips).position; float d = Vector2.Distance(new Vector2(hp.x, hp.z), new Vector2(hz0.transform.position.x, hz0.transform.position.z)); mn = Mathf.Min(mn, d); mx = Mathf.Max(mx, d); yield return null; }
                Debug.Log($"[Mount] loop dist {mn:F1}..{mx:F1} boss drift {Vector3.Distance(b0, ba.GetBoneTransform(HumanBodyBones.Hips).position):F2}"); } var rd = k.GetComponent<KnightRiding>(); Debug.Log($"[Mount] riding {(rd && rd.IsRiding)} locked {KnightInput.Locked}");

            var w = Object.FindAnyObjectByType<WolfFollow>(); var b = Object.FindAnyObjectByType<DarkKnightAI>(); var hz = Object.FindAnyObjectByType<HorseFollow>(); Debug.Log($"[Mount] scripted {DarkKnightAI.Scripted} horse-boss {Vector3.Distance(hz.transform.position, Object.FindAnyObjectByType<DarkKnightAI>().transform.position):F1}"); Debug.Log($"[Mount] wolf {(w ? Vector3.Distance(w.transform.position, b.transform.position).ToString("F1") : "none")} bossHP {b.Health:F0}");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_CHURCH") == "1")
        {   var fm = k.GetComponent<CharacterForm>(); if (fm) fm.SetSamurai(true); new GameObject("Church Wrath").AddComponent<ChurchWrath>();
            yield return new WaitForSecondsRealtime(7.5f); Grab(Camera.main, "c0"); yield return new WaitForSecondsRealtime(3f); Grab(Camera.main, "c1");
            yield return new WaitForSecondsRealtime(3f); Grab(Camera.main, "c2"); yield return new WaitForSecondsRealtime(3f); Grab(Camera.main, "c3");
            yield return new WaitForSecondsRealtime(3f); Grab(Camera.main, "c4"); Debug.Log($"[Church] samurai {CharacterForm.IsSamurai} locked {KnightInput.Locked}");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_TEMPLE") == "1")
        {   var fm = k.GetComponent<CharacterForm>(); if (fm) fm.SetSamurai(true); yield return new WaitForSeconds(4f);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && l.isActiveAndEnabled) Debug.Log($"[Lt] {l.name} {l.type} I={l.intensity:F0} unit={l.lightUnit} d={Vector3.Distance(l.transform.position, k.position):F1}");
            foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsSortMode.None)) Debug.Log($"[Vol] {v.name} w={v.weight:F2} p={v.priority}");
            Grab(Camera.main, "temple"); yield return new WaitForSeconds(1f); Grab(Camera.main, "temple"); EditorApplication.Exit(0); yield break; }
        if (System.Environment.GetEnvironmentVariable("SHOT_SKIP") == "1")
        {   yield return new WaitForSeconds(1f); var ts = Object.FindAnyObjectByType<TimeSkip>(); Debug.Log($"[Skip] ts {(bool)ts}"); if (ts) ts.fightSeconds = 0.5f;
            yield return new WaitForSecondsRealtime(6f); Grab(Camera.main, "skip0"); yield return new WaitForSecondsRealtime(3.5f); Grab(Camera.main, "skip1");
            yield return new WaitForSecondsRealtime(6f);
            var b = Object.FindAnyObjectByType<DarkKnightAI>(); Debug.Log($"[Skip] scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} boss {(bool)b} hp {(b ? b.Health : 0f)} samurai {CharacterForm.IsSamurai}");
            Grab(Camera.main, "skip2"); EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_VIEW") == "1")
        {   yield return new WaitForSeconds(2f);
            foreach (var b in Object.FindObjectsByType<DarkKnightAI>(FindObjectsSortMode.None)) foreach (var rr in b.GetComponentsInChildren<Renderer>()) rr.enabled = false;
            foreach (var rr in k.GetComponentsInChildren<Renderer>()) rr.enabled = false;
            var c = Camera.main; var tp = c.GetComponent<ThirdPersonCamera>(); if (tp) tp.enabled = false;
            Light sunL = null; foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.shadows != LightShadows.None) { sunL = l; break; }
            var dir = sunL ? -sunL.transform.forward : k.forward; dir.y = 0f; dir.Normalize();
            c.transform.position = k.position + Vector3.up * 1.7f; c.transform.rotation = Quaternion.LookRotation(dir + Vector3.up * 0.06f);
            Grab(c, "shoreview"); yield return new WaitForSeconds(1f); Grab(c, "shoreview");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_CINE") == "1")
        {   yield return new WaitForSeconds(1f); var boss = Object.FindAnyObjectByType<DarkKnightAI>(); Debug.Log($"[Cine] fx {(bool)Object.FindAnyObjectByType<CineFx>()}");
            CineFx.BossIntro(boss); yield return new WaitForSecondsRealtime(1.8f); Grab(Camera.main, "cine0"); yield return new WaitForSecondsRealtime(0.4f); Grab(Camera.main, "cine1");
            yield return new WaitForSecondsRealtime(2f);
            typeof(DarkKnightAI).GetField("<Health>k__BackingField", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(boss, boss.maxHealth * 0.45f);
            yield return new WaitForSecondsRealtime(3f); Grab(Camera.main, "cine2");
            var wa = typeof(WindAudio).GetProperty("Gust"); Debug.Log($"[Cine] gust prop {(wa != null)}");
            var t0 = Time.timeScale; CineFx.HitStop(0.1f); Debug.Log($"[Cine] hitstop scale {Time.timeScale} (was {t0})"); yield return new WaitForSecondsRealtime(0.2f); Debug.Log($"[Cine] after {Time.timeScale}");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_AMBUSH") == "1")
        {   var ta = Object.FindAnyObjectByType<TransformationArrival>(); Debug.Log($"[Amb] ta {(bool)ta} boss {(bool)Object.FindAnyObjectByType<DarkKnightAI>()}");
            TransformationArrival.Pending = true; ta.StartCoroutine("Start");
            for (float w = 0; w < 60f && TransformationArrival.Beat < 5; w += Time.unscaledDeltaTime) yield return null; yield return new WaitForSecondsRealtime(1.5f); Grab(Camera.main, "glow");
            Debug.Log($"[Amb] glow obj {(bool)GameObject.Find("Samurai Face Glow")}");
            { var gl = GameObject.Find("Samurai Face Glow"); if (gl) { var hd = gl.transform.parent; var c = Camera.main; c.transform.position = hd.position + k.forward * 0.9f + Vector3.up * 0.05f; c.transform.LookAt(hd.position + Vector3.up * 0.05f); var fv = c.fieldOfView; c.fieldOfView = 35f; Grab(c, "face"); c.fieldOfView = fv; } }
            for (float w = 0; w < 60f && TransformationArrival.Ambush < 2; w += Time.unscaledDeltaTime) yield return null;
            Debug.Log($"[Amb] reached ambush {TransformationArrival.Ambush}");
            for (float w = 0; w < 5f && Time.timeScale > 0.2f; w += Time.unscaledDeltaTime) yield return null; Grab(Camera.main, "amb0");
            for (float w = 0; w < 5f && Time.timeScale > 0.15f; w += Time.unscaledDeltaTime) yield return null; yield return new WaitForSecondsRealtime(0.7f); Grab(Camera.main, "amb1");
            yield return new WaitForSecondsRealtime(0.6f); Grab(Camera.main, "amb2");
            for (float w = 0; w < 15f && TransformationArrival.Playing; w += Time.unscaledDeltaTime) yield return null;
            yield return new WaitForSecondsRealtime(2f); { var c = Camera.main; c.transform.position = k.position + k.forward * 3.2f + k.right * 1.2f + Vector3.up * 1.3f; c.transform.LookAt(k.position + Vector3.up * 1.1f); var tp = c.GetComponent<ThirdPersonCamera>(); if (tp) tp.enabled = false; Grab(c, "after"); yield return new WaitForSecondsRealtime(0.6f); Grab(c, "after"); var an = k.GetComponent<Animator>(); var ci = an.GetCurrentAnimatorClipInfo(0); Debug.Log($"[Amb] idle clip {(ci.Length > 0 ? ci[0].clip.name : "none")} ctrl {an.runtimeAnimatorController.name} weapon {k.GetComponent<KnightController>().CurrentWeapon}"); }
            Debug.Log($"[Amb] done ambush {TransformationArrival.Ambush} playing {TransformationArrival.Playing}");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_PORTAL") == "1")
        {   yield return new WaitForSeconds(1f);
            var wp = Object.FindAnyObjectByType<WeepingPortal>(); Debug.Log($"[Portal] spawned {(bool)wp} at {(wp ? wp.transform.position : Vector3.zero)}");
            if (!wp) { EditorApplication.Exit(1); yield break; }
            var boss = Object.FindAnyObjectByType<DarkKnightAI>();
            typeof(DarkKnightAI).GetField("<Health>k__BackingField", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(boss, boss.maxHealth * 0.08f);
            yield return new WaitForSecondsRealtime(3.1f); Grab(Camera.main, "portal0"); yield return new WaitForSecondsRealtime(1.3f); Grab(Camera.main, "portal1");                                    // reveal shot
            yield return new WaitForSecondsRealtime(1.3f); Grab(Camera.main, "portal2");                                    // running toward it
            Debug.Log($"[Portal] locked {KnightInput.Locked} held {WeepingPortal.Held} dist {Vector3.Distance(k.position, wp.transform.position):F1}");
            for (float w = 0; w < 12f && KnightInput.Locked; w += Time.unscaledDeltaTime) yield return null;
            Debug.Log($"[Portal] after cutscene boss active {boss.gameObject.activeSelf} locked {KnightInput.Locked} dist {Vector3.Distance(k.position, wp.transform.position):F1}");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_SLAM") == "1")
        {   var kc = k.GetComponent<KnightController>(); var an = k.GetComponentInChildren<Animator>();
            var mi = typeof(KnightController).GetMethod("StartAttack", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            foreach (int w in new[] { 0, 1 })
            {
                kc.SendMessage("Equip", w); yield return new WaitForSeconds(0.8f);
                Debug.Log($"[Slam] weapon {w} controller {an.runtimeAnimatorController.name} hasState {an.HasState(0, Animator.StringToHash("SprintAttack"))}");
                mi.Invoke(kc, new object[] { kc.sprintAttack }); yield return new WaitForSeconds(0.35f);
                var st = an.GetCurrentAnimatorStateInfo(0); var clips = an.GetCurrentAnimatorClipInfo(0);
                Debug.Log($"[Slam] weapon {w} playing SprintAttack? {st.IsName("SprintAttack")} clip {(clips.Length > 0 ? clips[0].clip.name : "none")} len {st.length:F2}");
                yield return new WaitForSeconds(1.5f);
            }
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_CAPE") == "1")
        {   yield return new WaitForSeconds(4f);
            cam.transform.position = k.position - k.forward * 2.8f + k.right * 0.9f + Vector3.up * 1.7f; cam.transform.LookAt(k.position + Vector3.up * 1.1f); Grab(cam, "cape"); yield return new WaitForSeconds(1f); Grab(cam, "cape"); yield return new WaitForSeconds(0.5f); Grab(cam, "cape");
            cam.transform.position = k.position + k.right * 2.6f + Vector3.up * 1.3f; cam.transform.LookAt(k.position + Vector3.up * 1.0f); Grab(cam, "cape2"); yield return new WaitForSeconds(1f); Grab(cam, "cape2"); yield return new WaitForSeconds(0.5f); Grab(cam, "cape2");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_SUN") == "1")
        {   // god rays: look toward the sun through the trees
            Light sun = null; foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.type == LightType.Directional && l.name != "Lightning Light" && l.shadows != LightShadows.None) sun = l;
            var toSun = -sun.transform.forward; Debug.Log($"[Sun] euler {sun.transform.eulerAngles} elev {Mathf.Asin(toSun.y) * Mathf.Rad2Deg:F0}");
            var flat = new Vector3(toSun.x, 0f, toSun.z).normalized; cam.transform.position = new Vector3(0f, 1.7f, 0f) - flat * 8f;
            cam.transform.rotation = Quaternion.LookRotation(flat + Vector3.up * 0.25f);
            Grab(cam, "sun"); yield return new WaitForSeconds(1.5f); Grab(cam, "sun"); yield return new WaitForSeconds(0.5f); Grab(cam, "sun");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_POND") == "1")
        {   var kc0 = k.GetComponent<KnightController>();   // raindrop ripples: low look across the pond after drops have built up, plus a mace close-up
            cam.transform.position = new Vector3(-3f, 1.6f, -13f); cam.transform.LookAt(new Vector3(0f, 1.2f, -3f));
            yield return new WaitForSeconds(3f); Grab(cam, "pond"); yield return new WaitForSeconds(0.2f); Grab(cam, "pond"); { var rp = GameObject.Find("Rain Drop Rings")?.GetComponent<ParticleSystem>(); var arr = new ParticleSystem.Particle[3]; int n = rp ? rp.GetParticles(arr) : -1; { var lp = GameObject.Find("Wind Leaves")?.GetComponent<ParticleSystem>(); var la = new ParticleSystem.Particle[400]; int ln = lp ? lp.GetParticles(la) : -1; int onW = 0; float minD = 999f; for (int i = 0; i < ln; i++) { if (la[i].position.y < 0.2f) onW++; minD = Mathf.Min(minD, Vector3.Distance(la[i].position, cam.transform.position)); } Debug.Log($"[Leaves] {ln} onWater {onW} nearest {minD:0.0} first {(ln > 0 ? la[0].position.ToString() : "-")}"); }
            Debug.Log($"[Rings] count {(rp ? rp.particleCount : -1)} first {(n > 0 ? arr[0].position + " size " + arr[0].GetCurrentSize(rp) : "none")} mat {(rp ? rp.GetComponent<ParticleSystemRenderer>().sharedMaterial.shader.name : "")}"); } { var tr = Terrain.activeTerrain; var ws = Object.FindAnyObjectByType<UnityEngine.Rendering.HighDefinition.WaterSurface>(); Debug.Log($"[Pond] terrainH@0 {tr.SampleHeight(Vector3.zero) + tr.transform.position.y} knight {k.position} surf {ws.transform.position} active {ws.isActiveAndEnabled} boss {Object.FindAnyObjectByType<DarkKnightAI>()?.transform.position}"); }
            kc0.SendMessage("Equip", 1); yield return new WaitForSeconds(0.6f); cam.transform.position = k.position + k.forward * 2.2f - k.right * 1.2f + Vector3.up * 1.5f; cam.transform.LookAt(GameObject.Find("Morning Star").transform.position + GameObject.Find("Morning Star").transform.up * 0.75f);
            yield return new WaitForSeconds(0.3f); Grab(cam, "mace");
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_KICK") == "1")
        {   // kick pose check: play each armed kick and grab its strike frame
            var an = k.GetComponent<Animator>(); k.GetComponent<KnightController>().enabled = false;
            cam.transform.position = k.position + k.right * 3.2f + Vector3.up * 1.3f + k.forward * 0.8f; cam.transform.LookAt(k.position + Vector3.up * 1f + k.forward * 0.8f);
            foreach (var (st, at) in new[] { ("Kick9", 0.36f), ("Kick10", 0.45f), ("Kick11", 0.27f) })
            { an.Play(st, 0, 0f); yield return null; float len = an.GetCurrentAnimatorStateInfo(0).length; yield return new WaitForSeconds(len * at); Grab(cam, st); yield return new WaitForSeconds(0.8f); }
            EditorApplication.Exit(0); yield break;
        }
        if (System.Environment.GetEnvironmentVariable("SHOT_FIRE") == "1")
        {   // fire sword test: knight swings in the pond, grab frames mid-swing and while the trail burns
            var kc = k.GetComponent<KnightController>(); k.position += k.forward * 3f;
            cam.transform.position = k.position + k.right * 3.5f + Vector3.up * 1.6f - k.forward * 2.5f; cam.transform.LookAt(k.position + k.forward * 2f + Vector3.up * 0.8f);
            FireSword.Swing(kc, kc.sword, k); FireSwordAssets.Zap(k.position + k.forward * 1.6f + Vector3.up * 1.3f, true);
            foreach (var (when, name) in new[] { (0.05f, "fire1"), (1.1f, "fire2"), (2.2f, "fire3") })
            {
                while (Time.timeSinceLevelLoad < 0f) yield return null; float t0 = Time.time; yield return new WaitForSeconds(when - (name == "fire1" ? 0f : 0f)); Grab(cam, name); foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None)) if (ps.transform.root.name == "Blade Fire") Debug.Log($"[Shot] ps {name} {ps.name} alive {ps.particleCount} playing {ps.isPlaying} rate {ps.emission.rateOverTimeMultiplier} mat {ps.GetComponent<ParticleSystemRenderer>().sharedMaterial?.name} active {ps.gameObject.activeInHierarchy}");
            }
            EditorApplication.Exit(0); yield break;
        }
        var msg = GameObject.Find("Morning Star"); if (msg) { var rr = msg.GetComponentInChildren<MeshRenderer>(); Debug.Log($"[MS2] active {msg.activeInHierarchy} pos {msg.transform.position} up {msg.transform.up} lossy {msg.transform.lossyScale} rend {rr.enabled} b {rr.bounds}"); } else Debug.Log("[MS2] none");
        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        System.IO.File.WriteAllBytes("Logs/river.png", t.EncodeToPNG()); EditorApplication.Exit(0);
    }
    static void Grab(Camera cam, string name)
    {
        var msg = GameObject.Find("Morning Star"); if (msg) { var rr = msg.GetComponentInChildren<MeshRenderer>(); Debug.Log($"[MS2] active {msg.activeInHierarchy} pos {msg.transform.position} up {msg.transform.up} lossy {msg.transform.lossyScale} rend {rr.enabled} b {rr.bounds}"); } else Debug.Log("[MS2] none");
        var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render(); RenderTexture.active = rt;
        var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); cam.targetTexture = null; RenderTexture.active = null;
        System.IO.File.WriteAllBytes($"Logs/{name}.png", t.EncodeToPNG());
    }
}
