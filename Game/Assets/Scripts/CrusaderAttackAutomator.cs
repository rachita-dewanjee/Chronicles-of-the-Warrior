#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;

public class CrusaderAttackAutomator : EditorWindow
{
    [MenuItem("Tools/Auto-Setup All Attacks")]
    public static void AutoSetupAttacks()
    {
        GameObject crusader = GameObject.Find("Crusader tank_prefab");
        if (crusader == null) crusader = Selection.activeGameObject;

        if (crusader == null)
        {
            EditorUtility.DisplayDialog("Setup Error", "Please click on your 'Crusader tank_prefab' in the hierarchy first!", "OK");
            return;
        }

        Animator animator = crusader.GetComponent<Animator>();
        if (animator == null) animator = crusader.AddComponent<Animator>();

        string path = "Assets/CrusaderAutomatedController.controller";
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine rootStateMachine = controller.layers[0].stateMachine;

        // FIXED ACTION: All attack search strings corrected to one 't' to match your files perfectly
        AnimationClip idleClip = FindAnimationAsset("crusadershield@idle1");
        AnimationClip runClip = FindAnimationAsset("crusadershield@walk");
        AnimationClip attack1Clip = FindAnimationAsset("crusadershield@atack1"); 
        AnimationClip attack2Clip = FindAnimationAsset("crusadershield@atack2"); // Spelled with one 't'
        AnimationClip attack3Clip = FindAnimationAsset("crusadershield@atack3"); // Spelled with one 't'

        if (idleClip == null || runClip == null || attack1Clip == null || attack2Clip == null || attack3Clip == null)
        {
            Debug.LogError($"[Finder] Idle: {idleClip}, Walk: {runClip}, Atack1: {attack1Clip}, Atack2: {attack2Clip}, Atack3: {attack3Clip}");
            EditorUtility.DisplayDialog("Asset Error", "Could not find all attack files inside your animation folder. Check console log!", "OK");
            return;
        }

        SetClipLoopProperties(idleClip, true);
        SetClipLoopProperties(runClip, true);
        SetClipLoopProperties(attack1Clip, false);
        SetClipLoopProperties(attack2Clip, false);
        SetClipLoopProperties(attack3Clip, false);

        AnimatorState idleState = rootStateMachine.AddState("Idle", new Vector3(200, 0, 0));
        idleState.motion = idleClip;

        AnimatorState runState = rootStateMachine.AddState("Walk", new Vector3(200, 75, 0));
        runState.motion = runClip;

        AnimatorState a1State = rootStateMachine.AddState("Attack", new Vector3(200, 150, 0));
        a1State.motion = attack1Clip;

        AnimatorState a2State = rootStateMachine.AddState("attack2", new Vector3(200, 225, 0));
        a2State.motion = attack2Clip;

        AnimatorState a3State = rootStateMachine.AddState("attack3", new Vector3(200, 300, 0));
        a3State.motion = attack3Clip;

        animator.runtimeAnimatorController = controller;
        EditorUtility.DisplayDialog("Success!", "All 3 attacks have been linked to your animator system automatically!", "Awesome");
    }

    private static void SetClipLoopProperties(AnimationClip clip, bool shouldLoop)
    {
        SerializedObject serializedClip = new SerializedObject(clip);
        SerializedProperty settings = serializedClip.FindProperty("m_AnimationClipSettings");
        if (settings != null)
        {
            settings.FindPropertyRelative("m_LoopTime").boolValue = shouldLoop;
            serializedClip.ApplyModifiedProperties();
        }
    }

    private static AnimationClip FindAnimationAsset(string filename)
    {
        string[] guids = AssetDatabase.FindAssets(filename);
        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            if (assetPath.EndsWith(".fbx"))
            {
                Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
                foreach (Object subAsset in subAssets)
                {
                    if (subAsset is AnimationClip && !subAsset.name.StartsWith("__")) return (AnimationClip)subAsset;
                }
            }
        }
        return null;
    }
}

#endif
