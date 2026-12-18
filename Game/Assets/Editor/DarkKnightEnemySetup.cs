using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Dark Knight as a boss enemy: imports the Mixamo Pro Sword & Shield pack as Humanoid clips, builds his Animator
// controller, adds AI / physics / sounds / foot IK to the prefab and places him in the ruined temple facing the player.
public static class DarkKnightEnemySetup
{
    const string Dir = "Assets/Animations/SwordShield", D = "Assets/Characters/DarkKnight";
    static readonly string[] LoopWords = { "idle", "walk", "run", "strafe" };

    static AnimationClip Clip(string file) =>
        AssetDatabase.LoadAllAssetsAtPath($"{Dir}/{file}.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));

    public static void RunBatch()
    {
        try
        {
            // ---- clips ----
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/GreatSword/X Bot.fbx").OfType<Avatar>().First();
            foreach (var path in Directory.GetFiles(Dir, "*.fbx").Select(p => p.Replace('\\', '/')))
            {
                var mi = (ModelImporter)AssetImporter.GetAtPath(path);
                mi.animationType = ModelImporterAnimationType.Human; mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; mi.sourceAvatar = avatar;
                mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = true;
                var name = Path.GetFileNameWithoutExtension(path); var low = name.ToLower();
                bool loop = (LoopWords.Any(w => low.Contains(w)) || low.Contains("block idle")) && !low.Contains("turn");
                var clips = mi.defaultClipAnimations;
                foreach (var c in clips)
                {
                    c.name = name; c.loopTime = loop; c.loopPose = loop; c.lockRootRotation = loop; c.keepOriginalOrientation = true;
                    c.lockRootHeightY = !low.Contains("jump"); c.keepOriginalPositionY = true; c.heightFromFeet = false;
                    c.lockRootPositionXZ = false; c.keepOriginalPositionXZ = true;
                }
                mi.clipAnimations = clips; mi.SaveAndReimport();
            }

            // ---- controller ----
            var cp = D + "/DarkKnight.controller"; AssetDatabase.DeleteAsset(cp);
            var ctl = AnimatorController.CreateAnimatorControllerAtPath(cp);
            ctl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            var sm = ctl.layers[0].stateMachine;
            var loco = ctl.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed"; tree.useAutomaticThresholds = false;
            tree.AddChild(Clip("sword and shield idle"), 0f); tree.AddChild(Clip("sword and shield walk"), 1f); tree.AddChild(Clip("sword and shield run"), 2f);
            sm.defaultState = loco;
            void State(string n, string clip, bool back = true, float speed = 1f)
            {
                var s = sm.AddState(n); s.motion = Clip(clip); s.speed = speed;
                if (!back) return;
                var t = s.AddTransition(loco); t.hasExitTime = true; t.exitTime = 0.95f; t.duration = 0.2f;
            }
            State("Slash1", "sword and shield slash"); State("Slash2", "sword and shield slash (2)");
            State("Heavy", "sword and shield attack"); State("Kick", "sword and shield kick");
            State("WarCry", "sword and shield power up"); State("BlockHit", "sword and shield block");
            State("Hit1", "sword and shield impact"); State("Hit2", "sword and shield impact (2)"); State("Hit3", "sword and shield impact (3)");
            State("Death", "sword and shield death", back: false);
            AssetDatabase.SaveAssets();

            // ---- prefab: AI, capsule, sounds, planted feet ----
            var pp = D + "/DarkKnight.prefab"; var root = PrefabUtility.LoadPrefabContents(pp);
            var anim = root.GetComponent<Animator>(); anim.runtimeAnimatorController = ctl; anim.applyRootMotion = true;
            var cc = root.GetComponent<CharacterController>(); if (!cc) cc = root.AddComponent<CharacterController>();
            cc.height = 2.0f; cc.radius = 0.42f; cc.center = new Vector3(0, 1.0f, 0); cc.slopeLimit = 50f; cc.stepOffset = 0.35f;
            if (!root.GetComponent<DarkKnightAI>()) root.AddComponent<DarkKnightAI>();
            var sfx = root.GetComponent<KnightSfx>(); if (!sfx) sfx = root.AddComponent<KnightSfx>();
            var src = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/ForgottenKnight/ForgottenKnight.prefab")?.GetComponent<KnightSfx>();
            if (src) EditorUtility.CopySerialized(src, sfx);
            if (!root.GetComponent<FootIK>()) root.AddComponent<FootIK>();
            PrefabUtility.SaveAsPrefabAsset(root, pp); PrefabUtility.UnloadPrefabContents(root);

            // ---- temple: 12 m ahead of the player, facing him ----
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRuinedTemple.unity");
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == "Dark Knight Boss").ToArray()) Object.DestroyImmediate(g);
            var kc = Object.FindAnyObjectByType<KnightController>();
            var boss = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(pp), scene); boss.name = "Dark Knight Boss";
            var fwd = kc.transform.forward; fwd.y = 0; fwd.Normalize();
            var pos = kc.transform.position + fwd * 8f;
            if (Physics.Raycast(pos + Vector3.up * 20f, Vector3.down, out var hit, 40f)) pos = hit.point;
            boss.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-fwd));
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"[Boss] ready at {pos} (player {kc.transform.position}), sfx={(src ? "copied" : "none")}");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Boss] " + e); EditorApplication.Exit(1); }
    }

    // Moves the boss from the temple to the forest: ~18 m from the player's spawn, in the most open direction, on the ground.
    public static void PlaceForest()
    {
        try
        {
            var t = EditorSceneManager.OpenScene("Assets/Scenes/KnightRuinedTemple.unity");
            foreach (var g in t.GetRootGameObjects().Where(g => g.name == "Dark Knight Boss").ToArray()) Object.DestroyImmediate(g);
            EditorSceneManager.SaveScene(t);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == "Dark Knight Boss").ToArray()) Object.DestroyImmediate(g);
            var kc = Object.FindAnyObjectByType<KnightController>(); var k = kc.transform.position;
            Physics.SyncTransforms();
            float Ground(Vector3 p) { var ter = Terrain.activeTerrain; return ter ? ter.SampleHeight(p) + ter.transform.position.y : k.y; }
            Vector3 best = k + kc.transform.forward * 18f; float bestClear = -1f;
            for (int i = 0; i < 24; i++)
            {
                var d = Quaternion.Euler(0, i * 15f, 0) * Vector3.forward; var p = k + d * 13f; p.y = Ground(p);
                float clear = Physics.OverlapSphere(p + Vector3.up * 1.2f, 3.5f, ~0, QueryTriggerInteraction.Ignore).Length == 0 ? 1f : 0f;
                clear += Physics.Raycast(k + Vector3.up * 1.5f, (p - k).normalized, 13f, ~0, QueryTriggerInteraction.Ignore) ? 0f : 1f;   // line of sight
                clear -= Mathf.Abs(p.y - k.y) * 0.1f;
                if (clear > bestClear) { bestClear = clear; best = p; }
            }
            var boss = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(D + "/DarkKnight.prefab"), scene); boss.name = "Dark Knight Boss";
            var face = k - best; face.y = 0;
            boss.transform.SetPositionAndRotation(best + Vector3.up * 0.05f, Quaternion.LookRotation(face));
            EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            Debug.Log($"[Boss] forest at {best} clear={bestClear:0.0} player {k}"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Boss] " + e); EditorApplication.Exit(1); }
    }

    public static void ProbeForest()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
        new GameObject("Probe").AddComponent<BossProbe>();
        EditorApplication.EnterPlaymode();
    }

    public static void Probe()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightRuinedTemple.unity");
        new GameObject("Probe").AddComponent<BossProbe>();
        EditorApplication.EnterPlaymode();
    }
}

// Lets the boss come to the idle player, logs his states, lands a few player hits (block / poise / rage), kills him.
public class BossProbe : MonoBehaviour
{
    IEnumerator Start()
    {
        var ai = FindAnyObjectByType<DarkKnightAI>(); var kc = FindAnyObjectByType<KnightController>();
        float t0 = Time.time; int shot = 0; string last = "";
        void Shot()
        {
            var cam = Camera.main; var rt = new RenderTexture(1280, 720, 24);
            var p0 = cam.transform.position; var r0 = cam.transform.rotation;
            var mid = (ai.transform.position + kc.transform.position) / 2f + Vector3.up * 1.1f; var side = Vector3.Cross(Vector3.up, ai.transform.position - kc.transform.position).normalized;
            cam.transform.position = mid + side * Mathf.Max(4f, Vector3.Distance(ai.transform.position, kc.transform.position) * 0.7f) + Vector3.up * 0.4f; cam.transform.LookAt(mid);
            cam.targetTexture = rt; cam.Render(); cam.transform.SetPositionAndRotation(p0, r0);
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/boss_{shot++}.png", tex.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null;
        }
        float[] shotsAt = { 2.0f, 5.0f, 8.0f, 10.5f };
        int si = 0; bool hitsDone = false;
        while (Time.time - t0 < 18f)
        {
            float t = Time.time - t0;
            if (ai.StateName != last) { last = ai.StateName; Debug.Log($"[BossProbe] {t:0.0}s state={last} dist={Vector3.Distance(ai.transform.position, kc.transform.position):0.0} playerHP={kc.Health:0} bossHP={ai.Health:0}"); }
            if (si < shotsAt.Length && t > shotsAt[si])
            {
                Shot(); si++;
                var an = ai.GetComponent<Animator>(); var r = ai.GetComponentInChildren<SkinnedMeshRenderer>(); var cc = ai.GetComponent<CharacterController>();
                Debug.Log($"[BossProbe] rdiag vis={r.isVisible} off={r.forceRenderingOff} layer={r.gameObject.layer} mask={Camera.main.cullingMask} shader={r.sharedMaterial?.shader.name} mats={r.sharedMaterials.Length} mesh={r.sharedMesh?.name}/{r.sharedMesh?.vertexCount} sub={r.sharedMesh?.subMeshCount} scale={ai.transform.lossyScale} rlayer={r.renderingLayerMask}");
                Debug.Log($"[BossProbe] diag pos={ai.transform.position} active={ai.gameObject.activeInHierarchy} anim={an.enabled}/{an.isHuman}/{an.GetFloat("Speed"):0.00} ctl={an.runtimeAnimatorController?.name} rend={r?.enabled}/{r?.bounds} cc={cc.enabled}/{cc.isGrounded} cam={Camera.main.transform.position}/{Camera.main.transform.forward}");
            }
            if (!hitsDone && t > 11f)
            {
                hitsDone = true;
                for (int i = 0; i < 6; i++) { bool landed = ai.TakeHit(70f, ai.transform.position + Vector3.up, kc.transform); Debug.Log($"[BossProbe] player hit {i}: landed={landed} state={ai.StateName} hp={ai.Health:0}"); yield return new WaitForSeconds(0.35f); }
                yield return new WaitForSeconds(0.8f); Shot();
                ai.TakeHit(5000f, ai.transform.position + Vector3.up, null); Debug.Log($"[BossProbe] killed dead={ai.IsDead}");
                yield return new WaitForSeconds(2.2f); Shot();
            }
            yield return null;
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
