using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition; using UnityEngine.Rendering.Universal;

// Knight heavy (RMB): the blade ignites during the swing and leaves a burning trail on the water/ground along the arc,
// with embers, rising steam on water and a flickering fire light. FireSword.Swing(host, sword, knight).
public static class FireSword
{
    static Material core, outer, smoke, boom, body, streak; static Texture fireTex, smokeTex;

    static Material Mat(ref Material m, Color c, bool additive, Texture tex = null)
    {
        if (m) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); m.SetFloat("_Surface", 1f); m.SetFloat("_BlendMode", additive ? 1f : 0f);
        m.SetTexture("_BaseMap", tex ? tex : SplashFX.SoftDot()); m.SetColor("_BaseColor", c); m.SetFloat("_DoubleSidedEnable", 1f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); if (additive) m.EnableKeyword("_BLENDMODE_ADD"); m.renderQueue = 3002;
        HDMaterial.ValidateMaterial(m); return m;
    }

    static ParticleSystem Flame(string n, Transform parent, Material mat, float rate, float life, Vector2 size, float up, bool loop, int tiles = 0)
    {
        var ps = new GameObject(n).AddComponent<ParticleSystem>(); ps.Stop(); if (parent) ps.transform.SetParent(parent, false);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var m = ps.main; m.loop = loop; m.duration = 1f; m.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f); m.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = -up; m.maxParticles = 600; m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
        var e = ps.emission; e.rateOverTime = rate; var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.12f;
        var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.25f, 1f), new Keyframe(1, 0f)));
        var no = ps.noise; no.enabled = true; no.strength = 0.6f; no.frequency = 1.2f; no.scrollSpeed = 1.5f;
        if (tiles > 0) { var ts = ps.textureSheetAnimation; ts.enabled = true; ts.numTilesX = tiles; ts.numTilesY = tiles; ts.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0, 1, 1)); ts.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.15f); }   // animated flipbook flames
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play(); return ps;
    }

    static Texture2D flameTex;
    // clean flame tongue: teardrop, white-yellow core -> orange -> red edge, ragged noisy rim, soft fade at the tip
    static Texture2D FlameTex()
    {
        if (flameTex) return flameTex; const int W = 64, H = 128; flameTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            float v = y / (H - 1f), u = (x / (W - 1f) - 0.5f) * 2f;
            float width = Mathf.Sin(Mathf.Clamp01(v * 1.15f + 0.08f) * Mathf.PI) * Mathf.Lerp(1f, 0.15f, v) * (0.85f + Mathf.PerlinNoise(v * 6f, 3.3f) * 0.3f);
            float d = Mathf.Abs(u + Mathf.Sin(v * 7f) * 0.08f * v) / Mathf.Max(width, 0.001f);
            float a = Mathf.Clamp01(1f - d); a = Mathf.SmoothStep(0f, 1f, a) * Mathf.Clamp01((1f - v) * 1.6f) * Mathf.Clamp01(v * 8f);
            float heat = Mathf.Clamp01((1f - d) * (1.2f - v));   // hottest in the low centre
            var col = Color.Lerp(new Color(0.9f, 0.15f, 0.02f), Color.Lerp(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.95f, 0.7f), Mathf.Clamp01(heat * 1.6f - 0.6f)), Mathf.Clamp01(heat * 2f));
            col.a = a; flameTex.SetPixel(x, y, col);
        }
        flameTex.Apply(); return flameTex;
    }

    static void Tall(ParticleSystem ps, float w)   // flipbook fire stretched upright: rolling flames, not round fireballs
    {
        var m = ps.main; m.startSize3D = true; m.startSizeX = new ParticleSystem.MinMaxCurve(w * 0.8f, w * 1.2f); m.startSizeY = new ParticleSystem.MinMaxCurve(w * 1.5f, w * 2.1f); m.startSizeZ = 1f;
        m.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.VerticalBillboard; r.pivot = new Vector3(0, 0.35f, 0);
        var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(0f, 0f); v.y = new ParticleSystem.MinMaxCurve(0.6f, 1.6f); v.z = new ParticleSystem.MinMaxCurve(0f, 0f);
    }

    static void Tongue(ParticleSystem ps, float w)   // tall upright flame tongues that flicker
    {
        var m = ps.main; m.startSize3D = true; m.startSizeX = new ParticleSystem.MinMaxCurve(w * 0.6f, w); m.startSizeY = new ParticleSystem.MinMaxCurve(w * 1.6f, w * 2.4f); m.startSizeZ = 1f;
        m.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.VerticalBillboard; r.pivot = new Vector3(0, 0.45f, 0);
        var no = ps.noise; no.strength = 0.25f; no.frequency = 2.5f;
    }

    // blade tip in world space: far end of the sword mesh's longest axis from the grip
    static Vector3 Tip(Transform sword)
    {
        var mf = sword.GetComponentInChildren<MeshFilter>(); if (!mf) return sword.position + sword.up;
        var b = mf.sharedMesh.bounds; var e = b.extents; Vector3 ax = e.x > e.y && e.x > e.z ? Vector3.right * e.x : e.y > e.z ? Vector3.up * e.y : Vector3.forward * e.z;
        Vector3 a = mf.transform.TransformPoint(b.center + ax), z = mf.transform.TransformPoint(b.center - ax);
        return (a - sword.position).sqrMagnitude > (z - sword.position).sqrMagnitude ? a : z;
    }

    static Texture2D streakTex;
    // wispy fire streaks running along U (the arc), hot core band, ragged noisy edges across V
    public static Texture2D StreakTex()
    {
        if (streakTex) return streakTex; const int W = 256, H = 64; streakTex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        {
            float u = x / (float)W, v = y / (H - 1f); float su = Mathf.Sin(u * Mathf.PI * 2f), cu = Mathf.Cos(u * Mathf.PI * 2f);   // seamless along u
            float n = Mathf.PerlinNoise(su * 1.5f + 5f, cu * 1.5f + v * 9f) * 0.6f + Mathf.PerlinNoise(su * 4f + 9f, cu * 4f + v * 22f) * 0.4f;
            float streak = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(n - 0.5f) * 3.2f), 2.2f);        // thin ridged filaments
            float band = Mathf.Clamp01(1f - Mathf.Abs(v - 0.5f) * 2f); band = Mathf.SmoothStep(0f, 1f, band);
            float i = Mathf.Clamp01(streak * band * 1.4f + band * band * 0.25f);
            var col = i < 0.5f ? Color.Lerp(new Color(0.7f, 0.08f, 0.02f), new Color(1f, 0.4f, 0.08f), i * 2f) : Color.Lerp(new Color(1f, 0.4f, 0.08f), new Color(1f, 0.9f, 0.6f), (i - 0.5f) * 2f);
            col.a = i; streakTex.SetPixel(x, y, col);
        }
        streakTex.Apply(); return streakTex;
    }

    public static void Swing(MonoBehaviour host, Transform sword, Transform knight) { Haptics.Crackle(1.6f); Haptics.Flash(new Color(1f, 0.35f, 0.02f), 1.4f);   // fire blade: crackling triggers + orange lightbar
 if (sword) host.StartCoroutine(Run(sword, knight)); }

    static IEnumerator Run(Transform sword, Transform knight)
    {
        if (!fireTex) { fireTex = Resources.Load<Texture>("Fire_Flipbook_5x5"); smokeTex = Resources.Load<Texture>("Smoke_Flipbook_8x8"); }
        var co = Mat(ref core, new Color(8f, 3.5f, 0.8f, 1f), true); var ou = Mat(ref outer, new Color(3f, 2.4f, 2f, 1f), true, FlameTex());
        var sm = Mat(ref smoke, new Color(0.4f, 0.38f, 0.36f, 0.12f), false);   // soft round smoke (the flipbook had no alpha -> black blocks)
        // blade flames: emitters ride along the blade for the swing
        var holder = new GameObject("Fire Blade").transform;
        var bladeCore = Flame("Blade Embers", holder, co, 70f, 0.6f, new Vector2(0.015f, 0.04f), -0.3f, true);
        var sk = Mat(ref streak, new Color(3.2f, 2.2f, 1.6f, 1f), true, StreakTex());
        // fire ribbon trailing the blade tip
        var trail = new GameObject("Fire Ribbon").AddComponent<TrailRenderer>(); trail.sharedMaterial = sk; trail.time = 0.35f; trail.minVertexDistance = 0.05f;
        trail.widthCurve = new AnimationCurve(new Keyframe(0, 0.55f), new Keyframe(1, 0f)); trail.textureMode = LineTextureMode.Stretch; trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        trail.transform.position = Tip(sword); trail.emitting = false;
        bool arcDone = false;
        if (!boom) { boom = Mat(ref boom, new Color(3.2f, 1.5f, 0.5f, 1f), true, fireTex); body = Mat(ref body, new Color(1.6f, 0.75f, 0.25f, 1f), true, fireTex); }
        var bladeOuter = Flame("Blade Flames", holder, boom, FireSwordAssets.Fire ? 0f : 60f, 0.45f, new Vector2(0.3f, 0.5f), 0.7f, true, 5); Tall(bladeOuter, 0.4f);
        // realistic blade fire: small Pyro flame emitters strung along the blade, world-space so flames stream off the swing
        var bladeFires = new System.Collections.Generic.List<Transform>();
        if (FireSwordAssets.Fire)
            for (int i = 1; i < 4; i++)
            {
                var bf = Object.Instantiate(FireSwordAssets.Fire, Vector3.Lerp(sword.position, Tip(sword), 0.3f + 0.2f * i), Quaternion.identity); bf.name = "Blade Fire"; bf.transform.localScale = Vector3.one * Mathf.Lerp(0.24f, 0.16f, i / 3f);
                foreach (var mb in bf.GetComponentsInChildren<MonoBehaviour>()) mb.enabled = false;   // pack scripts delay/stop the fire; we drive it
                foreach (var mr in bf.GetComponentsInChildren<MeshRenderer>()) Object.Destroy(mr.gameObject == bf ? mr : (Object)mr.gameObject);
                foreach (var lt in bf.GetComponentsInChildren<Light>()) lt.enabled = false;
                foreach (var ps in bf.GetComponentsInChildren<ParticleSystem>()) { var mm = ps.main; mm.simulationSpace = ParticleSystemSimulationSpace.World; mm.startDelay = 0f; mm.prewarm = true; mm.loop = true; mm.scalingMode = ParticleSystemScalingMode.Hierarchy; mm.startLifetimeMultiplier *= 0.28f; /* short licks: blade fire doesn't wash over him */ var em = ps.emission; string pn = ps.name.ToLower(); em.rateOverTimeMultiplier = pn == "fire" ? 34f : pn.Contains("spark") ? 12f : pn.Contains("smoke") ? 0f : 3f; ps.Play(); }   // dense flames on the blade, no smoke
                bladeFires.Add(bf.transform);
            }
        var light = new GameObject("Fire Light").AddComponent<Light>(); light.type = LightType.Point; light.color = new Color(1f, 0.55f, 0.2f); light.range = 9f;
        light.gameObject.AddComponent<HDAdditionalLightData>(); light.intensity = 0f;
        float t = 0f, nextPatch = 0f; Vector3 lastTip = Tip(sword);
        while (t < 0.75f)
        {
            t += Time.deltaTime; var tip = Tip(sword); var mid = Vector3.Lerp(sword.position, tip, 0.6f);
            holder.position = mid; for (int i = 0; i < bladeFires.Count; i++) bladeFires[i].position = Vector3.Lerp(sword.position, tip, 0.3f + 0.2f * i); var sh = bladeCore.shape; sh.radius = Vector3.Distance(sword.position, tip) * 0.35f; var sh2 = bladeOuter.shape; sh2.radius = sh.radius;
            trail.transform.position = Vector3.Lerp(sword.position, tip, 0.85f); trail.emitting = false;   // flat ribbon off: blade flames carry the trail
            if (false && !arcDone && t > 0.2f) { arcDone = true; float y0 = float.IsNaN(SplashFX.WaterHeight) ? knight.position.y : SplashFX.WaterHeight; FireArc.Spawn(new Vector3(knight.position.x, y0 + 0.03f, knight.position.z), knight.forward, sk, co); }
            light.transform.position = mid; light.intensity = 3000f * (0.8f + Random.value * 0.4f);   // lumens-ish in HDRP (Lumen default)
            // fire trail on the surface under the sweeping tip (dense along the arc), from the strike window on
            if (t > 0.18f && t > nextPatch && (tip - lastTip).sqrMagnitude > 0.04f)
            {
                float y = float.IsNaN(SplashFX.WaterHeight) ? knight.position.y : SplashFX.WaterHeight;
                var p = new Vector3(tip.x, y + 0.02f, tip.z); var flat = p - new Vector3(knight.position.x, y, knight.position.z); if (flat.magnitude < 3.2f) { if (flat.sqrMagnitude < 0.01f) flat = knight.forward; p = new Vector3(knight.position.x, y, knight.position.z) + flat.normalized * 3.2f; }   // never under the knight
                Patch(p, !float.IsNaN(SplashFX.WaterHeight), co, ou, sm); nextPatch = t + 0.045f; lastTip = tip;
            }
            yield return null;
        }
        bladeCore.Stop(); bladeOuter.Stop(); foreach (var bf in bladeFires) { foreach (var ps in bf.GetComponentsInChildren<ParticleSystem>()) ps.Stop(); Object.Destroy(bf.gameObject, 1.2f); } Object.Destroy(holder.gameObject, 1f); Object.Destroy(trail.gameObject, 0.6f);
        // the trail keeps burning; light dims with it
        for (float k = 0; k < 3.2f; k += Time.deltaTime) { light.intensity = 2000f * (1f - k / 3.2f) * (0.7f + Random.value * 0.6f); yield return null; }
        Object.Destroy(light.gameObject);
    }

    static void Patch(Vector3 p, bool water, Material co, Material ou, Material sm)
    {
        var g = new GameObject("Fire Trail Patch"); g.transform.position = p;
        if (FireSwordAssets.Fire)   // AAA path: Vefects HDRP stylized fire + our smoke/embers
        {
            var f = Object.Instantiate(FireSwordAssets.Fire, p, Quaternion.Euler(0, Random.Range(0f, 360f), 0), g.transform); f.transform.localScale = Vector3.one * Random.Range(0.18f, 0.28f);   // ankle-high flames, not a bonfire
            foreach (var mr in f.GetComponentsInChildren<MeshRenderer>()) Object.Destroy(mr.gameObject == f ? mr : (Object)mr.gameObject);   // drop the campfire's logs/base plate: flames only
            foreach (var lt in f.GetComponentsInChildren<Light>()) lt.enabled = false;
            foreach (var ps in f.GetComponentsInChildren<ParticleSystem>()) { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var mm = ps.main; mm.loop = false; mm.duration = 2.4f + Random.value * 0.6f; ps.Stop(); ps.Play(); }
            var em = Flame("Embers", g.transform, co, 14f, 1.5f, new Vector2(0.012f, 0.03f), -0.6f, true); em.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var me = em.main; me.duration = 2.4f; me.loop = false; em.Stop(); em.Play();
            var s2 = Flame("Smoke", g.transform, sm, water ? 5f : 3f, 3f, new Vector2(1.2f, 2.4f), 0.18f, false); s2.transform.localPosition = Vector3.up * 1.1f; s2.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var ms2 = s2.main; ms2.duration = 3f; s2.Stop(); s2.Play();
            Object.Destroy(g, 6f); return;
        }
        if (!boom) { boom = Mat(ref boom, new Color(3.2f, 1.5f, 0.5f, 1f), true, fireTex); body = Mat(ref body, new Color(1.6f, 0.75f, 0.25f, 1f), true, fireTex); }
        // 1) ignition: short fireball burst (explosion flipbook)
        var x = Flame("Ignite", g.transform, boom, 0f, 0.55f, new Vector2(0.9f, 1.4f), 0.9f, false, 5); x.Emit(3);
        // 2) fire body: rolling flipbook fire, low and wide, sustains the patch
        var bd = Flame("Fire Body", g.transform, body, 8f, 0.9f, new Vector2(0.9f, 1.4f), 0.6f, true, 5); var sb = bd.shape; sb.radius = 0.4f;
        // 3) flame tongues licking up out of the body (big, overlapping, additive)
        var b = Flame("Flames", g.transform, boom, 14f, 0.75f, new Vector2(0.6f, 1f), 1.2f, true, 5); Tall(b, 0.9f); var shb = b.shape; shb.radius = 0.3f;
        // 4) embers
        var a = Flame("Embers", g.transform, co, 18f, 1.5f, new Vector2(0.012f, 0.03f), -0.6f, true);
        foreach (var ps in new[] { bd, b, a }) { ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var mm = ps.main; mm.duration = 2.6f + Random.value * 0.6f; mm.loop = false; ps.Stop(); ps.Play(); }
        // 5) heavy smoke rolling up and darkening above the fire
        { var s = Flame("Smoke", g.transform, sm, water ? 7f : 5f, 3f, new Vector2(1.2f, 2.4f), 0.18f, false); s.transform.localPosition = Vector3.up * 0.8f; var ms = s.main; ms.duration = 3.2f; s.Stop(); s.Play(); }
        Object.Destroy(g, 5f);
    }
}

// Ground fire crescent: sweeps open across the swing (right -> left), streaks flow along it, then it burns down and fades.
public class FireArc : MonoBehaviour
{
    Mesh mesh; Material mat; Vector3 fwd; float t; ParticleSystem embers; const float R0 = 1.1f, R1 = 4.3f, Span = 170f, Life = 1.6f;

    public static void Spawn(Vector3 at, Vector3 forward, Material shared, Material emberMat)
    {
        var go = new GameObject("Fire Arc"); go.transform.position = at; var a = go.AddComponent<FireArc>(); forward.y = 0f; a.fwd = forward.normalized;
        a.mat = new Material(shared); a.mesh = new Mesh(); go.AddComponent<MeshFilter>().sharedMesh = a.mesh;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = a.mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var ps = new GameObject("Arc Embers").AddComponent<ParticleSystem>(); ps.Stop(); ps.transform.SetParent(go.transform, false);
        var m = ps.main; m.loop = false; m.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f); m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.04f);
        m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = -0.25f; m.maxParticles = 400;
        var e = ps.emission; e.rateOverTime = 0f; var no = ps.noise; no.enabled = true; no.strength = 0.8f;
        var pr = ps.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = emberMat; pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = 0.08f;
        a.embers = ps; ps.Play();
    }

    void Update()
    {
        t += Time.deltaTime; float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.22f)), fade = Mathf.Clamp01(1f - (t - 0.5f) / (Life - 0.5f));
        if (t > Life) { Destroy(gameObject); return; }
        Build(open, fade);
        mat.SetTextureOffset("_BaseMap", new Vector2(-t * 0.6f, 0f));   // streaks flow along the arc
        mat.SetColor("_BaseColor", new Color(3.2f, 2.2f, 1.6f, 1f) * fade);
        if (t < 0.5f)   // fling embers off the leading edge, tangent to the sweep
        {
            float ang = Mathf.Lerp(Span * 0.5f, -Span * 0.5f, open); var dir = Quaternion.AngleAxis(ang, Vector3.up) * fwd; var tan = Vector3.Cross(Vector3.up, dir);
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < 6; i++) { ep.position = transform.position + dir * Random.Range(R0, R1) + Vector3.up * 0.05f; ep.velocity = -tan * Random.Range(2f, 6f) + Vector3.up * Random.Range(0.5f, 2.5f); embers.Emit(ep, 1); }
        }
    }

    void Build(float open, float fade)
    {
        const int S = 48; var v = new Vector3[(S + 1) * 2]; var uv = new Vector2[v.Length]; var tri = new int[S * 6];
        float start = Span * 0.5f, end = Mathf.Lerp(start, -Span * 0.5f, open);
        for (int i = 0; i <= S; i++)
        {
            float k = i / (float)S, ang = Mathf.Lerp(start, end, k); var d = Quaternion.AngleAxis(ang, Vector3.up) * fwd;
            float taper = Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * 0.6f + 0.4f;                 // thicker in the middle of the sweep
            float mid = (R0 + R1) * 0.5f, half = (R1 - R0) * 0.5f * taper * (0.6f + 0.4f * fade);
            v[i * 2] = d * (mid - half); v[i * 2 + 1] = d * (mid + half);
            uv[i * 2] = new Vector2(k * 2f * open, 0f); uv[i * 2 + 1] = new Vector2(k * 2f * open, 1f);
            if (i < S) { int b = i * 6, q = i * 2; tri[b] = q; tri[b + 1] = q + 1; tri[b + 2] = q + 2; tri[b + 3] = q + 1; tri[b + 4] = q + 3; tri[b + 5] = q + 2; }
        }
        mesh.Clear(); mesh.vertices = v; mesh.uv = uv; mesh.triangles = tri; mesh.RecalculateBounds();
    }
}