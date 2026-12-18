using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Batch play-mode test of the knight's facing: turns the camera's yaw like a mouse would and logs whether the knight follows.
public static class ControlProbe
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/KnightSunsetShore.unity");
        new GameObject("Probe").AddComponent<ControlProbeRunner>();
        EditorApplication.EnterPlaymode();
    }
}

public class ControlProbeRunner : MonoBehaviour
{
    IEnumerator Start()
    {
        yield return new WaitForSeconds(2f);
        var kc = FindAnyObjectByType<KnightController>(); var cam = FindAnyObjectByType<ThirdPersonCamera>();
        var yawF = typeof(ThirdPersonCamera).GetField("yaw", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Debug.Log($"[Probe] kc={kc != null} kc.cam={(kc && kc.cam ? kc.cam.name : "NULL")} camYaw={cam.Yaw:0} knightYaw={kc.transform.eulerAngles.y:0} kcEnabled={kc.enabled}");
        foreach (var target in new[] { 90f, 200f, 320f })
        {
            yawF.SetValue(cam, target);
            for (float t = 0; t < 1.5f; t += Time.deltaTime) { yawF.SetValue(cam, target); yield return null; }
            Debug.Log($"[Probe] set camYaw={target:0} -> camYaw={cam.Yaw:0} knightYaw={kc.transform.eulerAngles.y:0}");
        }
        EditorApplication.Exit(0);
    }
}
