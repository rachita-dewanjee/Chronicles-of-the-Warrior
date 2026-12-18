using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Sunset-beach portal: walking in flashes the knight into the next era and flags the arrival transformation
// (TransformationArrival plays it in the destination scene, while he walks out into the forest).
public class TransformationPortal : MonoBehaviour
{
    public string destinationScene = "KnightRealForest";
    public string label = "ANCIENT FOREST";
    public float radius = 1.7f;
    public Material sparkMaterial;   // kept for compatibility with the scene builder

    Transform knight; bool running; float fade;

    void Start() { var k = FindAnyObjectByType<KnightController>(); if (k) knight = k.transform; }

    void Update()
    {
        if (running || !knight) return;
        var d = knight.position - transform.position; d.y = 0f;
        if (d.magnitude < radius) StartCoroutine(Go());
    }

    IEnumerator Go()
    {
        running = true;
        if (!CharacterForm.IsSamurai) TransformationArrival.Pending = true;
        ScreenFader.Travel(destinationScene, new Color(1f, 0.97f, 0.9f));     // fades out, loads in the background, fades into the new era
        yield break;
    }

    void OnGUI()
    {
        if (running) return;
        var cam = Camera.main; if (!cam) return;
        var sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 3.6f);
        if (sp.z > 0 && sp.z < 40f)
            GUI.Label(new Rect(sp.x - 100, Screen.height - sp.y, 200, 30), label, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold });
    }
}

// Survives the scene change: fade out, load the next scene asynchronously behind the overlay, hold a moment so the new
// camera's auto-exposure settles (its first frames are over-bright), then fade in and remove itself.
public class ScreenFader : MonoBehaviour
{
    static ScreenFader active;
    public static bool Busy => active && active.alpha > 0.35f;   // still mostly covering the screen
    Color color; float alpha;

    public static void Travel(string scene, Color color)
    {
        if (active) return;
        active = new GameObject("Screen Fader").AddComponent<ScreenFader>(); active.color = color;
        DontDestroyOnLoad(active.gameObject);
        active.StartCoroutine(active.Run(scene));
    }

    System.Collections.IEnumerator Run(string scene)
    {
        while (alpha < 1f) { alpha = Mathf.MoveTowards(alpha, 1f, Time.unscaledDeltaTime * 1.8f); yield return null; }
        var op = UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(scene);
        while (!op.isDone) yield return null;
        for (float t = 0; t < 0.6f; t += Time.unscaledDeltaTime) yield return null;     // let exposure / volumetrics settle
        while (alpha > 0f) { alpha = Mathf.MoveTowards(alpha, 0f, Time.unscaledDeltaTime * 1.4f); yield return null; }
        active = null; Destroy(gameObject);
    }

    void OnGUI()
    {
        if (alpha <= 0.001f) return;
        GUI.depth = -1000; var c = color; c.a = alpha; GUI.color = c;
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = Color.white;
    }
}