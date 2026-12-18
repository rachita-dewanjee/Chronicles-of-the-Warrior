using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

// Walk the knight into the portal: white flash fade, then load the destination era's scene.
public class PortalTravel : MonoBehaviour
{
    public string destinationScene;
    public string label = "ICE AGE";
    public float radius = 1.6f;
    static float fade; static bool travelling;
    Transform knight;

    void Start() { var k = FindAnyObjectByType<KnightController>(); if (k) knight = k.transform; fade = Mathf.Min(fade, 1f); }

    void Update()
    {
        if (fade > 0f && !travelling) fade = Mathf.MoveTowards(fade, 0f, Time.unscaledDeltaTime * 1.2f);   // fade in after arrival
        if (travelling || !knight || string.IsNullOrEmpty(destinationScene)) return;
        var d = knight.position - transform.position; d.y = 0f;
        if (d.magnitude < radius) StartCoroutine(Go());
    }

    IEnumerator Go()
    {
        travelling = true;
        while (fade < 1f) { fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime * 2f); yield return null; }
        Time.timeScale = 1f;
        travelling = false;
        SceneManager.LoadScene(destinationScene);
    }

    void OnGUI()
    {
        if (fade > 0.001f)
        {
            GUI.color = new Color(0.9f, 0.97f, 1f, fade);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        var cam = Camera.main; if (!cam) return;
        var sp = cam.WorldToScreenPoint(transform.position + Vector3.up * 3.6f);
        if (sp.z > 0 && sp.z < 40f)
            GUI.Label(new Rect(sp.x - 100, Screen.height - sp.y, 200, 30), label, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18, fontStyle = FontStyle.Bold });
    }
}
