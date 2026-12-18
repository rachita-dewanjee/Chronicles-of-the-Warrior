using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the arrival transformation to the forest scene, and a play-mode probe that runs it and grabs frames.
public static class ForestArrivalSetup
{
    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            foreach (var g in scene.GetRootGameObjects().Where(g => g.name == "Transformation Arrival").ToArray()) Object.DestroyImmediate(g);
            var ta = new GameObject("Transformation Arrival").AddComponent<TransformationArrival>();
            ta.sparkMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/FX_Spark.mat");
            ta.powerUpClip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/GreatSword/great sword power up.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
            EditorSceneManager.SaveScene(scene); Debug.Log($"[Arrival] added, clip={ta.powerUpClip.name}"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Arrival] " + e); EditorApplication.Exit(1); }
    }

    public static void WireAmbush()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
        var ta = Object.FindAnyObjectByType<TransformationArrival>();
        ta.blockClip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/GreatSword/great sword blocking.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        EditorUtility.SetDirty(ta); EditorSceneManager.SaveScene(scene); Debug.Log("[Probe] ambush wired " + ta.blockClip.name); EditorApplication.Exit(0);
    }

    public static void Probe()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
        TransformationArrival.Pending = true;
        new GameObject("Probe").AddComponent<ArrivalProbe>();
        EditorApplication.EnterPlaymode();
    }
}

public class ArrivalProbe : MonoBehaviour
{
    IEnumerator Start()
    {
        TransformationArrival.Pending = true;   // play mode reloads statics in some setups
        foreach (var (beat, at, name) in new[] { (2, 0.3f, "1"), (2, 0.6f, "2"), (3, 0.05f, "3"), (3, 0.25f, "4"), (3, 0.45f, "5"), (4, 0.9f, "6") })   // ambush sub-beats
        {
            float t0 = Time.realtimeSinceStartup;
            while ((TransformationArrival.Ambush < beat || (TransformationArrival.Ambush == beat && TransformationArrival.AmbushT < at)) && Time.realtimeSinceStartup - t0 < 60f) yield return null;
            var cam = Camera.main; var rt = new RenderTexture(1280, 720, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/arrival_{name}.png", tex.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null;
            Debug.Log($"[Probe] frame {name} at {Time.timeSinceLevelLoad:0.0}s samurai={CharacterForm.IsSamurai}");
        }
        // HUD check: name card, then the bar once it has slid in (OnGUI only shows in the Game view, so log its state)
        while (TransformationArrival.Ambush < 5) yield return null;
        var boss = FindAnyObjectByType<DarkKnightAI>();
        yield return new WaitForSecondsRealtime(3.5f);
        boss.TakeHit(120f, boss.transform.position + Vector3.up, FindAnyObjectByType<KnightController>().transform);
        var hud = GameObject.Find("Boss HUD");
        Debug.Log($"[Probe] fight live: boss state={boss.StateName} hp={boss.Health}/{boss.maxHealth} hud={(hud ? "bar alpha " + hud.transform.Find("Bar").GetComponent<CanvasGroup>().alpha.ToString("0.00") : "missing")}");
        UnityEditor.EditorApplication.Exit(0);
    }
}
