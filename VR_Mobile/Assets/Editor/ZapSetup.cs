using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Wires Vefects Zap VFX (lightning + SFX) onto the knight in the fight scenes: knight = yellow, samurai = blue.
public static class ZapSetup
{
    public static void RunBatch()
    {
        const string Z = "Assets/Vefects/Zap VFX HDRP/";
        var yellow = AssetDatabase.LoadAssetAtPath<GameObject>(Z + "VFX/Zap/Particles/VFX_Zap_03_Yellow.prefab");
        var blue = AssetDatabase.LoadAssetAtPath<GameObject>(Z + "VFX/Zap/Particles/VFX_Zap_02_Blue.prefab");
        AudioClip[] Clips(string k) => AssetDatabase.FindAssets("SFX_Vefects_Zap_" + k + " t:AudioClip", new[] { Z + "Audio" }).Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<AudioClip>).ToArray();
        var small = Clips("Small").Concat(Clips("Medium")).ToArray(); var big = Clips("Big");
        foreach (var sp in new[] { "Assets/Scenes/PondGlade.unity", "Assets/Scenes/KnightRealForest.unity", "Assets/Scenes/KnightSunsetShore.unity", "Assets/Scenes/AnimArena.unity" })
        {
            if (!System.IO.File.Exists(sp)) continue;
            var scene = EditorSceneManager.OpenScene(sp); var k = Object.FindAnyObjectByType<KnightController>(); if (!k) continue;
            var fa = k.GetComponent<FireSwordAssets>(); if (!fa) fa = k.gameObject.AddComponent<FireSwordAssets>();
            fa.zapKnight = yellow; fa.zapSamurai = blue; fa.zapSmall = small; fa.zapBig = big;
            EditorSceneManager.SaveScene(scene); Debug.Log($"[Zap] {sp} small {small.Length} big {big.Length} vfx {(bool)yellow}");
        }
        EditorApplication.Exit(0);
    }
}
