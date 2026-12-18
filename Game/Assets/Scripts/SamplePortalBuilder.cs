using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class SamplePortalBuilder : MonoBehaviour
{
    [Header("Drag Your Objects Here")]
    public Transform crusader;      // Drag Crusader tank_prefab here
    public Transform wolf;          // Drag Wolf_URP here
    public Transform targetTerrain; // Drag Snow_mountain here

    [Header("Portal Placement & Visuals")]
    public float distanceInFrontOfCrusader = 5f;
    public Color frameGlowColor = new Color(0.15f, 0.8f, 1f, 1f);
    public float transitionDuration = 0.85f;

    private Transform actualCrusaderBody;
    private Transform destinationPoint;
    private Camera portalViewCamera;
    private RenderTexture portalRenderTexture;
    private Image screenFlashOverlay;
    private bool isTeleporting = false;
    private float lastTeleportTime = -5f;

    void Start()
    {
        if (crusader == null || targetTerrain == null)
        {
            Debug.LogWarning("SamplePortalBuilder: Assign Crusader and Target Terrain in the Inspector!");
            return;
        }

        CharacterController cc = (CharacterController)crusader.GetComponentInChildren(typeof(CharacterController));
        Animator anim = (Animator)crusader.GetComponentInChildren(typeof(Animator));

        if (cc != null)
            actualCrusaderBody = cc.transform;
        else if (anim != null)
            actualCrusaderBody = anim.transform;
        else
            actualCrusaderBody = crusader;

        CreateDestinationWithLiveCamera();
        BuildRealisticPortalWindow();
        CreateTransitionOverlay();
    }

    void CreateDestinationWithLiveCamera()
    {
        GameObject destObj = new GameObject("TestPortal_Destination");
        destinationPoint = destObj.transform;

        Vector3 terrainCenter = targetTerrain.position;
        Terrain t = (Terrain)targetTerrain.GetComponentInChildren(typeof(Terrain));

        if (t != null && t.terrainData != null)
        {
            terrainCenter = t.transform.position + new Vector3(t.terrainData.size.x * 0.5f, 0f, t.terrainData.size.z * 0.5f);
            terrainCenter.y = t.SampleHeight(terrainCenter) + t.transform.position.y + 1.5f;
        }
        else if (Physics.Raycast(terrainCenter + Vector3.up * 500f, Vector3.down, out RaycastHit hit, 1000f))
        {
            terrainCenter.y = hit.point.y + 1.5f;
        }
        else
        {
            terrainCenter.y += 5f;
        }

        destinationPoint.position = terrainCenter;

        portalRenderTexture = new RenderTexture(1024, 1024, 16);
        GameObject camObj = new GameObject("Portal_Destination_ViewCam");
        camObj.transform.SetParent(destinationPoint);
        camObj.transform.localPosition = new Vector3(0f, 1.8f, 0.5f);
        camObj.transform.localRotation = Quaternion.identity;

        portalViewCamera = (Camera)camObj.AddComponent(typeof(Camera));
        portalViewCamera.targetTexture = portalRenderTexture;
        portalViewCamera.fieldOfView = 65f;
        portalViewCamera.nearClipPlane = 0.3f;
        portalViewCamera.farClipPlane = 1000f;
    }

    void BuildRealisticPortalWindow()
    {
        GameObject portalRoot = new GameObject("Realistic_Environment_Portal");

        Vector3 spawnPos = actualCrusaderBody.position + actualCrusaderBody.forward * distanceInFrontOfCrusader;
        if (Physics.Raycast(spawnPos + Vector3.up * 50f, Vector3.down, out RaycastHit groundHit, 200f))
            spawnPos.y = groundHit.point.y;
        else
            spawnPos.y = actualCrusaderBody.position.y;

        portalRoot.transform.position = spawnPos;
        portalRoot.transform.rotation = Quaternion.LookRotation(actualCrusaderBody.forward, Vector3.up);

        // 1. Live Window Screen showing the next environment
        GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        screen.name = "Portal_Live_Window";
        screen.transform.SetParent(portalRoot.transform);
        screen.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        screen.transform.localRotation = Quaternion.identity;
        screen.transform.localScale = new Vector3(2.8f, 3.6f, 1f);

        MeshCollider quadCol = (MeshCollider)screen.GetComponent(typeof(MeshCollider));
        if (quadCol != null) Destroy(quadCol);

        Renderer screenRend = (Renderer)screen.GetComponent(typeof(Renderer));
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Unlit/Texture");
        Material windowMat = new Material(unlitShader);
        windowMat.mainTexture = portalRenderTexture;
        screenRend.material = windowMat;

        // 2. Dark Stone Archway + Thin Glowing Inner Rim
        Material darkStoneMat = CreateStoneMaterial(new Color(0.14f, 0.15f, 0.18f));
        Material innerRimMat = CreateGlowMaterial(frameGlowColor, frameGlowColor * 2.2f);

        // Outer Dark Stone Pillars
        CreatePillar(portalRoot.transform, "LeftStonePillar", new Vector3(-1.62f, 1.9f, 0f), new Vector3(0.32f, 3.9f, 0.5f), darkStoneMat);
        CreatePillar(portalRoot.transform, "RightStonePillar", new Vector3(1.62f, 1.9f, 0f), new Vector3(0.32f, 3.9f, 0.5f), darkStoneMat);
        CreatePillar(portalRoot.transform, "TopStoneArch", new Vector3(0f, 3.92f, 0f), new Vector3(3.75f, 0.32f, 0.55f), darkStoneMat);
        CreatePillar(portalRoot.transform, "BaseStoneStep", new Vector3(0f, 0.08f, 0f), new Vector3(3.8f, 0.16f, 0.75f), darkStoneMat);

        // Thin Glowing Energy Trim inside the Stone Frame
        CreatePillar(portalRoot.transform, "LeftEnergyRim", new Vector3(-1.42f, 1.9f, 0f), new Vector3(0.08f, 3.65f, 0.25f), innerRimMat);
        CreatePillar(portalRoot.transform, "RightEnergyRim", new Vector3(1.42f, 1.9f, 0f), new Vector3(0.08f, 3.65f, 0.25f), innerRimMat);
        CreatePillar(portalRoot.transform, "TopEnergyRim", new Vector3(0f, 3.72f, 0f), new Vector3(2.92f, 0.08f, 0.25f), innerRimMat);

        // 3. Soft Glowing Round Sparkles (No Blue Squares)
        AddSoftSparkleParticles(portalRoot.transform);

        // 4. Trigger Zone
        BoxCollider triggerCol = (BoxCollider)portalRoot.AddComponent(typeof(BoxCollider));
        triggerCol.isTrigger = true;
        triggerCol.center = new Vector3(0f, 1.9f, 0f);
        triggerCol.size = new Vector3(2.6f, 3.5f, 1.2f);

        Rigidbody rb = (Rigidbody)portalRoot.AddComponent(typeof(Rigidbody));
        rb.isKinematic = true;
        rb.useGravity = false;

        SamplePortalTrigger trigger = (SamplePortalTrigger)portalRoot.AddComponent(typeof(SamplePortalTrigger));
        trigger.Setup(this);
    }

    void CreatePillar(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = name;
        part.transform.SetParent(parent);
        part.transform.localPosition = localPos;
        part.transform.localRotation = Quaternion.identity;
        part.transform.localScale = scale;

        Renderer partRend = (Renderer)part.GetComponent(typeof(Renderer));
        if (partRend != null) partRend.material = mat;
    }

    Material CreateStoneMaterial(Color stoneColor)
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit");
        if (litShader == null) litShader = Shader.Find("Standard");
        Material mat = new Material(litShader);
        mat.color = stoneColor;
        mat.SetFloat("_Smoothness", 0.2f);
        return mat;
    }

    Material CreateGlowMaterial(Color baseColor, Color emissionColor)
    {
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Unlit/Color");
        Material mat = new Material(unlitShader);
        mat.color = baseColor;
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", emissionColor);
        return mat;
    }

    Texture2D GenerateSoftCircleTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float center = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
                float alpha = Mathf.Clamp01(1f - dist);
                alpha = alpha * alpha * alpha; // Smooth radial falloff
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        tex.Apply();
        return tex;
    }

    void AddSoftSparkleParticles(Transform parent)
    {
        GameObject fxObj = new GameObject("Portal_Soft_Sparkles");
        fxObj.transform.SetParent(parent);
        fxObj.transform.localPosition = new Vector3(0f, 1.9f, -0.1f);

        ParticleSystem ps = (ParticleSystem)fxObj.AddComponent(typeof(ParticleSystem));
        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(Color.white, frameGlowColor);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
        main.maxParticles = 140;

        var emission = ps.emission;
        emission.rateOverTime = 55f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(2.85f, 3.6f, 0.25f);

        // Fade sparkles smoothly in and out
        var colOverLife = ps.colorOverLifetime;
        colOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(frameGlowColor, 0.5f), new GradientColorKey(frameGlowColor, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) }
);
colOverLife.color = grad;
ParticleSystemRenderer psRend = (ParticleSystemRenderer)fxObj.GetComponent(typeof(ParticleSystemRenderer));
Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
if (particleShader == null) particleShader = Shader.Find("Particles/Standard Unlit");
if (particleShader != null && psRend != null)
{
Material pMat = new Material(particleShader);
pMat.mainTexture = GenerateSoftCircleTexture(64);
// Enable transparency blending in URP Particles/Unlit
pMat.SetFloat("_Surface", 1f);
pMat.SetFloat("_Blend", 2f); // Additive glow
pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
pMat.SetInt("_ZWrite", 0);
pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
pMat.renderQueue = 3000;
psRend.material = pMat;
}
}
void CreateTransitionOverlay()
{
GameObject canvasObj = new GameObject("Portal_Transition_Canvas");
Canvas canvas = (Canvas)canvasObj.AddComponent(typeof(Canvas));
canvas.renderMode = RenderMode.ScreenSpaceOverlay;
canvas.sortingOrder = 999;
GameObject imgObj = new GameObject("WarpFlash");
imgObj.transform.SetParent(canvasObj.transform);
screenFlashOverlay = (Image)imgObj.AddComponent(typeof(Image));
screenFlashOverlay.color = new Color(frameGlowColor.r, frameGlowColor.g, frameGlowColor.b, 0f);
screenFlashOverlay.raycastTarget = false;
RectTransform rt = screenFlashOverlay.rectTransform;
rt.anchorMin = Vector2.zero;
rt.anchorMax = Vector2.one;
rt.offsetMin = Vector2.zero;
rt.offsetMax = Vector2.zero;
}
public void OnPortalEntered(Collider other)
{
if (isTeleporting || Time.time - lastTeleportTime < 2.0f) return;
if (other.transform == crusader || other.transform.IsChildOf(crusader) ||
other.transform == actualCrusaderBody || other.transform.IsChildOf(actualCrusaderBody))
{
StartCoroutine(PlayPortalTransition());
}
}
IEnumerator PlayPortalTransition()
{
isTeleporting = true;
lastTeleportTime = Time.time;
Camera mainCam = Camera.main;
float startFOV = mainCam != null ? mainCam.fieldOfView : 60f;
float targetWarpFOV = startFOV + 28f;
float halfDuration = transitionDuration * 0.5f;
float elapsed = 0f;
while (elapsed < halfDuration)
{
elapsed += Time.deltaTime;
float t = Mathf.Clamp01(elapsed / halfDuration);
float smoothT = t * t;
if (mainCam != null)
mainCam.fieldOfView = Mathf.Lerp(startFOV, targetWarpFOV, smoothT);
if (screenFlashOverlay != null)
{
Color c = screenFlashOverlay.color;
c.a = smoothT;
screenFlashOverlay.color = c;
}
yield return null;
}
CharacterController cc = (CharacterController)actualCrusaderBody.GetComponent(typeof(CharacterController));
if (cc != null) cc.enabled = false;
actualCrusaderBody.position = destinationPoint.position;
actualCrusaderBody.rotation = destinationPoint.rotation;
if (cc != null) cc.enabled = true;
if (wolf != null)
{
wolf.position = destinationPoint.position - destinationPoint.forward * 2.5f;
wolf.rotation = destinationPoint.rotation;
}
elapsed = 0f;
while (elapsed < halfDuration)
{
elapsed += Time.deltaTime;
float t = Mathf.Clamp01(elapsed / halfDuration);
float easeOutT = 1f - Mathf.Pow(1f - t, 3f);
if (mainCam != null)
mainCam.fieldOfView = Mathf.Lerp(targetWarpFOV, startFOV, easeOutT);
if (screenFlashOverlay != null)
{
Color c = screenFlashOverlay.color;
c.a = 1f - easeOutT;
screenFlashOverlay.color = c;
}
yield return null;
}
if (mainCam != null) mainCam.fieldOfView = startFOV;
isTeleporting = false;
}
void OnDestroy()
{
if (portalRenderTexture != null)
portalRenderTexture.Release();
}
}
public class SamplePortalTrigger : MonoBehaviour
{
private SamplePortalBuilder builder;
public void Setup(SamplePortalBuilder portalBuilder)
{
builder = portalBuilder;
}
private void OnTriggerEnter(Collider other)
{
if (builder != null)
builder.OnPortalEntered(other);
}
}