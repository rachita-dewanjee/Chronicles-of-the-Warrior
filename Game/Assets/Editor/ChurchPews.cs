using System.Linq; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine;
public static class ChurchPews
{
    public static void RunBatch()
    {
        var s = EditorSceneManager.OpenScene("Assets/Scenes/KnightChurch.unity");
        var seats = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.name == "Pew Seat").OrderBy(t => t.position.z).ThenBy(t => t.position.x).ToList();
        foreach (var t in seats.Take(3)) Debug.Log($"[Pew] seat {t.position} parent {(t.parent ? t.parent.name + " kids " + t.parent.childCount : "none")} gp {(t.parent && t.parent.parent ? t.parent.parent.name : "none")}");
        bool apply = System.Environment.GetEnvironmentVariable("PEW_APPLY") == "1";
        if (apply)
        {   var rows = seats.Select(x => Mathf.Round(x.position.z * 10f) / 10f).Distinct().OrderBy(z => z).ToList();
            var drop = new System.Collections.Generic.HashSet<Transform>(seats.Where(x => { int i = rows.IndexOf(Mathf.Round(x.position.z * 10f) / 10f); return i < 3 || i % 2 == 1; }));
            var parts = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(x => x.name.StartsWith("Pew")).ToList(); int gone = 0;
            foreach (var p in parts)
            {   var near = seats.OrderBy(x => new Vector2(x.position.x - p.position.x, x.position.z - p.position.z).sqrMagnitude).First();
                if (drop.Contains(near) && p != near) { Object.DestroyImmediate(p.gameObject); gone++; } }
            foreach (var d in drop) { Object.DestroyImmediate(d.gameObject); gone++; }
            Debug.Log($"[Pew] removed {drop.Count} of {seats.Count} pews ({gone} parts)");
            EditorSceneManager.SaveScene(s); }
        EditorApplication.Exit(0);
    }
}
