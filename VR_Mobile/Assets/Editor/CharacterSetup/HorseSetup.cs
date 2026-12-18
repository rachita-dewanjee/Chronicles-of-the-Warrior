using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Imports "Horse" by Henry S (CC BY 4.0), builds a speed-driven Animator and places it in KnightForest following the knight.
public static class HorseSetup
{
    const string Dir = "Assets/Characters/Horse";

    [MenuItem("Tools/Characters/Setup Horse Companion")]
    public static void Run()
    {
        var fbx = Directory.GetFiles(Dir, "*.fbx", SearchOption.AllDirectories)[0].Replace('\\', '/');
        var mi = (ModelImporter)AssetImporter.GetAtPath(fbx);
        mi.animationType = ModelImporterAnimationType.Generic;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.External;   // extract editable materials
        var clips = mi.defaultClipAnimations;
        foreach (var c in clips) c.loopTime = !Regex(c.name, "jump|death|die|attack|rear|lie|land|start|stop|turn");
        mi.clipAnimations = clips;
        mi.SaveAndReimport();
        var all = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
        Debug.Log("[Horse] clips: " + string.Join(", ", all.Select(c => $"{c.name}({c.averageSpeed.magnitude:0.0})")));

        // URP: point extracted materials at the URP Lit shader
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { Dir }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (m.shader.name != "Universal Render Pipeline/Lit")
            {
                var tex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                var nrm = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                m.shader = Shader.Find("Universal Render Pipeline/Lit");
                if (tex) m.SetTexture("_BaseMap", tex);
                if (nrm) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Smoothness", 0.35f);
                EditorUtility.SetDirty(m);
            }
        }

        AnimationClip Pick(params string[] keys) =>
            keys.Select(k => all.FirstOrDefault(c => c.name.ToLower().Contains(k))).FirstOrDefault(c => c);
        // This file spells idle "Ilde"; prefer the straight (not _L/_R turning) cycles
        AnimationClip Exact(string tail) => all.FirstOrDefault(c => c.name.ToLower().EndsWith("|" + tail));
        var idle = Pick("1 ilde", "ilde", "idle"); var walk = Exact("walk") ?? Pick("walk");
        var trot = Pick("trot", "canter"); var gallop = Exact("gallop") ?? Pick("gallop");
        Debug.Log($"[Horse] idle={idle?.name} walk={walk?.name} trot={trot?.name} gallop={gallop?.name}");

        var ctrlPath = Dir + "/Horse.controller";
        AssetDatabase.DeleteAsset(ctrlPath);
        var ac = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
        var tree = new BlendTree { name = "Move", blendParameter = "Speed", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
        AssetDatabase.AddObjectToAsset(tree, ac);
        if (idle) tree.AddChild(idle, 0f);
        if (walk) tree.AddChild(walk, 1.8f);
        if (trot) tree.AddChild(trot, 4f);
        if (gallop) tree.AddChild(gallop, 8f);
        var st = ac.layers[0].stateMachine.AddState("Move"); st.motion = tree;
        ac.layers[0].stateMachine.defaultState = st;

        var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightForest.unity");
        foreach (var old in Object.FindObjectsByType<HorseFollow>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(old.gameObject);
        var knight = Object.FindAnyObjectByType<KnightController>().transform;
        var horse = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx));
        horse.name = "Companion Horse";
        // Normalise size: ~2.4 m to the top of the head
        var b = new Bounds(horse.transform.position, Vector3.zero);
        foreach (var r in horse.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
        if (b.size.y > 0.01f) horse.transform.localScale *= 2.4f / b.size.y;
        horse.transform.position = knight.TransformPoint(new Vector3(-2.2f, 0f, -2.5f));
        var anim = horse.GetComponent<Animator>() ? horse.GetComponent<Animator>() : horse.AddComponent<Animator>();
        anim.runtimeAnimatorController = ac;
        horse.AddComponent<HorseFollow>().target = knight;
        EditorSceneManager.SaveScene(scene);
        File.WriteAllText(Dir + "/CREDITS.txt", "\"Horse\" by Henry S (henry_7) - https://sketchfab.com/3d-models/horse-a6f860e43e364619bccb174a1ac7d0c9 - CC BY 4.0. Imported for Unity URP.");
        AssetDatabase.SaveAssets();
        Debug.Log($"[Horse] placed, original height {b.size.y:0.00}");
    }

    static bool Regex(string s, string pattern) => System.Text.RegularExpressions.Regex.IsMatch(s.ToLower(), pattern);

    public static void RunBatch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogError("[Horse] " + e); EditorApplication.Exit(1); }
    }
}
