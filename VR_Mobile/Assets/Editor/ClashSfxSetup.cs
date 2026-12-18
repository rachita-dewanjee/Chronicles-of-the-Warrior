using System.Linq;
using UnityEditor;
using UnityEngine;

// Puts the steel clash clips (Clang1-3, MetalRing) on the knight's KnightSfx.
public static class ClashSfxSetup
{
    public static void RunBatch()
    {
        var pp = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab"; var root = PrefabUtility.LoadPrefabContents(pp);
        var s = root.GetComponent<KnightSfx>(); if (!s) s = root.AddComponent<KnightSfx>();
        s.clangs = new[] { "Clang1", "Clang2", "Clang3", "MetalRing" }.Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/SFX/{n}.wav") ?? AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/Audio/SFX/{n}.ogg")).Where(c => c).ToArray();
        PrefabUtility.SaveAsPrefabAsset(root, pp); PrefabUtility.UnloadPrefabContents(root);
        Debug.Log($"[Clash] {s.clangs.Length} clips"); EditorApplication.Exit(0);
    }
}
