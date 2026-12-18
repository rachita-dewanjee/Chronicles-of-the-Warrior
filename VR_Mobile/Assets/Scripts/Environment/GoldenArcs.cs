using System.Collections.Generic;
using UnityEngine;

// Branching golden electric filaments crackling out from a hot core (like a sparkler / plasma burst):
// jagged line bolts with forks, regenerated every few frames, plus a dense fuzz of tiny short-lived sparks.
public class GoldenArcs : MonoBehaviour
{
    public Material arcMaterial, sparkMaterial;
    public int bolts = 9;
    public float reach = 0.75f, coreRadius = 0.22f, refresh = 0.055f, width = 0.008f;
    public bool emitting = true;
    public float fuzzRate = 1400f;   // dense spark core; 0 for thin crawling arcs only

    readonly List<LineRenderer> pool = new(); int used; float timer;
    ParticleSystem fuzz;

    void Start()
    {
        fuzz = new GameObject("Spark Fuzz").AddComponent<ParticleSystem>(); fuzz.transform.SetParent(transform, false); fuzz.Stop();
        var m = fuzz.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 3000;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.08f, 0.25f); m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.2f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.003f, 0.008f); m.gravityModifier = 0.3f;
        var sh = fuzz.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = coreRadius * 0.6f;
        var e = fuzz.emission; e.rateOverTime = fuzzRate;
        var r = fuzz.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = sparkMaterial; r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.03f; r.lengthScale = 1.5f; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fuzz.Play();
    }

    LineRenderer Get()
    {
        if (used < pool.Count) { var l = pool[used++]; l.enabled = true; return l; }
        var lr = new GameObject("Arc").AddComponent<LineRenderer>(); lr.transform.SetParent(transform, false);
        lr.sharedMaterial = arcMaterial; lr.useWorldSpace = true; lr.numCapVertices = 2; lr.alignment = LineAlignment.View;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
        pool.Add(lr); used++; return lr;
    }

    void Bolt(Vector3 from, Vector3 dir, float len, float w, int depth)
    {
        int seg = Mathf.Max(4, Mathf.RoundToInt(len * 16f)); var pts = new Vector3[seg + 1]; var p = from; pts[0] = p;
        for (int i = 1; i <= seg; i++)
        {
            dir = (dir + Random.insideUnitSphere * 0.55f).normalized;                   // jagged, wandering path
            p += dir * (len / seg); pts[i] = p;
            if (depth < 2 && Random.value < 0.18f) Bolt(p, (dir + Random.insideUnitSphere).normalized, len * Random.Range(0.25f, 0.5f), w * 0.6f, depth + 1);   // forks
        }
        var lr = Get(); lr.positionCount = pts.Length; lr.SetPositions(pts);
        lr.widthCurve = AnimationCurve.Linear(0, w, 1, w * 0.1f);
    }

    void Update()
    {
        var em = fuzz.emission; em.enabled = emitting;
        timer -= Time.deltaTime; if (timer > 0f) return; timer = refresh;
        used = 0;
        if (emitting)
            for (int b = 0; b < bolts; b++)
            {
                var d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.8f;                     // outward and mostly upward from the ground
                Bolt(transform.position + d * coreRadius * Random.value, d, reach * Random.Range(0.5f, 1.1f), width * Random.Range(0.6f, 1.2f), 0);
            }
        for (int i = used; i < pool.Count; i++) pool[i].enabled = false;
    }
}
