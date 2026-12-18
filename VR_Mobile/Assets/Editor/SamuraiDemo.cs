using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Scripted samurai-vs-Dark-Knight fight in the forest; grabs frames for review.
public static class SamuraiDemo
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightRealForest.unity");
        new GameObject("Demo").AddComponent<SamuraiDemoProbe>();
        EditorApplication.EnterPlaymode();
    }
}

public class SamuraiDemoProbe : MonoBehaviour
{
    IEnumerator Start()
    {
        yield return new WaitForSeconds(1f);
        var kc = FindAnyObjectByType<KnightController>(); var T = typeof(KnightController); var F = BindingFlags.NonPublic | BindingFlags.Instance;
        kc.GetComponent<CharacterForm>().SetSamurai(true);
        T.GetMethod("Equip", F).Invoke(kc, new object[] { 0 });
        var boss = FindAnyObjectByType<DarkKnightAI>();
        var cc = kc.GetComponent<CharacterController>(); cc.enabled = false; kc.transform.position = boss.transform.position - boss.transform.forward * -6f; cc.enabled = true;
        kc.transform.rotation = Quaternion.LookRotation(boss.transform.position - kc.transform.position);
        var light = T.GetField("lightCombo", BindingFlags.Public | BindingFlags.Instance).GetValue(kc) as System.Array;
        var start = T.GetMethod("StartAttack", F);
        int frame = 0; float t0 = Time.time;
        void Shot()
        {
            var cam = Camera.main; var rt = new RenderTexture(960, 540, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(960, 540, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/demo_{frame++:00}.png", tex.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null; Destroy(rt); Destroy(tex);
        }
        // script: approach, 3-hit combo, dash, staff thrust, leap blow
        string[] plan = { "combo", "combo", "combo", "dash", "staff", "push", "leap" };
        foreach (var step in plan)
        {
            if (step == "combo" && light != null) { var i = Mathf.Min(frame / 4, light.Length - 1); start.Invoke(kc, new[] { light.GetValue(i) }); }
            if (step == "dash") kc.StartCoroutine((IEnumerator)T.GetMethod("Dodge", F).Invoke(kc, null));
            if (step == "staff") { T.GetMethod("Equip", F).Invoke(kc, new object[] { 1 }); yield return new WaitForSeconds(0.4f); continue; }
            if (step == "push") kc.StartCoroutine((IEnumerator)T.GetMethod("StaffPush", F).Invoke(kc, null));
            if (step == "leap") kc.StartCoroutine((IEnumerator)T.GetMethod("LeapBlow", F).Invoke(kc, null));
            for (int s = 0; s < 3; s++) { yield return new WaitForSeconds(0.22f); Shot(); }
        }
        Debug.Log($"[Demo] frames={frame} bossHP={boss.Health} playerHP={kc.Health}");
        UnityEditor.EditorApplication.Exit(0);
    }
}
