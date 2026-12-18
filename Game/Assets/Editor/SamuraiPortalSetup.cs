using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

// Gives the knight prefab its samurai form (CharacterForm) and creates the glowing spark material used by the portal cinematic.
public static class SamuraiPortalSetup
{
    public static void RunBatch()
    {
        try
        {
            var spark = new Material(Shader.Find("HDRP/Unlit")) { name = "FX_Spark" };
            spark.SetFloat("_SurfaceType", 1f); spark.SetFloat("_BlendMode", 1f); spark.SetColor("_UnlitColor", Color.black);
            spark.SetTexture("_EmissiveColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Settings/SoftDot.png"));
            spark.SetColor("_EmissiveColor", new Color(1f, 0.62f, 0.22f) * 4f); spark.SetFloat("_EmissiveExposureWeight", 0f); spark.SetFloat("_UseEmissiveIntensity", 0f);
            HDShaderUtils.ResetMaterialKeywords(spark);
            AssetDatabase.DeleteAsset("Assets/Settings/FX_Spark.mat"); AssetDatabase.CreateAsset(spark, "Assets/Settings/FX_Spark.mat");

            const string kp = "Assets/Characters/ForgottenKnight/ForgottenKnight.prefab";
            var root = PrefabUtility.LoadPrefabContents(kp);
            var f = root.GetComponent<CharacterForm>() ?? root.AddComponent<CharacterForm>();
            f.samuraiPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Characters/Samurai/Samurai.prefab");
            PrefabUtility.SaveAsPrefabAsset(root, kp); PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets(); Debug.Log("[SamPortal] knight form + spark material ready"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[SamPortal] " + e); EditorApplication.Exit(1); }
    }
}
