using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Instanced terrain details are silently skipped unless their materials have GPU instancing enabled.
public static class TerrainDetailFix
{
    public static void RunBatch()
    {
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
            var t = Object.FindAnyObjectByType<Terrain>();
            int fixedCount = 0;
            // Unity 6 terrains default to coverage scatter mode (0-255 per cell); the builder painted counts of 1-3
            var td = t.terrainData; int dr = td.detailResolution;
            for (int k = 0; k < td.detailPrototypes.Length; k++)
            {
                var layer = td.GetDetailLayer(0, 0, dr, dr, k);
                for (int y = 0; y < dr; y++) for (int x = 0; x < dr; x++) if (layer[y, x] > 0 && layer[y, x] < 10) layer[y, x] = Mathf.Min(255, layer[y, x] * 80);
                td.SetDetailLayer(0, 0, k, layer);
            }
            EditorUtility.SetDirty(td);
            foreach (var d in t.terrainData.detailPrototypes)
                if (d.prototype)
                    foreach (var r in d.prototype.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials)
                            if (m && !m.enableInstancing) { m.enableInstancing = true; EditorUtility.SetDirty(m); fixedCount++; }
            foreach (var tp in t.terrainData.treePrototypes)
                if (tp.prefab) foreach (var r in tp.prefab.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials)
                    if (m && !m.enableInstancing) { m.enableInstancing = true; EditorUtility.SetDirty(m); fixedCount++; }
            Debug.Log($"[TerrainFix] instancing enabled on {fixedCount} materials; layers={t.terrainData.terrainLayers.Length}, nullLayers={System.Array.FindAll(t.terrainData.terrainLayers, l => !l).Length}, terrainMat={(t.materialTemplate ? t.materialTemplate.shader.name : "default")}");
            AssetDatabase.SaveAssets(); EditorSceneManager.SaveScene(scene);
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[TerrainFix] " + e); EditorApplication.Exit(1); }
    }
}
