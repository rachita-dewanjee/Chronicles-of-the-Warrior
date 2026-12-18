using UnityEngine;
using UnityEngine.Rendering.Universal;

// One planar-reflection camera shared by all puddles (URP has no SSR).
// Mirrors the main camera about this object's height into a half-res texture that Puddle.shader samples.
public class PuddleReflection : MonoBehaviour
{
    [Range(0.25f, 1f)] public float resolutionScale = 0.5f;
    Camera reflCam; RenderTexture rt;
    static readonly int TexId = Shader.PropertyToID("_PuddleReflectionTex");
    const int WaterLayer = 4;

    void LateUpdate()
    {
        var main = Camera.main;
        if (!main) return;
        int w = Mathf.Max(64, (int)(main.pixelWidth * resolutionScale)), h = Mathf.Max(64, (int)(main.pixelHeight * resolutionScale));
        if (!rt || rt.width != w || rt.height != h)
        {
            if (rt) rt.Release();
            rt = new RenderTexture(w, h, 16, RenderTextureFormat.DefaultHDR) { name = "PuddleReflection" };
            Shader.SetGlobalTexture(TexId, rt);
        }
        if (!reflCam)
        {
            reflCam = new GameObject("Puddle Reflection Camera").AddComponent<Camera>();
            reflCam.gameObject.hideFlags = HideFlags.DontSave;
            var data = reflCam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false; data.renderPostProcessing = false; data.requiresDepthTexture = false; data.requiresColorTexture = false;
        }
        reflCam.CopyFrom(main);
        reflCam.cullingMask = main.cullingMask & ~(1 << WaterLayer);   // puddles must not see themselves
        reflCam.targetTexture = rt;
        reflCam.depth = main.depth - 1;

        // Mirror position and view across the horizontal plane at this height.
        // The resulting image is left-right flipped; Puddle.shader samples it with u = 1 - u.
        float y = transform.position.y;
        var p = main.transform.position; p.y = 2f * y - p.y;
        var f = main.transform.forward; f.y = -f.y;
        var u = main.transform.up; u.y = -u.y;
        reflCam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, u));
    }

    void OnDisable() { if (reflCam) Destroy(reflCam.gameObject); if (rt) rt.Release(); }
}
