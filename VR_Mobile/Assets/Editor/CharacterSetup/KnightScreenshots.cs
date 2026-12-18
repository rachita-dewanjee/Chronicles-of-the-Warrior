using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Renders gameplay-style stills of the knight in the combat test scene (poses sampled from the clips).
// Menu: Tools/Characters/Render Knight Screenshots. Batch: -executeMethod KnightScreenshots.RunBatch
public static class KnightScreenshots
{
    [MenuItem("Tools/Characters/Render Knight Screenshots")]
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightCombatTest.unity");
        var knight = Object.FindFirstObjectByType<KnightController>().gameObject;
        var animator = knight.GetComponent<Animator>();
        var cam = Camera.main;
        Object.DestroyImmediate(cam.GetComponent<ThirdPersonCamera>());
        var sun = Object.FindFirstObjectByType<Light>();
        sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(40, -30, 0);
        var dummy = GameObject.Find("Training Dummy 2").transform;

        var shots = new (string clip, float t, Vector3 camPos, Vector3 look, float yaw)[]
        {
            ("great sword idle", 0.3f,  new Vector3(1.6f, 1.9f, -3.2f), new Vector3(0, 1.2f, 0), 0f),
            ("great sword slash", 0.42f, new Vector3(-2.6f, 1.8f, 0.6f), new Vector3(0, 1.1f, 2.0f), 0f),
            ("great sword high spin attack", 0.5f, new Vector3(2.8f, 1.5f, 0.2f), new Vector3(0, 1.3f, 1.5f), 0f),
            ("great sword blocking", 0.5f, new Vector3(0.9f, 1.7f, 3.0f), new Vector3(0, 1.2f, 0), 0f),
            ("great sword run", 0.3f, new Vector3(0.6f, 2.0f, -3.6f), new Vector3(0, 1.1f, 0.5f), 0f),
            ("great sword slide attack", 0.4f, new Vector3(-3.0f, 1.4f, 1.0f), new Vector3(0, 0.9f, 2.0f), 0f),
        };
        const int W = 960, H = 540;
        var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
        cam.targetTexture = rt; cam.fieldOfView = 50f;
        var sheet = new Texture2D(W * 2, H * 3, TextureFormat.RGB24, false);

        // Knight stands 2.2 m from the middle dummy, facing it
        knight.transform.SetPositionAndRotation(dummy.position + Vector3.back * 2.2f - Vector3.up * dummy.position.y, Quaternion.identity);
        var basePos = knight.transform.position;

        for (int i = 0; i < shots.Length; i++)
        {
            var s = shots[i];
            var clip = AssetDatabase.LoadAllAssetsAtPath($"Assets/Animations/GreatSword/{s.clip}.fbx")
                .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            knight.transform.SetPositionAndRotation(basePos, Quaternion.Euler(0, s.yaw, 0));
            var graph = PlayableGraph.Create();
            var output = AnimationPlayableOutput.Create(graph, "out", animator);
            var play = AnimationClipPlayable.Create(graph, clip);
            play.SetApplyFootIK(true);
            output.SetSourcePlayable(play);
            graph.Evaluate(0f);                       // first evaluation initialises the stream
            play.SetTime(clip.length * s.t);
            graph.Evaluate(0f);
            knight.transform.SetPositionAndRotation(basePos, Quaternion.Euler(0, s.yaw, 0));

            var baked = new System.Collections.Generic.List<GameObject>();
            foreach (var smr in knight.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var m = new Mesh(); smr.BakeMesh(m, true);
                var go = new GameObject("baked");
                go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                smr.enabled = false; baked.Add(go);
            }
            cam.transform.position = basePos + s.camPos;
            cam.transform.LookAt(basePos + s.look);
            cam.Render();
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, W, H), (i % 2) * W, (2 - i / 2) * H);
            foreach (var go in baked) Object.DestroyImmediate(go);
            foreach (var smr in knight.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.enabled = true;
            graph.Destroy();
        }
        sheet.Apply(); RenderTexture.active = null;
        var outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Renders"));
        File.WriteAllBytes(Path.Combine(outDir, "knight_gameplay.jpg"), sheet.EncodeToJPG(88));
        Debug.Log("[Shots] written");
    }

    // Locomotion check through the real Animator Controller (base legs + UpperBody guard layer).
    // Note: OnAnimatorIK only runs in Play mode, so the left-hand grip IK is not visible here.
    public static void RunLocomotionBatch()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/KnightCombatTest.unity");
            var knight = Object.FindAnyObjectByType<KnightController>().gameObject;
            var animator = knight.GetComponent<Animator>();
            animator.applyRootMotion = false;
            var cam = Camera.main;
            Object.DestroyImmediate(cam.GetComponent<ThirdPersonCamera>());
            const int W = 640, H = 720;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.fieldOfView = 40f;
            var sheet = new Texture2D(W * 3, H, TextureFormat.RGB24, false);
            var shots = new (float speed, float t, Vector3 camPos)[]
            {
                (0.5f, 0.4f, new Vector3(2.6f, 1.5f, 1.2f)), (0.5f, 0.9f, new Vector3(-2.2f, 1.5f, 2.0f)), (1f, 0.6f, new Vector3(2.8f, 1.4f, 0.4f)),
            };
            for (int i = 0; i < shots.Length; i++)
            {
                animator.Rebind();
                animator.SetFloat("Speed", shots[i].speed);
                animator.SetLayerWeight(1, 1f);
                for (int f = 0; f < Mathf.RoundToInt(shots[i].t * 30f) + 30; f++) animator.Update(1f / 30f);
                knight.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var baked = new System.Collections.Generic.List<GameObject>();
                foreach (var smr in knight.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var m = new Mesh(); smr.BakeMesh(m, true);
                    var go = new GameObject("baked");
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    smr.enabled = false; baked.Add(go);
                }
                cam.transform.position = shots[i].camPos; cam.transform.LookAt(new Vector3(0, 1.0f, 0));
                cam.Render(); RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, W, H), i * W, 0);
                foreach (var go in baked) Object.DestroyImmediate(go);
                foreach (var smr in knight.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.enabled = true;
            }
            sheet.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "../Renders/knight_locomotion.jpg")), sheet.EncodeToJPG(88));
            Debug.Log("[Shots] locomotion written");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Shots] " + e); EditorApplication.Exit(1); }
    }

    // Contact sheet of candidate stance clips with the runtime grip flip applied, to choose the upper-body guard
    public static void RunStanceBatch()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/Scenes/KnightCombatTest.unity");
            var kc = Object.FindAnyObjectByType<KnightController>();
            var knight = kc.gameObject; var animator = knight.GetComponent<Animator>();
            typeof(KnightController).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(kc, null);
            var cam = Camera.main; Object.DestroyImmediate(cam.GetComponent<ThirdPersonCamera>());
            string[] clips = { "great sword idle", "great sword idle (2)", "great sword idle (3)", "great sword idle (4)", "great sword idle (5)",
                               "great sword blocking (3)", "great sword strafe", "great sword crouching" };
            const int W = 420, H = 520;
            var rt = new RenderTexture(W, H, 24) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.fieldOfView = 40f;
            var sheet = new Texture2D(W * 4, H * 2, TextureFormat.RGB24, false);
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath($"Assets/Animations/GreatSword/{clips[i]}.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
                var graph = PlayableGraph.Create();
                var output = AnimationPlayableOutput.Create(graph, "out", animator);
                var play = AnimationClipPlayable.Create(graph, clip);
                output.SetSourcePlayable(play);
                graph.Evaluate(0f); play.SetTime(clip.length * 0.3f); graph.Evaluate(0f);
                knight.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var baked = new System.Collections.Generic.List<GameObject>();
                foreach (var smr in knight.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    var m = new Mesh(); smr.BakeMesh(m, true);
                    var go = new GameObject("baked");
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    smr.enabled = false; baked.Add(go);
                }
                cam.transform.position = new Vector3(2.2f, 1.5f, 2.6f); cam.transform.LookAt(new Vector3(0, 1.1f, 0));
                cam.Render(); RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, W, H), (i % 4) * W, (1 - i / 4) * H);
                foreach (var go in baked) Object.DestroyImmediate(go);
                foreach (var smr in knight.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.enabled = true;
                graph.Destroy();
            }
            sheet.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "../Renders/knight_stances.jpg")), sheet.EncodeToJPG(85));
            Debug.Log("[Shots] stances written");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Shots] " + e); EditorApplication.Exit(1); }
    }

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[Shots] " + e); EditorApplication.Exit(1); }
    }
}
