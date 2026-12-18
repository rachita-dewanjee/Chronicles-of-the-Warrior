using UnityEngine;

// Gentle snowfall around the camera: soft round flakes drifting with turbulence.
public class SnowFall : MonoBehaviour
{
    public float rate = 3500f, areaSize = 45f;
    public Material materialOverride;   // HDRP: editor-made material asset
    ParticleSystem ps;

    void Start()
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        var tex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
        { float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 16f; tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(1 - d * d) )); }
        tex.Apply();
        mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", new Color(1, 1, 1, 0.85f));
        mat.SetFloat("_Surface", 1f); mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); mat.SetInt("_ZWrite", 0);
        mat.renderQueue = 3000; mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        ps = gameObject.AddComponent<ParticleSystem>(); ps.Stop();
        var m = ps.main; m.startLifetime = 9f; m.startSpeed = 0f; m.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
        m.maxParticles = 40000; m.simulationSpace = ParticleSystemSimulationSpace.World; m.gravityModifier = 0.03f;
        var v = ps.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
        v.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.6f); v.y = new ParticleSystem.MinMaxCurve(-1.6f, -0.9f); v.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.4f);
        var n = ps.noise; n.enabled = true; n.strength = 0.6f; n.frequency = 0.35f; n.scrollSpeed = 0.3f;
        var e = ps.emission; e.rateOverTime = rate;
        var s = ps.shape; s.shapeType = ParticleSystemShapeType.Box; s.scale = new Vector3(areaSize, 1f, areaSize);
        var r = GetComponent<ParticleSystemRenderer>(); r.material = materialOverride ? materialOverride : FxMaterial.ToPipeline(mat, false); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam) transform.position = cam.transform.position + Vector3.up * 10f + cam.transform.forward * 8f;
    }
}
