using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEditor.SceneManagement;
using UnityEngine;

// Replaces the samurai's static fur mane with a horsehair helmet crest: a bundle of solid tapered strands rising from the
// kabuto's top knob and flowing back over the bowl past the neck guard. Lit Anisotropy material with tangents along the
// strands = horsehair sheen (also in RT reflections). Rigid on the head bone, gold mount ring at the root.
public static class SamuraiCrest
{
    const string D = "Assets/Characters/Samurai";

    public static void RunBatch()
    {
        try
        {
            var pp = D + "/Samurai.prefab"; var root = PrefabUtility.LoadPrefabContents(pp);
            var anim = root.GetComponent<Animator>(); var head = anim.GetBoneTransform(HumanBodyBones.Head);

            // ---- drop the fur submesh ----
            var smr = root.GetComponentsInChildren<SkinnedMeshRenderer>().First(r => r.sharedMaterials.Any(m => m && m.name.ToLower().Contains("fur")));
            int fur = System.Array.FindIndex(smr.sharedMaterials, m => m && m.name.ToLower().Contains("fur"));
            var src = smr.sharedMesh; var mp = D + "/Samurai_NoMane.asset";
            if (src.name != "Samurai_NoMane")
            {
                var nm = Object.Instantiate(src); nm.name = "Samurai_NoMane"; nm.SetTriangles(new int[0], fur);
                AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(nm, mp); smr.sharedMesh = nm;
            }

            // ---- path measured on the helmet in Blender (Z up, -Y forward), relative to the head bone ----
            var hb = new Vector3(0f, 0.026f, 1.591f);
            Vector3 P(float y, float z) { var d = new Vector3(0f, y, z) - hb; return head.position + root.transform.TransformDirection(new Vector3(-d.x, d.z, -d.y)); }
            var path = new[] { P(0.00f, 1.668f), P(0.06f, 1.70f), P(0.13f, 1.65f), P(0.20f, 1.50f), P(0.22f, 1.33f) };
            Debug.Log($"[Crest] head {head.position} root fwd {root.transform.forward} start {path[0]} fur submesh {fur}");

            var mesh = Bundle(path, head);
            var mat = new Material(Shader.Find("HDRP/Lit")) { name = "Samurai_HorsehairCrest" };
            mat.SetColor("_BaseColor", new Color(0.6f, 0.035f, 0.025f)); mat.SetFloat("_Smoothness", 0.5f);
            mat.SetFloat("_MaterialID", 2f); mat.SetFloat("_Anisotropy", 0.7f);   // anisotropic sheen along the hair
            HDShaderUtils.ResetMaterialKeywords(mat);
            AssetDatabase.DeleteAsset(D + "/Samurai_HorsehairCrest.mat"); AssetDatabase.CreateAsset(mat, D + "/Samurai_HorsehairCrest.mat");
            AssetDatabase.DeleteAsset(D + "/Samurai_Crest.asset"); AssetDatabase.CreateAsset(mesh, D + "/Samurai_Crest.asset");

            var gold = new Material(Shader.Find("HDRP/Lit")) { name = "Samurai_CrestMount" };
            gold.SetColor("_BaseColor", new Color(1f, 0.77f, 0.34f)); gold.SetFloat("_Metallic", 1f); gold.SetFloat("_Smoothness", 0.9f);
            HDShaderUtils.ResetMaterialKeywords(gold);
            AssetDatabase.DeleteAsset(D + "/Samurai_CrestMount.mat"); AssetDatabase.CreateAsset(gold, D + "/Samurai_CrestMount.mat");

            foreach (var n in new[] { "Horsehair Crest", "Crest Mount" }) { var o = head.Find(n); if (o) Object.DestroyImmediate(o.gameObject); }
            var crest = new GameObject("Horsehair Crest"); crest.transform.SetParent(head, false);
            crest.AddComponent<MeshFilter>().sharedMesh = mesh; crest.AddComponent<MeshRenderer>().sharedMaterial = mat;
            var mount = GameObject.CreatePrimitive(PrimitiveType.Cylinder); mount.name = "Crest Mount"; Object.DestroyImmediate(mount.GetComponent<Collider>());
            mount.transform.SetParent(head, true);
            mount.transform.position = path[0] + Vector3.up * 0.005f; mount.transform.rotation = Quaternion.LookRotation(Vector3.forward, (path[1] - path[0]).normalized + Vector3.up);
            mount.transform.localScale = new Vector3(0.055f, 0.018f, 0.055f) / Mathf.Max(head.lossyScale.x, 1e-4f);
            mount.GetComponent<MeshRenderer>().sharedMaterial = gold;

            PrefabUtility.SaveAsPrefabAsset(root, pp); PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets(); Debug.Log($"[Crest] built {mesh.vertexCount} verts"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Crest] " + e); EditorApplication.Exit(1); }
    }

    static Vector3 CR(Vector3[] p, float t)
    {
        float f = t * (p.Length - 1); int i = Mathf.Min((int)f, p.Length - 2); float u = f - i;
        Vector3 a = p[Mathf.Max(i - 1, 0)], b = p[i], c = p[i + 1], d = p[Mathf.Min(i + 2, p.Length - 1)];
        return 0.5f * (2f * b + (-a + c) * u + (2f * a - 5f * b + 4f * c - d) * u * u + (-a + 3f * b - 3f * c + d) * u * u * u);
    }

    // ~70 tapered strands bundled along the path; bundle swells then gathers; built in head-bone local space
    static Mesh Bundle(Vector3[] path, Transform head)
    {
        var rnd = new System.Random(7); float R() => (float)rnd.NextDouble();
        var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tans = new List<Vector4>(); var tris = new List<int>();
        const int strands = 150, segs = 26, sides = 6;
        for (int s = 0; s < strands; s++)
        {
            float ang = R() * Mathf.PI * 2f, rad = s == 0 ? 0f : Mathf.Lerp(0.55f, 1f, Mathf.Sqrt(R())); float len = s == 0 ? 0.86f : Mathf.Lerp(0.78f, 1f, R()); float w = Mathf.Lerp(0.006f, 0.0095f, R());
            float phase = R() * 6.28f, curl = Mathf.Lerp(0.004f, 0.012f, R());
            int baseIdx = verts.Count;
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs * len;
                var c = CR(path, t); var tan = (CR(path, Mathf.Min(t + 0.01f, 1f)) - CR(path, Mathf.Max(t - 0.01f, 0f))).normalized;
                var side = Vector3.Cross(tan, Vector3.right).normalized; var bin = Vector3.Cross(tan, side);
                float spread = Mathf.Lerp(0.012f, 0.055f, Mathf.Sin(Mathf.Clamp01(t * 1.6f) * Mathf.PI * 0.5f)) * Mathf.Lerp(1f, 0.55f, Mathf.Clamp01((t - 0.6f) / 0.4f));
                var off = (Vector3.right * Mathf.Cos(ang) * 1.3f + side * Mathf.Sin(ang)) * rad * spread
                          + (Vector3.right * Mathf.Sin(t * 14f + phase) + bin * Mathf.Cos(t * 11f + phase)) * curl * t;
                var centre = c + off; float r = s == 0 ? spread * 0.72f + 0.004f : w * Mathf.Lerp(1f, 0.25f, t / len);   // strand 0 = solid core that fills the bundle
                for (int k = 0; k < sides; k++)
                {
                    float a = k / (float)sides * Mathf.PI * 2f; var n = side * Mathf.Cos(a) + bin * Mathf.Sin(a);
                    verts.Add(head.InverseTransformPoint(centre + n * r)); norms.Add(head.InverseTransformDirection(n));
                    var tl = head.InverseTransformDirection(tan); tans.Add(new Vector4(tl.x, tl.y, tl.z, 1f));
                }
            }
            for (int i = 0; i < segs; i++)
                for (int k = 0; k < sides; k++)
                {
                    int a = baseIdx + i * sides + k, b = baseIdx + i * sides + (k + 1) % sides, c2 = a + sides, d = b + sides;
                    tris.AddRange(new[] { a, c2, b, b, c2, d });
                }
        }
        var m = new Mesh { name = "Samurai_Crest", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(verts); m.SetNormals(norms); m.SetTangents(tans); m.SetTriangles(tris, 0); m.RecalculateBounds();
        return m;
    }

    public static void RemoveBatch()
    {
        var pp = D + "/Samurai.prefab"; var root = PrefabUtility.LoadPrefabContents(pp);
        var head = root.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
        foreach (var n in new[] { "Horsehair Crest", "Crest Mount" }) { var o = head.Find(n); if (o) Object.DestroyImmediate(o.gameObject); }
        PrefabUtility.SaveAsPrefabAsset(root, pp); PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("[Crest] removed"); EditorApplication.Exit(0);
    }

    public static void Probe()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/SamuraiPreview.unity");
        new GameObject("Probe").AddComponent<CrestProbe>();
        EditorApplication.EnterPlaymode();
    }
}

public class CrestProbe : MonoBehaviour
{
    IEnumerator Start()
    {
        for (int f = 0; f < 120; f++) yield return null;
        var s = FindAnyObjectByType<Animator>(); var head = s.GetBoneTransform(HumanBodyBones.Head); var cam = Camera.main;
        var fwd = s.transform.forward; int i = 0;
        foreach (var ang in new[] { 35f, 100f, 160f })
        {
            var d = Quaternion.Euler(0, ang, 0) * fwd;
            cam.transform.position = head.position + d * 1.3f + Vector3.up * 0.15f; cam.transform.LookAt(head.position + Vector3.down * 0.05f);
            for (int f = 0; f < 40; f++) yield return null;
            var rt = new RenderTexture(800, 800, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var tex = new Texture2D(800, 800, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 800, 800), 0, 0);
            System.IO.File.WriteAllBytes($"Logs/crest_{i++}.png", tex.EncodeToPNG()); cam.targetTexture = null; RenderTexture.active = null;
        }
        UnityEditor.EditorApplication.Exit(0);
    }
}
