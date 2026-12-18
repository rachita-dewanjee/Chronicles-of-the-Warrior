using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Wires the sound effects: KnightSfx on the knight prefab (all scenes) and the transformation cinematic's sound beats.
public static class SfxSetup
{
    static AudioClip A(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/SFX/{n}") ?? AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/Shore/{n}");
    static AudioClip[] All(params string[] n) => n.Select(A).Where(c => c).ToArray();

    public static void RunBatch()
    {
        try
        {
            const string kp = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
            var root = PrefabUtility.LoadPrefabContents(kp);
            var s = root.GetComponent<KnightSfx>() ?? root.AddComponent<KnightSfx>();
            s.swings = All("Swing1.wav", "Swing2.wav", "Swing3.wav");
            s.unsheathe = All("Unsheathe1.wav", "Unsheathe2.wav");
            s.hits = All("Clang1.ogg", "Clang2.ogg", "Clang3.ogg", "Hit1.ogg", "Hit2.ogg");
            s.slams = All("Slam1.ogg", "Slam2.ogg");
            s.knightSteps = All("Chainmail1.wav", "Chainmail2.wav", "ArmorLight.wav");
            s.samuraiSteps = All("Cloth.wav", "ClothHeavy.wav", "ArmorLight.wav");
            s.waterSteps = All("sfx_step_water_l.wav", "sfx_step_water_r.wav");
            PrefabUtility.SaveAsPrefabAsset(root, kp); PrefabUtility.UnloadPrefabContents(root);

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var ta = Object.FindAnyObjectByType<TransformationArrival>();
            ta.whoosh = A("Whoosh.wav"); ta.ignite = A("Ignite.wav"); ta.crackle = A("ArcZap.wav"); ta.rise = A("Spell.wav");
            ta.boom = A("Boom.ogg"); ta.gong = A("Gong.ogg"); ta.shimmer = A("Shimmer.wav"); ta.bell = A("Bell.ogg");
            EditorUtility.SetDirty(ta); EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Sfx] knight sets: swings {s.swings.Length}, hits {s.hits.Length}, steps {s.knightSteps.Length}/{s.samuraiSteps.Length}/{s.waterSteps.Length}; cinematic clips {(ta.boom ? "ok" : "missing")}");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Sfx] " + e); EditorApplication.Exit(1); }
    }
}
