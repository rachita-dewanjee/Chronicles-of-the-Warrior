using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

public static class ForestLookInspect
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
        foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
        {
            Debug.Log($"[Look] volume '{v.name}' global={v.isGlobal} prio={v.priority} weight={v.weight} profile={AssetDatabase.GetAssetPath(v.sharedProfile)} comps={v.sharedProfile?.components.Count}");
            if (v.sharedProfile) foreach (var c in v.sharedProfile.components)
            {
                var ps = c.parameters.Where(p => p.overrideState).Select(p => p.ToString()).ToArray();
                Debug.Log($"[Look]   {c.GetType().Name} active={c.active}: " + string.Join("; ", c.GetType().GetFields().Where(f => typeof(VolumeParameter).IsAssignableFrom(f.FieldType) && ((VolumeParameter)f.GetValue(c)).overrideState).Select(f => f.Name + "=" + ((VolumeParameter)f.GetValue(c)).GetType().GetProperty("value")?.GetValue(f.GetValue(c)))));
            }
        }
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.type == LightType.Directional))
        {
            var hd = l.GetComponent<HDAdditionalLightData>();
            Debug.Log($"[Look] sun '{l.name}' int={l.intensity} {l.lightUnit} useTemp={l.useColorTemperature} K={l.colorTemperature} color={l.color} volDimmer={(hd ? hd.volumetricDimmer : -1)} rot={l.transform.eulerAngles}");
        }
        EditorApplication.Exit(0);
    }
}
