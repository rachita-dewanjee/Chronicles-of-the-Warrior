using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.HighDefinition;
using UnityEngine;

// Fits the sculpted red menpo (Sketchfab "Menpo - Samurai Mask" by denis_cliofas, CC BY) onto the samurai's face:
// works out the mask's own front/up/width axes from its shape, aligns them to the head bone, scales to the face and
// replaces the procedural shell. Glossy red lacquer material built on its PBR maps.
public static class SamuraiOniMask
{
    const string D = "Assets/Characters/Samurai/Menpo";
    // fit tweaks (head-bone space): the head bone sits above the eyes on this rig
    static readonly Vector3 Centre = new Vector3(0f, -0.165f, 0.122f);
    const float Scale = 1.21f;

    public static void RunBatch()
    {
        try
        {
            var fbx = D + "/Mask.fbx";
            var mi = (ModelImporter)AssetImporter.GetAtPath(fbx); mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.SaveAndReimport();
            var mesh = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Mesh>().First();
            var prefabMesh = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            var mf = prefabMesh.GetComponentInChildren<MeshFilter>(); var nodeRot = mf.transform.rotation; var nodeScale = mf.transform.lossyScale;

            // ---- mask axes from its shape (in the FBX node's space) ----
            var v = mesh.vertices.Select(p => nodeRot * Vector3.Scale(p, nodeScale)).ToArray();
            var mn = new Vector3(v.Min(p => p.x), v.Min(p => p.y), v.Min(p => p.z)); var mx = new Vector3(v.Max(p => p.x), v.Max(p => p.y), v.Max(p => p.z));
            var size = mx - mn; var centre = (mn + mx) / 2f;
            // up = Y (Unity import); width = the larger horizontal axis; depth = the other
            Vector3 widthAxis = size.x >= size.z ? Vector3.right : Vector3.forward, depthAxis = size.x >= size.z ? Vector3.forward : Vector3.right;
            float dMin = Vector3.Dot(mn, depthAxis), dMax = Vector3.Dot(mx, depthAxis), band = (dMax - dMin) * 0.2f;
            float Spread(bool front) { var pts = v.Where(p => front ? Vector3.Dot(p, depthAxis) > dMax - band : Vector3.Dot(p, depthAxis) < dMin + band).Select(p => Vector3.Dot(p, widthAxis)).ToArray(); return pts.Length == 0 ? 0 : pts.Max() - pts.Min(); }
            // the nose/chin end is narrow, the cheek wrap at the back is wide -> front = narrow end
            var front = Spread(true) < Spread(false) ? depthAxis : -depthAxis;
            Debug.Log($"[Oni] mask size {size}, front {front}, width {Vector3.Dot(size, widthAxis):0.000}");

            // ---- material: glossy red lacquer on the sculpt's maps ----
            Texture2D T(string n, bool lin = false, bool normal = false)
            {
                var p = $"{D}/{n}.png"; var ti = (TextureImporter)AssetImporter.GetAtPath(p);
                if (normal) ti.textureType = TextureImporterType.NormalMap; ti.sRGBTexture = !lin; ti.isReadable = true; ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            var ao = T("Mask_AO", true); var rough = T("Mask_ROUGHNESS", true);
            var rp = rough.GetPixels(); var ap = ao.GetPixels(); var mp = new Color[rp.Length];
            for (int i = 0; i < mp.Length; i++) mp[i] = new Color(0f, ap[i].r, 0f, Mathf.Clamp01(1f - rp[i].r * 0.55f));   // glossier than the source: lacquer
            var mt = new Texture2D(rough.width, rough.height, TextureFormat.RGBA32, true, true); mt.SetPixels(mp);
            var mpath = $"{D}/Mask_HDRPMask.png"; System.IO.File.WriteAllBytes(mpath, mt.EncodeToPNG()); AssetDatabase.ImportAsset(mpath);
            var mti = (TextureImporter)AssetImporter.GetAtPath(mpath); mti.sRGBTexture = false; mti.SaveAndReimport();
            var mat = new Material(Shader.Find("HDRP/Lit")) { name = "Samurai_OniMenpo" };
            mat.SetTexture("_BaseColorMap", T("Mask_ALB")); mat.SetColor("_BaseColor", new Color(1f, 0.82f, 0.82f));   // push toward vermilion
            mat.SetTexture("_NormalMap", T("Mask_NORM", true, true));
            mat.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>(mpath)); mat.SetFloat("_SmoothnessRemapMax", 1f);
            mat.SetFloat("_DoubleSidedEnable", 1f);
            HDShaderUtils.ResetMaterialKeywords(mat);
            var matPath = $"{D}/Samurai_OniMenpo.mat"; AssetDatabase.DeleteAsset(matPath); AssetDatabase.CreateAsset(mat, matPath);

            // ---- place on the head ----
            var pp = "Assets/Characters/Samurai/Samurai.prefab"; var root = PrefabUtility.LoadPrefabContents(pp);
            var head = root.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Head);
            var old = head.Find("Menpo"); if (old) old.gameObject.SetActive(false);                // keep the procedural shell, hidden
            var prev = head.Find("Oni Menpo"); if (prev) Object.DestroyImmediate(prev.gameObject);
            var go = new GameObject("Oni Menpo"); go.transform.SetParent(head, false);
            // mask space -> head space: mask front -> head forward (+Z local), mask up -> head up (+Y local)
            var maskRot = Quaternion.LookRotation(front, Vector3.up);                                // mask's own frame
            var toHead = Quaternion.Inverse(maskRot);                                                // align that frame to identity (= head local axes)
            go.transform.localRotation = toHead * nodeRot;
            go.transform.localScale = nodeScale * Scale;
            go.transform.localPosition = Centre - (toHead * centre) * Scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            PrefabUtility.SaveAsPrefabAsset(root, pp); PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets(); Debug.Log("[Oni] menpo fitted"); EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Oni] " + e); EditorApplication.Exit(1); }
    }
}
