using System.Collections;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Adds the "Swagger" state (Mixamo "Being Cocky": leaned-back, laid-back stance) to the knight controller for the T taunt,
// plus a play-mode probe that equips the staff, runs the taunt and grabs frames.
public static class SwaggerTauntSetup
{
    public static void RunBatch()
    {
        var ctl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
        var sm = ctl.layers[0].stateMachine;
        var clip = AssetDatabase.LoadAllAssetsAtPath("Assets/Animations/Locomotion/Being Cocky.fbx").OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));
        var st = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Swagger") ?? sm.AddState("Swagger", new Vector3(600, -60, 0));
        st.motion = clip; st.writeDefaultValues = true;
        EditorUtility.SetDirty(ctl);
        // spin sparks: golden electric arcs on both staff ends
        var kp = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab"; var root = PrefabUtility.LoadPrefabContents(kp);
        var kc = root.GetComponent<KnightController>();
        kc.sparkArcMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/FX_Arc.mat"); kc.sparkMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/FX_Spark.mat");
        kc.spinDistortionMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Settings/FX_Distortion.mat");
        PrefabUtility.SaveAsPrefabAsset(root, kp); PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Swagger] state added ({clip.length:0.0}s)"); EditorApplication.Exit(0);
    }

    public static void Probe()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightSunsetShore.unity");
        new GameObject("Probe").AddComponent<SwaggerProbe>();
        EditorApplication.EnterPlaymode();
    }
}

public class SwaggerProbe : MonoBehaviour
{
    IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        var kc = FindAnyObjectByType<KnightController>(); var T = typeof(KnightController); var F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
        T.GetMethod("Equip", F).Invoke(kc, new object[] { 1 });
        var cam = Camera.main; int i = 0;
        foreach (var at in new[] { 2.2f, 7.7f, 0.5f })   // rest, then the automatic idle twirl (5-8 s into the rest)
        {
            yield return new WaitForSeconds(at);
            var p0 = cam.transform.position; var r0 = cam.transform.rotation;
            cam.transform.position = kc.transform.position + kc.transform.forward * 2.6f + kc.transform.right * 0.8f + Vector3.up * 1.5f; cam.transform.LookAt(kc.transform.position + Vector3.up * 1.2f);
            var rt = new RenderTexture(640, 640, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(640, 640, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 640, 640), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/swagger_{i++}.png", tex.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null;
            cam.transform.SetPositionAndRotation(p0, r0);
            Debug.Log($"[Swagger] shot {i} taunting={kc.Taunting} spin={kc.IsSpinning}");
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
