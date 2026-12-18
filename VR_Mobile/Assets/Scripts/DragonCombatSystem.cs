using System.Collections;
using UnityEngine;

public class DragonCombatSystem : MonoBehaviour
{
    public static DragonCombatSystem Instance;

    [Header("1. Characters")]
    public Transform crusader;
    public Transform wolf;

    [Header("2. Era Enemies (Desert = Dragons | Ice Age = Foe | Jurassic = Raptor)")]
    public Transform foeEnemy;
    public Transform raptorEnemy;
    public float enemySpawnDistanceFromPortal = 22.0f;
    public string currentEraName = "ANCIENT DESERT";

    [Header("3. Dragon & Fire Prefabs (Drag & Drop)")]
    public GameObject dragonPrefab;
    public GameObject fireAttackPrefab;
    public int dragonCount = 6;
    public float dragonScale = 0.5f;
    public float patrolHeight = 9.0f;
    public float chargeDiveHeight = 2.2f;
    public float orbitSpeed = 10f;
    public float chargeSpeed = 20f;
    public float fireInterval = 3.5f;
    public float fireSpeed = 26f;
    public Vector3 mouthLocalOffset = new Vector3(0f, 0.35f, 2.8f);

    [Header("4. Crusader Dual Attacks (Ctrl = Fire | Shift = Big Yellow Glow)")]
    public float attackSpawnForwardOffset = 0.55f;
    public float projectileSpeed = 36f;
    public float projectileRange = 65f;
    public float projectileHitRadius = 4.2f;
    public float crusaderAttackDamage = 40f;
    public Color yellowGlowColor = new Color(1f, 0.85f, 0.1f, 1f);
    public float maxHealth = 200f;

    [HideInInspector] public bool isFPVGunMode = false;
    [HideInInspector] public GameObject[] activeDragons;

    private Transform actualCrusaderBody;
    private float[] dragonAngles;
    private float[] dragonRadii;
    private float[] dragonAttackTimers;
    private bool[] dragonIsCharging;
    private bool[] dragonHasFiredOnCharge;
    private Vector3[] dragonChargeTargets;
    private bool[] dragonCollapsed;

    private float currentHealth = 200f;
    private int dragonsDefeated = 0;

    private Texture2D darkBoxTex;
    private Texture2D barBgTex;
    private Texture2D greenBarTex;
    private Texture2D cyanBarTex;
    private Texture2D redBarTex;
    private Texture2D portalSparkleTex;

    Texture2D MakeSolidTex(Color c)
    {
        Texture2D t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    void Awake()
    {
        Instance = this;
        darkBoxTex = MakeSolidTex(new Color(0.05f, 0.06f, 0.1f, 0.88f));
        barBgTex = MakeSolidTex(new Color(0.15f, 0.16f, 0.2f, 0.95f));
        greenBarTex = MakeSolidTex(new Color(0.15f, 0.88f, 0.45f, 1f));
        cyanBarTex = MakeSolidTex(new Color(0.2f, 0.78f, 1f, 1f));
        redBarTex = MakeSolidTex(new Color(0.95f, 0.22f, 0.22f, 1f));

        portalSparkleTex = new Texture2D(64, 64, TextureFormat.RGBA32, false);
        for (int y = 0; y != 64; y++)
        {
            for (int x = 0; x != 64; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(32f, 32f)) / 32f;
                float a = Mathf.Clamp01(1f - d);
                portalSparkleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a * a));
            }
        }
        portalSparkleTex.Apply();
    }

    public void TakeCrusaderDamage(float amount)
    {
        currentHealth = Mathf.Max(0f, currentHealth - amount);
    }

    void Start()
    {
        if (crusader != null)
        {
            crusader_movement mover = (crusader_movement)crusader.GetComponentInChildren(typeof(crusader_movement));
            CharacterController cc = (CharacterController)crusader.GetComponentInChildren(typeof(CharacterController));
            actualCrusaderBody = mover != null ? mover.transform : (cc != null ? cc.transform : crusader);
        }

        if (foeEnemy == null)
        {
            GameObject f = GameObject.Find("Foe_creature");
            if (f != null) foeEnemy = f.transform;
        }
        if (raptorEnemy == null)
        {
            RaptorHostileAI[] raptors = (RaptorHostileAI[])FindObjectsByType(typeof(RaptorHostileAI), FindObjectsSortMode.None);
            for (int i = 0; i != raptors.Length; i++)
            {
                if (raptors[i].gameObject.name.ToLower().Contains("raptor"))
                {
                    raptorEnemy = raptors[i].transform;
                    break;
                }
            }
        }

        currentHealth = maxHealth;
        OnEraChanged("ANCIENT DESERT");
    }

    void PlaceEnemyNearPortalExit(Transform enemy, Vector3 portalArrivalPos, Vector3 forwardDir)
    {
        if (enemy == null) return;

        Vector3 flatForward = new Vector3(forwardDir.x, 0f, forwardDir.z);
        if (flatForward.sqrMagnitude <= 0.01f) flatForward = Vector3.forward;
        flatForward.Normalize();

        Vector3 spawnSpot = portalArrivalPos + flatForward * enemySpawnDistanceFromPortal;

        RaycastHit[] hits = Physics.RaycastAll(new Vector3(spawnSpot.x, portalArrivalPos.y + 300f, spawnSpot.z), Vector3.down, 600f, ~0, QueryTriggerInteraction.Ignore);
        float bestGroundY = portalArrivalPos.y;
        bool foundGround = false;

        for (int i = 0; i != hits.Length; i++)
        {
            if (hits[i].transform == enemy || hits[i].transform.IsChildOf(enemy)) continue;
            if (actualCrusaderBody != null && (hits[i].transform == actualCrusaderBody || hits[i].transform.IsChildOf(actualCrusaderBody))) continue;

            if (!foundGround || hits[i].point.y > bestGroundY)
            {
                bestGroundY = hits[i].point.y;
                foundGround = true;
            }
        }

        spawnSpot.y = bestGroundY + 0.1f;

        enemy.gameObject.SetActive(true);
        enemy.position = spawnSpot;
        enemy.rotation = Quaternion.LookRotation(-flatForward);
    }

    public void OnEraChanged(string eraTitle)
    {
        currentEraName = eraTitle;
        string upper = eraTitle.ToUpper();

        if (upper.Contains("DESERT"))
        {
            SpawnChargingDragons();
            if (foeEnemy != null) foeEnemy.gameObject.SetActive(false);
            if (raptorEnemy != null) raptorEnemy.gameObject.SetActive(false);
        }
        else if (upper.Contains("ICE AGE"))
        {
            ClearAllDragons();
            if (raptorEnemy != null) raptorEnemy.gameObject.SetActive(false);
            if (actualCrusaderBody != null && foeEnemy != null)
                PlaceEnemyNearPortalExit(foeEnemy, actualCrusaderBody.position, actualCrusaderBody.forward);
        }
        else if (upper.Contains("JURASSIC"))
        {
            ClearAllDragons();
            if (foeEnemy != null) foeEnemy.gameObject.SetActive(false);
            if (actualCrusaderBody != null && raptorEnemy != null)
                PlaceEnemyNearPortalExit(raptorEnemy, actualCrusaderBody.position, actualCrusaderBody.forward);
        }
        else
        {
            ClearAllDragons();
        }
    }

    public void ClearAllDragons()
    {
        if (activeDragons != null)
        {
            for (int i = 0; i != activeDragons.Length; i++)
                if (activeDragons[i] != null) Destroy(activeDragons[i]);
        }
        activeDragons = null;
    }

    public void SpawnChargingDragons()
    {
        ClearAllDragons();
        if (dragonPrefab == null || actualCrusaderBody == null || dragonCount <= 0) return;

        activeDragons = new GameObject[dragonCount];
        dragonAngles = new float[dragonCount];
        dragonRadii = new float[dragonCount];
        dragonAttackTimers = new float[dragonCount];
        dragonIsCharging = new bool[dragonCount];
        dragonHasFiredOnCharge = new bool[dragonCount];
        dragonChargeTargets = new Vector3[dragonCount];
        dragonCollapsed = new bool[dragonCount];

        for (int i = 0; i != dragonCount; i++)
        {
            float angle = i * (Mathf.PI * 2f / dragonCount);
            float radius = Random.Range(24f, 38f);
            Vector3 spawnPos = actualCrusaderBody.position + new Vector3(Mathf.Cos(angle) * radius, patrolHeight, Mathf.Sin(angle) * radius);

            GameObject dragon = Instantiate(dragonPrefab, spawnPos, Quaternion.identity);
            dragon.transform.localScale = Vector3.one * dragonScale;

            BoxCollider box = (BoxCollider)dragon.GetComponent(typeof(BoxCollider));
            if (box == null) box = (BoxCollider)dragon.AddComponent(typeof(BoxCollider));
            box.size = new Vector3(7f, 6f, 9f);

            activeDragons[i] = dragon;
            dragonAngles[i] = angle;
            dragonRadii[i] = radius;
            dragonAttackTimers[i] = Random.Range(1.5f, fireInterval + i * 0.8f);
        }
    }

    void Update()
    {
        if (actualCrusaderBody != null)
            UpdateChargingDragonAI();
    }

    public void ReleaseCrusaderAttackAfterAnimation(int attackType)
    {
        if (actualCrusaderBody == null) return;

        GameObject nearest = GetNearestDragon(55f);
        Vector3 spawnPos = actualCrusaderBody.position + Vector3.up * 1.25f + actualCrusaderBody.forward * attackSpawnForwardOffset;
        Vector3 aimDir = nearest != null ? (nearest.transform.position - spawnPos).normalized : actualCrusaderBody.forward;

        StartCoroutine(LaunchParticleAttackRoutine(spawnPos, aimDir, attackType));
    }

    void AttachFirePrefab(Transform parent, float scaleMultiplier)
    {
        if (fireAttackPrefab == null || parent == null) return;
        GameObject vfx = Instantiate(fireAttackPrefab, parent);
        vfx.transform.localPosition = Vector3.zero;
        vfx.transform.localRotation = Quaternion.identity;
        vfx.transform.localScale = Vector3.one * scaleMultiplier;

        Component[] cols = vfx.GetComponentsInChildren(typeof(Collider));
        for (int i = 0; i != cols.Length; i++)
        {
            Collider c = cols[i] as Collider;
            if (c != null) c.enabled = false;
        }
    }

    void AttachProceduralSmokeAndSparks(Transform parent, float sizeScale)
    {
        GameObject smokeObj = new GameObject("Procedural_Smoke");
        smokeObj.transform.SetParent(parent, false);
        ParticleSystem smokePS = (ParticleSystem)smokeObj.AddComponent(typeof(ParticleSystem));
        var sMain = smokePS.main;
        sMain.startColor = new ParticleSystem.MinMaxGradient(new Color(0.25f, 0.25f, 0.28f, 0.65f), new Color(0.1f, 0.1f, 0.12f, 0.45f));
        sMain.startSize = new ParticleSystem.MinMaxCurve(0.6f * sizeScale, 1.35f * sizeScale);
        sMain.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 1.1f);
        sMain.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.1f);
        sMain.maxParticles = 140;

        var sEmission = smokePS.emission;
        sEmission.rateOverTime = 85f;
        var sShape = smokePS.shape;
        sShape.shapeType = ParticleSystemShapeType.Sphere;
        sShape.radius = 0.65f * sizeScale;

        ApplyParticleMat(smokeObj, false);

        GameObject sparkObj = new GameObject("Procedural_Sparks");
        sparkObj.transform.SetParent(parent, false);
        ParticleSystem sparkPS = (ParticleSystem)sparkObj.AddComponent(typeof(ParticleSystem));
        var spMain = sparkPS.main;
        spMain.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.35f, 1f), new Color(1f, 0.45f, 0.05f, 1f));
        spMain.startSize = new ParticleSystem.MinMaxCurve(0.08f * sizeScale, 0.22f * sizeScale);
        spMain.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 5.5f);
        spMain.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
        spMain.maxParticles = 220;

        var spEmission = sparkPS.emission;
        spEmission.rateOverTime = 150f;
        var spShape = sparkPS.shape;
        spShape.shapeType = ParticleSystemShapeType.Sphere;
        spShape.radius = 0.75f * sizeScale;

        ApplyParticleMat(sparkObj, true);
    }

    void AttachImmersiveYellowGlow(Transform parent)
    {
        string[] names = new string[] { "YellowGlow_Core", "YellowGlow_Aura" };
        float[] radii = new float[] { 1.65f, 2.2f };
        float[] rates = new float[] { 180f, 90f };

        for (int layer = 0; layer != 2; layer++)
        {
            GameObject obj = new GameObject(names[layer]);
            obj.transform.SetParent(parent, false);
            ParticleSystem ps = (ParticleSystem)obj.AddComponent(typeof(ParticleSystem));

            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.98f, 0.65f, 1f), yellowGlowColor);
            main.startSize = layer == 0 ? new ParticleSystem.MinMaxCurve(0.45f, 1.05f) : new ParticleSystem.MinMaxCurve(0.85f, 1.65f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 2.8f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.05f);
            main.maxParticles = 240;

            var emission = ps.emission;
            emission.rateOverTime = rates[layer];

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radii[layer];

            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(yellowGlowColor, 0.45f), new GradientColorKey(new Color(1f, 0.55f, 0.05f, 1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) }
            );
            col.color = grad;

            ApplyParticleMat(obj, true);
        }
    }

    void ApplyParticleMat(GameObject psObj, bool additive)
    {
        ParticleSystemRenderer rend = (ParticleSystemRenderer)psObj.GetComponent(typeof(ParticleSystemRenderer));
        Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
        if (pShader != null && rend != null)
        {
            Material m = new Material(pShader);
            m.mainTexture = portalSparkleTex;
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", additive ? (int)UnityEngine.Rendering.BlendMode.One : (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            rend.material = m;
        }
    }

    IEnumerator LaunchParticleAttackRoutine(Vector3 startPos, Vector3 direction, int attackType)
    {
        GameObject projObj = new GameObject(attackType == 1 ? "Crusader_CtrlFire" : "Crusader_ShiftYellowGlow");
        projObj.transform.position = startPos;
        projObj.transform.rotation = Quaternion.LookRotation(direction);

        if (attackType == 1)
        {
            AttachFirePrefab(projObj.transform, 1.5f);
            AttachProceduralSmokeAndSparks(projObj.transform, 1.2f);
        }
        else
        {
            AttachImmersiveYellowGlow(projObj.transform);
            AttachProceduralSmokeAndSparks(projObj.transform, 1.5f);
        }

        float traveled = 0f;
        while (traveled <= projectileRange)
        {
            float step = projectileSpeed * Time.deltaTime;
            projObj.transform.position += direction * step;
            traveled += step;

            if (activeDragons != null)
            {
                for (int i = 0; i != activeDragons.Length; i++)
                {
                    if (activeDragons[i] != null && !dragonCollapsed[i] &&
                        Vector3.Distance(projObj.transform.position, activeDragons[i].transform.position) <= projectileHitRadius)
                    {
                        CollapseDragon(activeDragons[i]);
                        Destroy(projObj, 0.4f);
                        yield break;
                    }
                }
            }

            RaptorHostileAI[] enemies = (RaptorHostileAI[])FindObjectsByType(typeof(RaptorHostileAI), FindObjectsSortMode.None);
            for (int i = 0; i != enemies.Length; i++)
            {
                if (enemies[i] != null && Vector3.Distance(projObj.transform.position, enemies[i].transform.position + Vector3.up * 1.2f) <= projectileHitRadius)
                {
                    float dmg = attackType == 2 ? crusaderAttackDamage * 1.4f : crusaderAttackDamage;
                    enemies[i].TakeDamage(dmg);
                    Destroy(projObj, 0.4f);
                    yield break;
                }
            }

            yield return null;
        }

        Destroy(projObj);
    }

    void UpdateChargingDragonAI()
    {
        if (activeDragons == null) return;
        Vector3 playerPos = actualCrusaderBody.position;

        for (int i = 0; i != activeDragons.Length; i++)
        {
            GameObject dragon = activeDragons[i];
            if (dragon == null || dragonCollapsed[i]) continue;

            if (!dragonIsCharging[i])
            {
                dragonAngles[i] += (orbitSpeed / Mathf.Max(dragonRadii[i], 10f)) * Time.deltaTime;
                Vector3 orbitPos = playerPos + new Vector3(Mathf.Cos(dragonAngles[i]) * dragonRadii[i], patrolHeight, Mathf.Sin(dragonAngles[i]) * dragonRadii[i]);
                Vector3 prev = dragon.transform.position;
                dragon.transform.position = Vector3.MoveTowards(prev, orbitPos, orbitSpeed * Time.deltaTime);

                Vector3 moveDir = (dragon.transform.position - prev).normalized;
                if (moveDir.sqrMagnitude > 0.001f)
                    dragon.transform.rotation = Quaternion.Slerp(dragon.transform.rotation, Quaternion.LookRotation(moveDir), 6f * Time.deltaTime);

                dragonAttackTimers[i] -= Time.deltaTime;
                if (dragonAttackTimers[i] <= 0f)
                {
                    dragonIsCharging[i] = true;
                    dragonHasFiredOnCharge[i] = false;
                    Vector3 flatDir = (playerPos - dragon.transform.position);
                    flatDir.y = 0f;
                    flatDir = flatDir.sqrMagnitude <= 0.01f ? Vector3.forward : flatDir.normalized;
                    dragonChargeTargets[i] = playerPos + flatDir * 14f + Vector3.up * chargeDiveHeight;
                }
            }
            else
            {
                dragon.transform.position = Vector3.MoveTowards(dragon.transform.position, dragonChargeTargets[i], chargeSpeed * Time.deltaTime);
                Vector3 toPlayer = (playerPos + Vector3.up * 1.4f) - dragon.transform.position;
                if (!dragonHasFiredOnCharge[i] && toPlayer.sqrMagnitude > 0.1f)
                    dragon.transform.rotation = Quaternion.Slerp(dragon.transform.rotation, Quaternion.LookRotation(toPlayer.normalized), 10f * Time.deltaTime);

                if (!dragonHasFiredOnCharge[i] && Vector3.Distance(dragon.transform.position, playerPos) <= 16f)
                {
                    dragonHasFiredOnCharge[i] = true;
                    Vector3 mouthPos = dragon.transform.TransformPoint(mouthLocalOffset);
                    Vector3 fireDir = ((playerPos + Vector3.up * 1.2f) - mouthPos).normalized;
                    StartCoroutine(EmitDragonMouthFire(mouthPos, fireDir));
                }

                if (Vector3.Distance(dragon.transform.position, dragonChargeTargets[i]) <= 1.5f)
                {
                    dragonIsCharging[i] = false;
                    dragonAttackTimers[i] = fireInterval + Random.Range(0.5f, 2.0f);
                }
            }
        }
    }

    IEnumerator EmitDragonMouthFire(Vector3 mouthPos, Vector3 dir)
    {
        GameObject fireRoot = new GameObject("Dragon_MouthFire");
        fireRoot.transform.position = mouthPos;
        fireRoot.transform.rotation = Quaternion.LookRotation(dir);

        AttachFirePrefab(fireRoot.transform, 1.0f);
        AttachProceduralSmokeAndSparks(fireRoot.transform, 0.9f);

        float timer = 0f;
        while (timer <= 4.5f && fireRoot != null)
        {
            timer += Time.deltaTime;
            fireRoot.transform.position += dir * fireSpeed * Time.deltaTime;

            if (actualCrusaderBody != null && Vector3.Distance(fireRoot.transform.position, actualCrusaderBody.position + Vector3.up * 1.2f) <= 1.8f)
            {
                TakeCrusaderDamage(8f);
                Destroy(fireRoot);
                yield break;
            }
            yield return null;
        }

        if (fireRoot != null) Destroy(fireRoot);
    }

    public void CollapseDragon(GameObject dragon)
    {
        if (dragon == null || activeDragons == null) return;
        for (int i = 0; i != activeDragons.Length; i++)
        {
            if (activeDragons[i] == dragon && !dragonCollapsed[i])
            {
                dragonCollapsed[i] = true;
                dragonsDefeated++;

                Component[] cols = dragon.GetComponentsInChildren(typeof(Collider));
                for (int j = 0; j != cols.Length; j++)
                {
                    Collider c = cols[j] as Collider;
                    if (c != null) c.enabled = false;
                }

                Rigidbody rb = (Rigidbody)dragon.GetComponent(typeof(Rigidbody));
                if (rb == null) rb = (Rigidbody)dragon.AddComponent(typeof(Rigidbody));
                rb.useGravity = true;
                rb.isKinematic = false;
                rb.AddTorque(new Vector3(Random.Range(-60f, 60f), Random.Range(-60f, 60f), Random.Range(-60f, 60f)), ForceMode.Impulse);
                Destroy(dragon, 3.5f);
                break;
            }
        }
    }

    public GameObject GetNearestDragon(float maxRange)
    {
        if (actualCrusaderBody == null || activeDragons == null) return null;
        GameObject closest = null;
        float minDist = maxRange;
        for (int i = 0; i != activeDragons.Length; i++)
        {
            if (activeDragons[i] != null && !dragonCollapsed[i])
            {
                float dist = Vector3.Distance(actualCrusaderBody.position, activeDragons[i].transform.position);
                if (dist <= minDist) { minDist = dist; closest = activeDragons[i]; }
            }
        }
        return closest;
    }

    void DrawHealthBar(float x, float y, float width, float height, float current, float max, Texture2D fillTex, string label, GUIStyle textStyle)
    {
        float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
        GUI.Label(new Rect(x, y - 20f, width, 20f), $"<b>{label}: {current:F0} / {max:F0}</b>", textStyle);
        GUI.DrawTexture(new Rect(x, y, width, height), barBgTex);
        if (ratio > 0f)
            GUI.DrawTexture(new Rect(x + 2f, y + 2f, (width - 4f) * ratio, height - 4f), fillTex);
    }

    void OnGUI()
    {
        GUIStyle boxStyle = new GUIStyle(GUI.skin.box);
        boxStyle.normal.background = darkBoxTex;

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.richText = true;
        labelStyle.fontSize = 14;
        labelStyle.normal.textColor = Color.white;

        // Top-Left HUD: Era, Controls & Live Crusader + Wolf Health Bars
        GUI.Box(new Rect(15, 15, 345, 165), "", boxStyle);
        GUI.Label(new Rect(25, 20, 325, 22), "<b><color=#FFD700>[Ctrl] Fire | [Shift] Yellow Glow | [V] Wolf</color></b>", labelStyle);
        GUI.Label(new Rect(25, 42, 325, 22), $"Era: <b>{currentEraName}</b> | Dragons Slain: <b>{dragonsDefeated}</b>", labelStyle);

        DrawHealthBar(25f, 86f, 320f, 16f, currentHealth, maxHealth, greenBarTex, "<color=#00FF88>CRUSADER HEALTH</color>", labelStyle);

        float wolfCur = WolfFollow.Instance != null ? WolfFollow.Instance.currentHealth : 150f;
        float wolfMax = WolfFollow.Instance != null ? WolfFollow.Instance.maxHealth : 150f;
        DrawHealthBar(25f, 128f, 320f, 16f, wolfCur, wolfMax, cyanBarTex, "<color=#33CCFF>WOLF COMPANION HEALTH</color>", labelStyle);

        // Top-Right HUD: Live Engaged Enemy Health Bar (Shows whenever an enemy is engaged in combat)
        RaptorHostileAI activeEnemy = null;
        RaptorHostileAI[] enemies = (RaptorHostileAI[])FindObjectsByType(typeof(RaptorHostileAI), FindObjectsSortMode.None);
        for (int i = 0; i != enemies.Length; i++)
        {
            if (enemies[i] != null && enemies[i].gameObject.activeInHierarchy && !enemies[i].IsDead() && enemies[i].isEngagedInCombat)
            {
                activeEnemy = enemies[i];
                break;
            }
        }

        if (activeEnemy != null)
        {
            float boxW = 340f;
            float boxX = Screen.width - boxW - 15f;
            GUI.Box(new Rect(boxX, 15, boxW, 72), "", boxStyle);
            DrawHealthBar(boxX + 15f, 52f, boxW - 30f, 18f, activeEnemy.currentHealth, activeEnemy.maxHealth, redBarTex, $"<color=#FF5555>{activeEnemy.enemyDisplayName}</color>", labelStyle);
        }
    }
}
