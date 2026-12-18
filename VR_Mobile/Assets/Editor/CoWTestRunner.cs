// Editor helper: when "<project>/../_playtest/play.txt" appears, open PondGlade and press Play (CoWAutoTest then runs).
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
static class CoWTestRunner
{
    static double next;
    static CoWTestRunner()
    {
        EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            next = EditorApplication.timeSinceStartup + 1.5;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "_playtest"));
            string trigger = Path.Combine(dir, "play.txt");
            if (!File.Exists(trigger)) return;
            File.Delete(trigger);
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            EditorSceneManager.OpenScene("Assets/Scenes/PondGlade.unity");
            EditorApplication.isPlaying = true;
        };
    }
}
