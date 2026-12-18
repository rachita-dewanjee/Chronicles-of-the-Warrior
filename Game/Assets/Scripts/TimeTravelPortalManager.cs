using System.Collections;
using UnityEngine;
using UnityEngine.UI;

public class TimeTravelPortalManager : MonoBehaviour
{
    [Header("Characters")]
    public Transform crusader; // Drag Crusader tank_prefab here
    public Transform wolf;     // Drag Wolf_URP here

    [Header("Environments (Terrains)")]
    public Transform homeDesertTerrain; // Drag Terrain here
    public Transform iceAgeTerrain;     // Drag Snow_mountain here
    public Transform jurassicTerrain;   // Drag Terrain (1) or Terrain (2) here

    [Header("Optional Custom Return Spawn")]
    public Transform customDesertReturnPoint; // Leave empty to auto-find flattest smooth desert spot

    [Header("Cinematic Era Titles")]
    public string iceAgeTitle = "ICE AGE";
    public string iceAgeYear = "20,000 BC";
    public string jurassicTitle = "JURASSIC ERA";
    public string jurassicYear = "150,000,000 BC";
    public string homeTitle = "ANCIENT DESERT";
    public string homeYear = "1200 AD";

    [Header("Portal Placement & Timing")]
    public float distanceAhead = 6.5f;
    public float spacingBetweenPortals = 5.5f;
    public float warpDuration = 0.9f;

    private Transform actualCrusaderBody;
    private Image screenFlashOverlay;
    private CanvasGroup eraBannerGroup;
    private Text eraTitleText;
    private Text eraYearText;
    private bool isTeleporting = false;
    private float lastTeleportTime = -5f;

    void Start()
    {
        if (crusader == null)
        {
            Debug.LogWarning("TimeTravelPortalManager: Assign Crusader tank_prefab in the Inspector!");
            return;
        }

        crusader_movement mover = (crusader_movement)crusader.GetComponentInChildren(typeof(crusader_movement));
        CharacterController cc = (CharacterController)crusader.GetComponentInChildren(typeof(CharacterController));

        if (mover != null) actualCrusaderBody = mover.transform;
        else if (cc != null) actualCrusaderBody = cc.transform;
        else actualCrusaderBody = crusader;

        CreateCinematicUI();

        // Find the smoothest, flattest spot on the desert terrain for returning home
        Vector3 homeSpawn = customDesertReturnPoint != null
            ? customDesertReturnPoint.position
            : FindSmoothFlatPointOnTerrain(homeDesertTerrain, actualCrusaderBody.position);

        Vector3 iceAgeSpawn = FindSmoothFlatPointOnTerrain(iceAgeTerrain, new Vector3(500f, 0f, 500f));
        Vector3 jurassicSpawn = FindSmoothFlatPointOnTerrain(jurassicTerrain, new Vector3(-500f, 0f, 500f));

        Vector3 forward = actualCrusaderBody.forward;
        Vector3 right = actualCrusaderBody.right;
        Vector3 baseHubPos = actualCrusaderBody.position + forward * distanceAhead;

        // 1. Left Portal -> Ice Age
        if (iceAgeTerrain != null)
        {
            Vector3 leftPortalPos = baseHubPos - right * (spacingBetweenPortals * 0.5f);
            BuildPortal(
                "Portal_To_IceAge",
                leftPortalPos,
                Quaternion.LookRotation(forward, Vector3.up),
                iceAgeSpawn,
                new Color(0.15f, 0.82f, 1f, 1f),
                iceAgeTitle,
                iceAgeYear
            );

            // Return Portal inside Ice Age -> Smooth Desert Spot
            BuildPortal(
                "ReturnPortal_From_IceAge",
                iceAgeSpawn + Vector3.forward * 8f,
                Quaternion.LookRotation(Vector3.forward, Vector3.up),
                homeSpawn,
                new Color(1f, 0.65f, 0.15f, 1f),
                homeTitle,
                homeYear
            );
        }

        // 2. Right Portal -> Jurassic Era
        if (jurassicTerrain != null)
        {
            Vector3 rightPortalPos = baseHubPos + right * (spacingBetweenPortals * 0.5f);
            BuildPortal(
                "Portal_To_Jurassic",
                rightPortalPos,
                Quaternion.LookRotation(forward, Vector3.up),
                jurassicSpawn,
                new Color(0.2f, 0.95f, 0.4f, 1f),
                jurassicTitle,
                jurassicYear
            );

            // Return Portal inside Jurassic Era -> Smooth Desert Spot
            BuildPortal(
                "ReturnPortal_From_Jurassic",
                jurassicSpawn + Vector3.forward * 8f,
                Quaternion.LookRotation(Vector3.forward, Vector3.up),
                homeSpawn,
                new Color(1f, 0.65f, 0.15f, 1f),
                homeTitle,
                homeYear
            );
        }
    }

    Vector3 FindSmoothFlatPointOnTerrain(Transform terrainObj, Vector3 fallback)
    {
        if (terrainObj == null) return fallback;

        Terrain t = (Terrain)terrainObj.GetComponentInChildren(typeof(Terrain));
        if (t != null && t.terrainData != null)
        {
            TerrainData data = t.terrainData;
            Vector3 tPos = t.transform.position;

            // Sample a grid across the middle 60% of the terrain to find the lowest slope (flattest area)
            float bestSteepness = float.MaxValue;
            Vector3 bestWorldPos = tPos + new Vector3(data.size.x * 0.5f, 0f, data.size.z * 0.5f);
            bestWorldPos.y = t.SampleHeight(bestWorldPos) + tPos.y;

            int gridSteps = 12;
            for (int ix = 2; ix <= gridSteps - 2; ix++)
            {
                for (int iz = 2; iz <= gridSteps - 2; iz++)
                {
                    float normX = (float)ix / gridSteps;
                    float normZ = (float)iz / gridSteps;

                    float steepness = data.GetSteepness(normX, normZ);
                    if (steepness < bestSteepness)
                    {
                        bestSteepness = steepness;
                        float worldX = tPos.x + normX * data.size.x;
                        float worldZ = tPos.z + normZ * data.size.z;
                        float worldY = t.SampleHeight(new Vector3(worldX, 0f, worldZ)) + tPos.y;
                        bestWorldPos = new Vector3(worldX, worldY, worldZ);
                    }
                }
            }

            return bestWorldPos + Vector3.up * 0.15f;
        }

        // Fallback raycast if terrain uses a custom mesh
        Vector3 rayStart = terrainObj.position + Vector3.up * 500f;
        if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 1000f, ~0, QueryTriggerInteraction.Ignore))
        {
            return hit.point + Vector3.up * 0.15f;
        }

        return terrainObj.position + Vector3.up * 1f;
    }

    void BuildPortal(string portalName, Vector3 desiredPos, Quaternion rotation, Vector3 destinationPos, Color glowColor, string eraTitle, string eraYear)
    {
        if (Physics.Raycast(desiredPos + Vector3.up * 80f, Vector3.down, out RaycastHit groundHit, 250f, ~0, QueryTriggerInteraction.Ignore))
            desiredPos.y = groundHit.point.y;

        GameObject portalRoot = new GameObject(portalName);
        portalRoot.transform.position = desiredPos;
        portalRoot.transform.rotation = rotation;

        RenderTexture rt = new RenderTexture(768, 768, 16);
        GameObject camObj = new GameObject(portalName + "_PreviewCam");
        camObj.transform.SetParent(portalRoot.transform);
        camObj.transform.position = destinationPos + Vector3.up * 2.2f + Vector3.forward * 1.5f;
        camObj.transform.rotation = Quaternion.Euler(6f, 0f, 0f);

        Camera viewCam = (Camera)camObj.AddComponent(typeof(Camera));
        viewCam.targetTexture = rt;
        viewCam.fieldOfView = 65f;
        viewCam.nearClipPlane = 0.3f;
        viewCam.farClipPlane = 1000f;

        GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
        screen.name = "LivePreviewWindow";
        screen.transform.SetParent(portalRoot.transform);
        screen.transform.localPosition = new Vector3(0f, 1.9f, 0f);
        screen.transform.localRotation = Quaternion.identity;
        screen.transform.localScale = new Vector3(2.8f, 3.6f, 1f);

        MeshCollider mc = (MeshCollider)screen.GetComponent(typeof(MeshCollider));
        if (mc != null) Destroy(mc);

        Renderer screenRend = (Renderer)screen.GetComponent(typeof(Renderer));
        Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
        if (unlitShader == null) unlitShader = Shader.Find("Unlit/Texture");
        Material winMat = new Material(unlitShader);
        winMat.mainTexture = rt;
        screenRend.material = winMat;

        Material stoneMat = CreateStoneMaterial(new Color(0.14f, 0.15f, 0.18f));
        Material rimMat = CreateGlowMaterial(glowColor, glowColor * 2.2f);

        CreatePart(portalRoot.transform, "LeftStone", new Vector3(-1.62f, 1.9f, 0f), new Vector3(0.32f, 3.9f, 0.5f), stoneMat);
        CreatePart(portalRoot.transform, "RightStone", new Vector3(1.62f, 1.9f, 0f), new Vector3(0.32f, 3.9f, 0.5f), stoneMat);
        CreatePart(portalRoot.transform, "TopStone", new Vector3(0f, 3.92f, 0f), new Vector3(3.75f, 0.32f, 0.55f), stoneMat);
        CreatePart(portalRoot.transform, "BaseStep", new Vector3(0f, 0.08f, 0f), new Vector3(3.8f, 0.16f, 0.75f), stoneMat);

        CreatePart(portalRoot.transform, "LeftRim", new Vector3(-1.42f, 1.9f, 0f), new Vector3(0.08f, 3.65f, 0.25f), rimMat);
        CreatePart(portalRoot.transform, "RightRim", new Vector3(1.42f, 1.9f, 0f), new Vector3(0.08f, 3.65f, 0.25f), rimMat);
        CreatePart(portalRoot.transform, "TopRim", new Vector3(0f, 3.72f, 0f), new Vector3(2.92f, 0.08f, 0.25f), rimMat);

        AddSoftSparkles(portalRoot.transform, glowColor);

        BoxCollider triggerCol = (BoxCollider)portalRoot.AddComponent(typeof(BoxCollider));
        triggerCol.isTrigger = true;
        triggerCol.center = new Vector3(0f, 1.9f, 0f);
        triggerCol.size = new Vector3(2.6f, 3.5f, 1.2f);

        Rigidbody rb = (Rigidbody)portalRoot.AddComponent(typeof(Rigidbody));
        rb.isKinematic = true;
        rb.useGravity = false;

TimePortalTrigger trigger = (TimePortalTrigger)portalRoot.AddComponent(typeof(TimePortalTrigger));
trigger.Initialize(this, destinationPos, glowColor, eraTitle, eraYear);
}
void CreatePart(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
{
GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
part.name = name;
part.transform.SetParent(parent);
part.transform.localPosition = localPos;
part.transform.localRotation = Quaternion.identity;
part.transform.localScale = scale;
Renderer r = (Renderer)part.GetComponent(typeof(Renderer));
if (r != null) r.material = mat;
}
Material CreateStoneMaterial(Color c)
{
Shader s = Shader.Find("Universal Render Pipeline/Lit");
if (s == null) s = Shader.Find("Standard");
Material m = new Material(s);
m.color = c;
m.SetFloat("_Smoothness", 0.2f);
return m;
}
Material CreateGlowMaterial(Color baseColor, Color emission)
{
Shader s = Shader.Find("Universal Render Pipeline/Unlit");
if (s == null) s = Shader.Find("Unlit/Color");
Material m = new Material(s);
m.color = baseColor;
m.EnableKeyword("_EMISSION");
m.SetColor("_EmissionColor", emission);
return m;
}
Texture2D GenerateCircleTexture(int size)
{
Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
float center = size * 0.5f;
for (int y = 0; y < size; y++)
{
for (int x = 0; x < size; x++)
{
float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center)) / center;
float alpha = Mathf.Clamp01(1f - dist);
alpha = alpha * alpha * alpha;
tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
}
}
tex.Apply();
return tex;
}
void AddSoftSparkles(Transform parent, Color glowColor)
{
GameObject fxObj = new GameObject("SoftSparkles");
fxObj.transform.SetParent(parent);
fxObj.transform.localPosition = new Vector3(0f, 1.9f, -0.1f);
ParticleSystem ps = (ParticleSystem)fxObj.AddComponent(typeof(ParticleSystem));
var main = ps.main;
main.startColor = new ParticleSystem.MinMaxGradient(Color.white, glowColor);
main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
main.maxParticles = 100;
var emission = ps.emission;
emission.rateOverTime = 45f;
var shape = ps.shape;
shape.shapeType = ParticleSystemShapeType.Box;
shape.scale = new Vector3(2.85f, 3.6f, 0.25f);
var colOverLife = ps.colorOverLifetime;
colOverLife.enabled = true;
Gradient grad = new Gradient();
grad.SetKeys(
new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(glowColor, 0.5f), new GradientColorKey(glowColor, 1f) },
new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) }
);
colOverLife.color = grad;
ParticleSystemRenderer psRend = (ParticleSystemRenderer)fxObj.GetComponent(typeof(ParticleSystemRenderer));
Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
if (pShader == null) pShader = Shader.Find("Particles/Standard Unlit");
if (pShader != null && psRend != null)
{
Material pMat = new Material(pShader);
pMat.mainTexture = GenerateCircleTexture(64);
pMat.SetFloat("_Surface", 1f);
pMat.SetFloat("_Blend", 2f);
pMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
pMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
pMat.SetInt("_ZWrite", 0);
pMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
pMat.renderQueue = 3000;
psRend.material = pMat;
}
}
void CreateCinematicUI()
{
GameObject canvasObj = new GameObject("Cinematic_TimeTravel_Canvas");
Canvas canvas = (Canvas)canvasObj.AddComponent(typeof(Canvas));
canvas.renderMode = RenderMode.ScreenSpaceOverlay;
canvas.sortingOrder = 1000;
CanvasScaler scaler = (CanvasScaler)canvasObj.AddComponent(typeof(CanvasScaler));
scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
scaler.referenceResolution = new Vector2(1920, 1080);
GameObject flashObj = new GameObject("WarpFlash");
flashObj.transform.SetParent(canvasObj.transform);
screenFlashOverlay = (Image)flashObj.AddComponent(typeof(Image));
screenFlashOverlay.color = new Color(1f, 1f, 1f, 0f);
screenFlashOverlay.raycastTarget = false;
RectTransform flashRT = screenFlashOverlay.rectTransform;
flashRT.anchorMin = Vector2.zero;
flashRT.anchorMax = Vector2.one;
flashRT.offsetMin = Vector2.zero;
flashRT.offsetMax = Vector2.zero;
GameObject bannerObj = new GameObject("EraTitleBanner");
bannerObj.transform.SetParent(canvasObj.transform);
eraBannerGroup = (CanvasGroup)bannerObj.AddComponent(typeof(CanvasGroup));
eraBannerGroup.alpha = 0f;
eraBannerGroup.blocksRaycasts = false;
RectTransform bannerRT = (RectTransform)bannerObj.AddComponent(typeof(RectTransform));
bannerRT.anchorMin = new Vector2(0.5f, 0.72f);
bannerRT.anchorMax = new Vector2(0.5f, 0.72f);
bannerRT.sizeDelta = new Vector2(900f, 180f);
bannerRT.anchoredPosition = Vector2.zero;
Font defaultFont = (Font)Resources.GetBuiltinResource(typeof(Font), "LegacyRuntime.ttf");
if (defaultFont == null) defaultFont = (Font)Resources.GetBuiltinResource(typeof(Font), "Arial.ttf");
GameObject titleObj = new GameObject("EraTitle");
titleObj.transform.SetParent(bannerObj.transform);
eraTitleText = (Text)titleObj.AddComponent(typeof(Text));
eraTitleText.font = defaultFont;
eraTitleText.fontSize = 68;
eraTitleText.fontStyle = FontStyle.Bold;
eraTitleText.alignment = TextAnchor.MiddleCenter;
eraTitleText.color = Color.white;
Shadow titleShadow = (Shadow)titleObj.AddComponent(typeof(Shadow));
titleShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
titleShadow.effectDistance = new Vector2(3f, -3f);
RectTransform titleRT = eraTitleText.rectTransform;
titleRT.anchorMin = new Vector2(0f, 0.42f);
titleRT.anchorMax = new Vector2(1f, 1f);
titleRT.offsetMin = Vector2.zero;
titleRT.offsetMax = Vector2.zero;
GameObject yearObj = new GameObject("EraYear");
yearObj.transform.SetParent(bannerObj.transform);
eraYearText = (Text)yearObj.AddComponent(typeof(Text));
eraYearText.font = defaultFont;
eraYearText.fontSize = 36;
eraYearText.alignment = TextAnchor.MiddleCenter;
eraYearText.color = new Color(0.85f, 0.95f, 1f, 1f);
Shadow yearShadow = (Shadow)yearObj.AddComponent(typeof(Shadow));
yearShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
yearShadow.effectDistance = new Vector2(2f, -2f);
RectTransform yearRT = eraYearText.rectTransform;
yearRT.anchorMin = new Vector2(0f, 0f);
yearRT.anchorMax = new Vector2(1f, 0.45f);
yearRT.offsetMin = Vector2.zero;
yearRT.offsetMax = Vector2.zero;
}
public void TriggerTimeWarp(Collider other, Vector3 destinationPos, Color flashColor, string title, string year)
{
if (isTeleporting || Time.time - lastTeleportTime < 2.2f) return;
if (other.transform == crusader || other.transform.IsChildOf(crusader) ||
other.transform == actualCrusaderBody || other.transform.IsChildOf(actualCrusaderBody))
{
StartCoroutine(ExecuteTimeWarpSequence(destinationPos, flashColor, title, year));
}
}
IEnumerator ExecuteTimeWarpSequence(Vector3 destinationPos, Color flashColor, string title, string year)
{
isTeleporting = true;
lastTeleportTime = Time.time;
Camera mainCam = Camera.main;
float startFOV = mainCam != null ? mainCam.fieldOfView : 60f;
float warpFOV = startFOV + 30f;
if (screenFlashOverlay != null)
screenFlashOverlay.color = new Color(flashColor.r, flashColor.g, flashColor.b, 0f);
float halfDuration = warpDuration * 0.5f;
float elapsed = 0f;
while (elapsed < halfDuration)
{
elapsed += Time.deltaTime;
float t = Mathf.Clamp01(elapsed / halfDuration);
float easeIn = t * t;
if (mainCam != null)
mainCam.fieldOfView = Mathf.Lerp(startFOV, warpFOV, easeIn);
if (screenFlashOverlay != null)
{
Color c = screenFlashOverlay.color;
c.a = easeIn;
screenFlashOverlay.color = c;
}
yield return null;
}
CharacterController cc = (CharacterController)actualCrusaderBody.GetComponent(typeof(CharacterController));
if (cc != null) cc.enabled = false;
actualCrusaderBody.position = destinationPos;
actualCrusaderBody.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
if (cc != null) cc.enabled = true;
if (wolf != null)
{
wolf.position = destinationPos + new Vector3(1.4f, 0f, 0.5f);
wolf.rotation = actualCrusaderBody.rotation;
}
elapsed = 0f;
while (elapsed < halfDuration)
{
elapsed += Time.deltaTime;
float t = Mathf.Clamp01(elapsed / halfDuration);
float easeOut = 1f - Mathf.Pow(1f - t, 3f);
if (mainCam != null)
mainCam.fieldOfView = Mathf.Lerp(warpFOV, startFOV, easeOut);
if (screenFlashOverlay != null)
{
Color c = screenFlashOverlay.color;
c.a = 1f - easeOut;
screenFlashOverlay.color = c;
}
yield return null;
}

     if (mainCam != null) mainCam.fieldOfView = startFOV;
     isTeleporting = false;

     if (DragonCombatSystem.Instance != null)
     {
         DragonCombatSystem.Instance.OnEraChanged(title);
     }

if (eraTitleText != null) eraTitleText.text = title;
if (eraYearText != null)
{
eraYearText.text = year;
eraYearText.color = Color.Lerp(Color.white, flashColor, 0.45f);
}
float fadeTime = 0.6f;
elapsed = 0f;
while (elapsed < fadeTime)
{
elapsed += Time.deltaTime;
if (eraBannerGroup != null) eraBannerGroup.alpha = Mathf.Clamp01(elapsed / fadeTime);
yield return null;
}
yield return new WaitForSeconds(2.4f);
elapsed = 0f;
while (elapsed < fadeTime)
{
elapsed += Time.deltaTime;
if (eraBannerGroup != null) eraBannerGroup.alpha = 1f - Mathf.Clamp01(elapsed / fadeTime);
yield return null;
}
if (eraBannerGroup != null) eraBannerGroup.alpha = 0f;
}
}
public class TimePortalTrigger : MonoBehaviour
{
private TimeTravelPortalManager manager;
private Vector3 destination;
private Color flashColor;
private string eraTitle;
private string eraYear;
public void Initialize(TimeTravelPortalManager mgr, Vector3 dest, Color color, string title, string year)
{
manager = mgr;
destination = dest;
flashColor = color;
eraTitle = title;
eraYear = year;
}
private void OnTriggerEnter(Collider other)
{
if (manager != null)
manager.TriggerTimeWarp(other, destination, flashColor, eraTitle, eraYear);
}
}