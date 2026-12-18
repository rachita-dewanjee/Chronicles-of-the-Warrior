using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// 1) Restores the samurai's original mane (all hair cards, original strand texture).
// 2) Makes the face rigid (head bone only) so neck/head animation can't stretch it.
// 3) Adds a lacquered menpo (samurai face mask) shaped from his own face: the face surface from just under the eyes to
//    below the chin, pushed out a few millimetres, black lacquer with a gold rim, parented to the head bone.
public static class SamuraiFaceMask
{
    const string D = "Assets/Characters/Samurai", T = D + "/Textures";

    public static void RunBatch()
    {
        try
        {
            var pp = D + "/Samurai.prefab"; var root = PrefabUtility.LoadPrefabContents(pp);
            var smr = root.GetComponentsInChildren<SkinnedMeshRenderer>().First();
            var anim = root.GetComponent<Animator>();
            var src = AssetDatabase.LoadAllAssetsAtPath(D + "/Samurai_Rigged.fbx").OfType<Mesh>().First();

            // ---- mesh: original (full mane) + rigid face ----
            var mesh = Object.Instantiate(src); mesh.name = "Samurai_FaceFix";
            var mats = smr.sharedMaterials;
            var faceSubs = Enumerable.Range(0, mats.Length).Where(i => mats[i] && (mats[i].name.Contains("Face") || mats[i].name.Contains("Lashes") || mats[i].name.Contains("Eyes") || mats[i].name.Contains("Cornea"))).ToArray();
            int headIdx = System.Array.FindIndex(smr.bones, b => b && b.name.EndsWith("Head"));
            var bw = src.boneWeights;   // always start from the original weights
            var faceVerts = new HashSet<int>(faceSubs.SelectMany(s => mesh.GetTriangles(s)));
            // rigid face, but the neck skin below the jaw keeps (and blends back to) its original body weights,
            // so a head tilt can't tear the face away from the neck
            var headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            var bake0 = new Mesh(); smr.BakeMesh(bake0, true); var bv0 = bake0.vertices; var m0 = smr.transform.localToWorldMatrix;
            float hy = headBone.position.y;
            foreach (var v in faceVerts)
            {
                float y = m0.MultiplyPoint3x4(bv0[v]).y - hy;                      // head bone sits above the eyes on this rig
                float rigid = Mathf.InverseLerp(-0.27f, -0.21f, y);                  // jaw line ~ -0.21, neck below
                if (rigid <= 0f) continue;
                var o = bw[v];
                if (rigid >= 1f) { bw[v] = new BoneWeight { boneIndex0 = headIdx, weight0 = 1f }; continue; }
                // blend: head share grows to 'rigid', the rest keeps the original mix scaled down
                var list = new List<(int i, float w)> { (o.boneIndex0, o.weight0 * (1 - rigid)), (o.boneIndex1, o.weight1 * (1 - rigid)), (o.boneIndex2, o.weight2 * (1 - rigid)), (o.boneIndex3, o.weight3 * (1 - rigid)), (headIdx, rigid) };
                var merged = list.GroupBy(x => x.i).Select(g => (i: g.Key, w: g.Sum(x => x.w))).OrderByDescending(x => x.w).Take(4).ToList();
                float sum = merged.Sum(x => x.w); while (merged.Count < 4) merged.Add((0, 0f));
                bw[v] = new BoneWeight { boneIndex0 = merged[0].i, weight0 = merged[0].w / sum, boneIndex1 = merged[1].i, weight1 = merged[1].w / sum,
                                         boneIndex2 = merged[2].i, weight2 = merged[2].w / sum, boneIndex3 = merged[3].i, weight3 = merged[3].w / sum };
            }
            Object.DestroyImmediate(bake0);
            mesh.boneWeights = bw;
            var mp = D + "/Samurai_FaceFix.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(mesh, mp);
            AssetDatabase.DeleteAsset(D + "/Samurai_ThinMane.asset");
            smr.sharedMesh = mesh;

            // ---- original hair material ----
            var hair = AssetDatabase.LoadAssetAtPath<Material>(D + "/Samurai_Fur_Hair.mat");
            hair.SetTexture("_BaseColorMap", AssetDatabase.LoadAssetAtPath<Texture2D>(T + "/Hair_copy.png"));
            hair.SetFloat("_AlphaClipThreshold", 0.35f); hair.SetFloat("_AlphaClipThresholdDepthPrepass", 0.8f); hair.SetFloat("_AlphaThresholdShadow", 0.4f);
            EditorUtility.SetDirty(hair);

            // ---- menpo from the face skin ----
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var baked = new Mesh(); smr.BakeMesh(baked, true);
            var bv = baked.vertices; var bn = baked.normals; var l2w = smr.transform.localToWorldMatrix;
            var headSub = System.Array.FindIndex(mats, m => m && m.name == "Samurai_Face" ) ;
            // the skin material slot is the one using the face texture on the head mesh (largest face submesh)
            var skinSub = faceSubs.OrderByDescending(s => mesh.GetTriangles(s).Length).First();
            var tri = mesh.GetTriangles(skinSub);
            // shrink-wrap: rays fan out from inside the skull over the lower face; each mask point sits 12 mm outside the skin
            var skin = new List<Vector3>();
            foreach (var vi in new HashSet<int>(tri)) skin.Add(head.InverseTransformPoint(l2w.MultiplyPoint3x4(bv[vi])));
            Object.DestroyImmediate(baked);
            var c = new Vector3(0f, -0.105f, 0f);   // head bone sits above the eyes on this rig; centre the wrap at the nose
            int nu = 28, nv = 18; var verts = new List<Vector3>(); var outTris = new List<int>();
            float lastR = 0.09f;
            for (int j = 0; j <= nv; j++)
                for (int i = 0; i <= nu; i++)
                {
                    float th = Mathf.Lerp(-68f, 68f, i / (float)nu) * Mathf.Deg2Rad, ph = Mathf.Lerp(-74f, -6f, j / (float)nv) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(ph), Mathf.Cos(th) * Mathf.Cos(ph));
                    float r = 0f;
                    foreach (var s in skin) { var d = s - c; if (Vector3.Angle(d, dir) < 5f) r = Mathf.Max(r, Vector3.Dot(d, dir)); }
                    if (r <= 0f) r = lastR; lastR = r;
                    verts.Add(c + dir * (r + 0.012f));
                }
            for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++)
            {
                int a = j * (nu + 1) + i, b = a + nu + 1;
                outTris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
            var mask = new Mesh { name = "Samurai_Menpo" }; mask.SetVertices(verts); mask.SetTriangles(outTris, 0);
            mask.SetUVs(0, verts.Select(v => new Vector2(v.x * 8f, v.y * 8f)).ToList());
            mask.RecalculateNormals(); mask.RecalculateBounds(); mask.RecalculateTangents();            var maskPath = D + "/Samurai_Menpo.asset"; AssetDatabase.DeleteAsset(maskPath); AssetDatabase.CreateAsset(mask, maskPath);

            var lacquer = new Material(Shader.Find("HDRP/Lit")) { name = "Samurai_MenpoLacquer" };
            lacquer.SetColor("_BaseColor", new Color(0.62f, 0.045f, 0.03f));   // vermilion red lacquer menpo lacquer.SetFloat("_Smoothness", 0.86f); lacquer.SetFloat("_Metallic", 0.05f);
            lacquer.SetFloat("_DoubleSidedEnable", 1f);
            lacquer.SetFloat("_MaterialID", 1f);
            lacquer.SetFloat("_CoatMask", 1f);
            UnityEditor.Rendering.HighDefinition.HDShaderUtils.ResetMaterialKeywords(lacquer);
            var lp = D + "/Samurai_MenpoLacquer.mat"; AssetDatabase.DeleteAsset(lp); AssetDatabase.CreateAsset(lacquer, lp);

            var old = head.Find("Menpo"); if (old) Object.DestroyImmediate(old.gameObject);
            var mgo = new GameObject("Menpo"); mgo.transform.SetParent(head, false);
            mgo.AddComponent<MeshFilter>().sharedMesh = mask; mgo.AddComponent<MeshRenderer>().sharedMaterial = lacquer;

            PrefabUtility.SaveAsPrefabAsset(root, pp); PrefabUtility.UnloadPrefabContents(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Face] menpo bounds (head space) {mask.bounds}");
            Debug.Log($"[Face] face verts made rigid: {faceVerts.Count}, menpo tris {outTris.Count / 3}, skin sub {skinSub} ({mats[skinSub].name})");
            EditorApplication.Exit(0);
        }
        catch (System.Exception e) { Debug.LogError("[Face] " + e); EditorApplication.Exit(1); }
    }
}
