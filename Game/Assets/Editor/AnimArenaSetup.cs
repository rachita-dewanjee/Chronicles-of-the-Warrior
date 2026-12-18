using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

// Plain animation test arena: flat grey ground, neutral daylight, the player knight (K toggles samurai form) and a
// dormant Dark Knight to swing at. Menu: Tools/Anim Arena, or batch -executeMethod AnimArenaSetup.RunBatch.
public static class AnimArenaSetup
{
    [MenuItem("Tools/Anim Arena")] public static void Build() => Make();
    public static void RunBatch() { Make(); EditorApplication.Exit(0); }

    static void Make()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Ground"; ground.transform.localScale = new Vector3(16, 1, 16);
        var gm = new Material(Shader.Find("HDRP/Lit")); gm.SetColor("_BaseColor", new Color(0.42f, 0.42f, 0.44f)); gm.SetFloat("_Smoothness", 0.25f);
        AssetDatabase.DeleteAsset("Assets/Settings/AnimArena_Ground.mat"); AssetDatabase.CreateAsset(gm, "Assets/Settings/AnimArena_Ground.mat"); ground.GetComponent<Renderer>().sharedMaterial = gm;

        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.gameObject.AddComponent<HDAdditionalLightData>();
        sun.transform.rotation = Quaternion.Euler(45, 30, 0); sun.lightUnit = LightUnit.Lux; sun.intensity = 20000; sun.shadows = LightShadows.Soft;
        var prof = ScriptableObject.CreateInstance<VolumeProfile>();
        prof.Add<VisualEnvironment>(true).skyType.Override((int)SkyType.PhysicallyBased); prof.Add<PhysicallyBasedSky>(true);
        var ex = prof.Add<Exposure>(true); ex.mode.Override(ExposureMode.Fixed); ex.fixedExposure.Override(12.5f);
        prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
        AssetDatabase.DeleteAsset("Assets/Settings/AnimArena_Volume.asset"); AssetDatabase.CreateAsset(prof, "Assets/Settings/AnimArena_Volume.asset");
        foreach (var c in prof.components) AssetDatabase.AddObjectToAsset(c, prof);
        var vol = new GameObject("Volume").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;

        var knight = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/ForgottenKnight/ForgottenKnight.prefab"), scene);
        knight.transform.position = Vector3.zero;
        knight.AddComponent<FormToggleKey>();
        var boss = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/DarkKnight/DarkKnight.prefab"), scene);
        boss.transform.SetPositionAndRotation(new Vector3(0, 0, 9f), Quaternion.Euler(0, 180, 0));

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" }; var cam = camGo.AddComponent<Camera>(); camGo.AddComponent<HDAdditionalCameraData>(); camGo.AddComponent<AudioListener>();
        cam.fieldOfView = 50f; var tpc = camGo.AddComponent<ThirdPersonCamera>(); tpc.target = knight.transform; tpc.input = knight.GetComponent<KnightInput>();
        camGo.transform.position = new Vector3(0, 2, -4);
        EditorSceneManager.SaveScene(scene, "Assets/Scenes/AnimArena.unity");
        Debug.Log("[Arena] built Assets/Scenes/AnimArena.unity");
    }
}
