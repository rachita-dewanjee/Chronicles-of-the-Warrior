using UnityEngine;
using UnityEngine.SceneManagement;

// Safety net for slow motion: hit-stops and slow-mo shots set Time.timeScale and some never get restored
// (overlapping effects, a scene change mid-effect, or the camera that owns the timer being switched off in VR).
// Every new scene starts at full speed, and gameplay slow motion that lasts longer than a few seconds is cleared.
// Cinematics (input locked / transformation scene) and the pause menu are left alone.
public class TimeGuard : MonoBehaviour
{
    float slowFor;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var g = new GameObject("Time Guard"); g.hideFlags = HideFlags.HideAndDontSave; DontDestroyOnLoad(g); g.AddComponent<TimeGuard>();
        SceneManager.sceneLoaded += (s, m) => { if (!GameMenu.IsOpen && Time.timeScale > 0f) Time.timeScale = 1f; };
    }

    void Update()
    {
        float ts = Time.timeScale;
        bool cinematic = GameMenu.IsOpen || KnightInput.Locked || TransformationArrival.Playing;
        if (ts > 0f && ts < 0.99f && !cinematic) slowFor += Time.unscaledDeltaTime; else slowFor = 0f;
        if (slowFor > 3f) { Time.timeScale = 1f; slowFor = 0f; Debug.Log("[TimeGuard] slow motion was stuck at " + ts.ToString("0.00") + " - back to normal speed"); }
    }
}
