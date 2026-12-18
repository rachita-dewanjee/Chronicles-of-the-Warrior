using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Records a scripted knight-vs-Dark-Knight fight in the arena as a 30 fps image sequence (Logs/vid/).
public static class ArenaVideo
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/AnimArena.unity");
        new GameObject("Rec").AddComponent<ArenaRecorder>();
        EditorApplication.EnterPlaymode();
    }
}

public class ArenaRecorder : MonoBehaviour
{
    int frame;
    IEnumerator Start()
    {
        System.IO.Directory.CreateDirectory("Logs/vid"); foreach (var f in System.IO.Directory.GetFiles("Logs/vid")) System.IO.File.Delete(f);
        Time.captureFramerate = 30;                                   // fixed game step per captured frame
        var kc = FindAnyObjectByType<KnightController>(); var T = typeof(KnightController); var F = BindingFlags.NonPublic | BindingFlags.Instance;
        var light = T.GetField("lightCombo").GetValue(kc) as System.Array; var start = T.GetMethod("StartAttack", F);
        var boss = FindAnyObjectByType<DarkKnightAI>();
        void Atk(object a) => start.Invoke(kc, new[] { a });
        yield return Rec(20);
        // walk in
        var cc = kc.GetComponent<CharacterController>();
        for (int i = 0; i < 40; i++) { var to = boss.transform.position - kc.transform.position; to.y = 0; if (to.magnitude > 3.5f) cc.Move(to.normalized * 4f / 30f); kc.transform.rotation = Quaternion.LookRotation(to); yield return Rec(1); }
        for (int k = 0; k < light.Length; k++) { Atk(light.GetValue(k)); yield return Rec(16); }
        kc.StartCoroutine((IEnumerator)T.GetMethod("Dodge", F).Invoke(kc, null)); yield return Rec(14);
        Atk(T.GetField("heavy").GetValue(kc)); yield return Rec(30);
        T.GetMethod("StartJumpSlam", F).Invoke(kc, null); yield return Rec(45);
        Debug.Log($"[Vid] frames={frame} bossHP={boss.Health}"); UnityEditor.EditorApplication.Exit(0);
    }
    IEnumerator Rec(int n)
    {
        for (int i = 0; i < n; i++)
        {
            yield return null;   // (WaitForEndOfFrame never fires in batch mode)
            var cam = Camera.main; var rt = RenderTexture.GetTemporary(960, 540, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(960, 540, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/vid/f_{frame++:0000}.png", tex.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt); Destroy(tex);
        }
    }
}
