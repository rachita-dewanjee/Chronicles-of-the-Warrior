using System.Reflection;
using UnityEditor;
using UnityEngine;

// Hides gizmo icons in the Game view (white speaker/bird symbols): turns the Game view's Gizmos toggle off and disables
// audio component icons (incl. Steam Audio) everywhere. Re-applied whenever play mode starts.
[InitializeOnLoad]
static class HideAudioGizmos
{
    static HideAudioGizmos()
    {
        EditorApplication.delayCall += Apply;
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) Apply(); };
    }

    static void Apply()
    {
        foreach (var t in new[] { typeof(AudioSource), typeof(AudioReverbZone), typeof(AudioListener) }) GizmoUtility.SetIconEnabled(t, false);
        foreach (var t in TypeCache.GetTypesDerivedFrom<MonoBehaviour>())
            if (t.Namespace != null && t.Namespace.StartsWith("SteamAudio")) GizmoUtility.SetIconEnabled(t, false);
        // Game view "Gizmos" toggle off
        var gv = typeof(Editor).Assembly.GetType("UnityEditor.GameView");
        foreach (var w in Resources.FindObjectsOfTypeAll(gv))
        {
            var f = gv.GetField("m_Gizmos", BindingFlags.Instance | BindingFlags.NonPublic);
            if (f != null) { f.SetValue(w, false); ((EditorWindow)w).Repaint(); }
        }
    }
}
