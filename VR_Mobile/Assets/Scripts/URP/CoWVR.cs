// VR for Chronicles of the Warrior (Meta Quest 3 over Link, OpenXR) - same camera and controls as our graveyard game.
// Creates itself; the desktop game is unchanged.
//  - First person: you ARE the knight. Your head moves the camera, his body is hidden (only his shadow stays).
//  - Your RIGHT HAND holds his sword: swing it for real to hit (a faster, fuller swing hits harder).
//  - Your LEFT HAND holds a shield: raise it in front of your face to block (or hold the left trigger).
//  - Swings feel heavy: sparks, steel clash, hit-stop and a strong buzz in your hand; getting hit flashes red and buzzes both hands.
//  - Left stick = move where you look (a comfort vignette darkens the edges while moving); click it = sprint
//  - Right stick left / right = snap turn 30 degrees; pull it back = dodge; click it = switch first person / third person (watch the knight fight, like on the laptop)
//  - RT = light attack   R grip = heavy attack   LT = block   L grip = mount / dismount the horse
//  - A = jump slam   B = kick   X = spin attack   Y = send the wolf (finale: pray)   Menu = pause
//  Health bars sit on your left wrist; menus (title, pause, controls) float in front of you (CoWVRHud.cs).
// No headset? Press F8 in Play mode for a desktop test: mouse = head, left click = sword swing, V (hold) = raise shield, Z / C = snap turn.
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

[DefaultExecutionOrder(-200)]
public class CoWVR : MonoBehaviour
{
    public static CoWVR Instance { get; private set; }
    public static bool Active { get; private set; }

    // read by KnightInput / WolfFollow / ChurchEnding
    public static Vector2 Move; public static bool Sprint, Block, Light, Heavy, Dodge, LockOn, Kick, JumpSlam, Spin, Mount, SendWolf, Pray;
    public static Transform LeftHand => Instance ? Instance.leftHand : null;
    public static Transform Head => Instance && Instance.cam ? Instance.cam.transform : null;
    public static Transform RightHand => Instance ? Instance.rightHand : null;
    public static Transform Knight => Instance ? Instance.knight : null;
    public static bool FirstPerson => Instance && Instance.firstPerson;
    public static Camera Cam => Instance ? Instance.cam : null;

    public float snapTurnDegrees = 30f;
    [Range(0f, 1f)] public float vignetteStrength = 0.6f;
    public float swingSpeed = 2.6f;       // m/s at the blade tip to count as a swing
    public float swingWindow = 0.25f;     // how long a swing can connect
    public float swingDamage = 24f;

    Transform rig, knight, rightHand, leftHand, swordHolder, swordTip, swordHilt, shield, shieldFace;
    Camera cam; ThirdPersonCamera tpc; KnightController kc; CharacterController kcc;
    float rigYaw, smoothY = float.NaN; bool sim, sprintToggle, snapArmed = true, dodgeArmed = true, firstPerson = true;
    float simYaw, simPitch, simSwingT = -1f, simGuard;
    Renderer[] knightRenderers; Transform swordSource; float swordLen = 1f;
    Vector3 prevTip; int lastSwordFrame = -10; float swingTimer, swingCooldown, peak; bool connected;
    bool guarding; Material shieldMat; Renderer vignette; Material vignetteMat; TrailRenderer trail;
    CoWVRHud hud; float lift; MeshRenderer shieldRenderer; CoWVRExtras extras; CoWVRCaptions captions; bool lastSamurai, handGripKnown; Transform copyT; Vector3 copyLP; Quaternion copyLR; Renderer[] pairSrc, pairDst; float attackW, rebuildAt = -1f; float weapScan; Renderer[] worldWeapons; Vector3 handSlide; int lastParts;
    GameObject rightHandMesh, leftHandMesh; bool handsTried; float lastHp = 1f, hurt; Animator knightAnim;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (Instance) return;
        var go = new GameObject("CoW VR");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<CoWVR>();
        if (!FindAnyObjectByType<VRInput>()) go.AddComponent<VRInput>();
    }

    void OnEnable() { Application.onBeforeRender += BeforeRender; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += OnBeginCam; }
    void OnDisable() { Application.onBeforeRender -= BeforeRender; UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= OnBeginCam; }
    // during a cutscene the knight is on the cinema screen, never around your own head in the headset
    void OnBeginCam(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera c)
    {
        if (!cine || !cineCam || (c != cineCam && c != cam)) return;
        var m = c == cineCam ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        if (knightRenderers != null) foreach (var r in knightRenderers) if (r) r.shadowCastingMode = m;
        var cf = knight ? knight.GetComponent<CharacterForm>() : null;
        if (cf && cf.SamuraiObj) foreach (var r in cf.SamuraiObj.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = m;
        if (worldWeapons != null) foreach (var r in worldWeapons) if (r && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)) r.shadowCastingMode = m;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.f8Key.wasPressedThisFrame && !VRInput.HeadsetPresent) sim = !sim;
        bool want = VRInput.HeadsetPresent || sim;
        if (want && !Active) Enter();
        if (!want && Active) Exit();
        if (!Active) { Clear(); return; }
        if (!knight || !cam || !rig) { if (!Find()) return; }

        bool menu = GameMenu.IsOpen;
        Clear();
        if (!menu)
        {
            // snap turn / dodge / recenter on the right stick
            Vector2 rs = VRInput.RightStick; int turn = 0;
            if (snapArmed && Mathf.Abs(rs.x) > 0.7f) { turn = rs.x > 0f ? 1 : -1; snapArmed = false; }
            if (Mathf.Abs(rs.x) < 0.3f) snapArmed = true;
            if (sim && kb != null) { if (kb.zKey.wasPressedThisFrame) turn = -1; if (kb.cKey.wasPressedThisFrame) turn = 1; }
            if (turn != 0) { rigYaw += turn * snapTurnDegrees; VRInput.Haptic(true, 0.15f, 0.03f); }
            if (dodgeArmed && rs.y < -0.75f && Mathf.Abs(rs.x) < 0.5f) { Dodge = true; dodgeArmed = false; }
            if (rs.y > -0.3f) dodgeArmed = true;
            if (VRInput.Down(VRInput.RStickClick) || (sim && kb != null && kb.tKey.wasPressedThisFrame))
            {
                SetFirstPerson(!firstPerson); VRInput.Haptic(true, 0.3f, 0.05f);
                if (!sim && VRInput.TryGetPose(XRNode.Head, out _, out Quaternion hr)) rigYaw = knight.eulerAngles.y - hr.eulerAngles.y;   // recenter too
            }

            Move = VRInput.LeftStick;
            if (VRInput.Down(VRInput.LStickClick)) sprintToggle = !sprintToggle;
            if (Move.sqrMagnitude < 0.04f) sprintToggle = false;
            Sprint = sprintToggle;
            Light = VRInput.Down(VRInput.RTrigger);
            Heavy = VRInput.Down(VRInput.RGrip);
            Block = VRInput.Held(VRInput.LTrigger) || guarding;
            Mount = VRInput.Down(VRInput.LGrip);
            JumpSlam = VRInput.Down(VRInput.A);
            Kick = VRInput.Down(VRInput.B);
            Spin = VRInput.Down(VRInput.X);
            SendWolf = Pray = VRInput.Down(VRInput.Y);
            if (sim && kb != null) { Move = new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.wKey.isPressed ? 1 : 0) - (kb.sKey.isPressed ? 1 : 0)); Sprint = kb.leftShiftKey.isPressed; }
        }
        if (!hud && cam) hud = CoWVRHud.Make(cam.transform);
        if (!extras) extras = new GameObject("VR Extras").AddComponent<CoWVRExtras>();
        if (!captions) captions = new GameObject("VR Captions").AddComponent<CoWVRCaptions>();

        // the knight moves relative to where you look
        if (tpc) tpc.SetYaw(cam.transform.eulerAngles.y, 1f);
    }

    public void LateTick()   // driven by CoWVRLate, after every other script has moved the camera this frame
    {
        if (!Active || !knight || !rig) return;
        float dt = Mathf.Max(Time.unscaledDeltaTime, 0.0001f);
        CineCheck();
        if (cine) { UpdateHead(); UpdateCinema(); } else PlaceRig();
        UpdateHead();
        UpdateHands(dt);
        MarkCam();
        bool play = !GameMenu.IsOpen && !KnightInput.Locked && firstPerson;
        UpdateShield(play);
        if (rebuildAt > 0f && Time.unscaledTime >= rebuildAt && kc && kc.BladeReady)
        {   rebuildAt = -1f; swordSource = kc.sword; lastParts = kc.sword ? kc.sword.GetComponentsInChildren<Renderer>(true).Length : 0; BuildSword();
            if (leftHandMesh) Destroy(leftHandMesh); if (rightHandMesh) Destroy(rightHandMesh); rightHandMesh = leftHandMesh = null; handsTried = false; }
        // what you hold always matches what he holds right now (knight sword / katana / naginata)
        if (pairSrc != null && pairDst != null)
            for (int i = 0; i < pairDst.Length && i < pairSrc.Length; i++) if (pairDst[i] && pairSrc[i]) pairDst[i].enabled = pairSrc[i].enabled && pairSrc[i].gameObject.activeInHierarchy;
        // the samurai has no shield
        if (shield && rightHand) shield.gameObject.SetActive(rightHand.gameObject.activeSelf && !CharacterForm.IsSamurai);
        // button attacks play the PC animation from your eyes: the weapon (with his gripping hand) follows his animated
        // swing relative to his head, then settles back into your controller
        if (copyT && kc && swordSource)
        {
            attackW = Mathf.MoveTowards(attackW, firstPerson && !cine && kc.Attacking ? 1f : 0f, dt * 7f);
            if (attackW > 0.001f)
            {
                var an = KnightAnim(); var hb = an ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                Vector3 hp = hb ? hb.position : knight.position + Vector3.up * 1.65f;
                Quaternion kInv = Quaternion.Inverse(Quaternion.Euler(0f, knight.eulerAngles.y, 0f)), cYaw = Quaternion.Euler(0f, cam.transform.eulerAngles.y, 0f);
                Vector3 tp = cam.transform.position + cYaw * (kInv * (swordSource.position - hp));
                Quaternion tr = cYaw * (kInv * swordSource.rotation);
                Vector3 hpW = swordHolder.TransformPoint(copyLP); Quaternion hrW = swordHolder.rotation * copyLR;
                float e = Mathf.SmoothStep(0f, 1f, attackW);
                copyT.SetPositionAndRotation(Vector3.Lerp(hpW, tp, e), Quaternion.Slerp(hrW, tr, e));
            }
            else { copyT.localPosition = copyLP; copyT.localRotation = copyLR; }
        }
        if (play) UpdateSword(dt); else { prevTip = swordTip ? rig.InverseTransformPoint(swordTip.position) : Vector3.zero; if (trail) trail.emitting = false; }
        UpdateVignette(dt);
        if (!swordSource && kc && (swordSource = kc.sword)) BuildSword();   // weapon appears after the knight's own setup
        if (kc && kc.BladeReady && (kc.sword != swordSource || CharacterForm.IsSamurai != lastSamurai || (kc.sword && kc.sword.GetComponentsInChildren<Renderer>(true).Length != lastParts)))
        {   // weapon switched or knight <-> samurai: rebuild what you hold
            if (CharacterForm.IsSamurai != lastSamurai) rebuildAt = Time.unscaledTime + 0.5f;
            lastSamurai = CharacterForm.IsSamurai; swordSource = kc.sword; lastParts = kc.sword ? kc.sword.GetComponentsInChildren<Renderer>(true).Length : 0; BuildSword();
            if (leftHandMesh) Destroy(leftHandMesh); if (rightHandMesh) Destroy(rightHandMesh); rightHandMesh = leftHandMesh = null; handsTried = false;
            foreach (Transform h in new[] { rightHand, leftHand }) if (h) foreach (Transform c in h) if (c.name.StartsWith("Cube")) c.gameObject.SetActive(true);
        }
        if (!handsTried && swordSource && kc.BladeReady) { handsTried = true; BuildHandMeshes(); SkinShield(); }
        // the knight's real weapons stay in his (hidden) hands: in first person they would swing through your view
        if ((weapScan -= dt) <= 0f || worldWeapons == null)
        {
            weapScan = 0.5f; var l = new System.Collections.Generic.List<Renderer>();
            foreach (var w in new[] { kc ? kc.sword : null, kc ? kc.StaffMeshT : null }) if (w) foreach (var r in w.GetComponentsInChildren<Renderer>(true)) if (!r.transform.IsChildOf(rig)) l.Add(r);
            worldWeapons = l.ToArray();
        }
        var wm = firstPerson && !cine ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        foreach (var r in worldWeapons) if (r && !(r is ParticleSystemRenderer) && !(r is TrailRenderer)) r.shadowCastingMode = wm;
        if (CharacterForm.IsSamurai && !cine)
        {   // the samurai body is a separate model: hide it in first person too (only its shadow stays)
            var cf = knight.GetComponent<CharacterForm>();
            if (cf && cf.SamuraiObj) foreach (var r in cf.SamuraiObj.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = firstPerson ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        }
        // getting hit: red flash at the edge of your view + both hands buzz
        if (kc) { float hp = kc.HealthFraction; if (hp < lastHp - 0.001f) { hurt = 1f; VRInput.Haptic(true, 0.8f, 0.18f); VRInput.Haptic(false, 0.8f, 0.18f); } lastHp = hp; }
        hurt = Mathf.MoveTowards(hurt, 0f, dt * 2.2f);
        if (!vrVol && Time.frameCount % 10 == 0) VRExposure(true);   // each new scene gets its own brightness lift
        if (tpc && tpc.enabled) tpc.enabled = false;   // cutscene scripts switch it back on when they end: in VR your head is the camera
        if (tpc) tpc.TickSlowMo();   // its slow-mo timer lives in its own update, which is off in VR
    }

    void BeforeRender()
    {
        if (!Active || !cam || !rig) return;
        CineCheck(); if (cine) { UpdateHead(); UpdateCinema(); }
        UpdateHead(); if (!sim) UpdateHands(0f);
        MarkCam();
    }

    // ---------------- cutscenes: the same camera shots as PC, seen from inside the headset
    // The game's cinematics move the camera themselves (boss intro, time skip, transformation, ending...). In VR we
    // notice that write and stand you at that camera: the shot's position and direction, your own head turning on
    // top. Hands, sword and HUD hide and the knight's body shows, exactly like watching the PC cutscene.
    bool cine; float cineGrace; Vector3 cinePos, ourCamPos; Quaternion cineRot, ourCamRot; float cineSeen, cineYaw0;
    void MarkCam() { ourCamPos = cam.transform.position; ourCamRot = cam.transform.rotation; cam.transform.hasChanged = false; }
    void CineCheck()
    {
        var ct = cam.transform;
        if (Time.unscaledTime < cineGrace) { MarkCam(); return; }
        bool wrote = ct.hasChanged && (cine || Vector3.Distance(ct.position, ourCamPos) > 0.35f || Quaternion.Angle(ct.rotation, ourCamRot) > 25f);
        if (GameMenu.IsOpen) wrote = false;
        if (wrote && (Vector3.Distance(ct.position, ourCamPos) > 0.0005f || Quaternion.Angle(ct.rotation, ourCamRot) > 0.05f || !cine))
        {
            cinePos = ct.position; cineRot = ct.rotation; cineSeen = Time.unscaledTime;
            if (!cine) { cine = true; cineYaw0 = HeadYaw(); anchored = false; CineLook(true); Debug.Log("[CoWVR] cutscene camera -> headset"); }
        }
        else if (MountedCombat.Active && !MountedCombat.Finished)
        {   // the horse duel races around the boss: watch it on the cinema screen (strike with RT) instead of being carried at a gallop
            if (!cine) { if (!wrote) { var kh = knight.position + Vector3.up * 2f - knight.forward * 3f; cinePos = kh; cineRot = Quaternion.LookRotation(knight.forward, Vector3.up); } cine = true; cineYaw0 = HeadYaw(); anchored = false; CineLook(true); Debug.Log("[CoWVR] horse duel -> fixed viewpoint"); }
            cineSeen = Time.unscaledTime;
            if (!ct.hasChanged) { cinePos = Vector3.Lerp(cinePos, knight.position + Vector3.up * 2f - knight.forward * 3f, 0.1f); cineRot = Quaternion.Slerp(cineRot, Quaternion.LookRotation(knight.forward, Vector3.up), 0.1f); }
        }
        else if (cine && Time.unscaledTime - cineSeen > (KnightInput.Locked || TransformationArrival.Playing ? 4f : 0.5f))
        { cine = false; CineLook(false); }
    }
    // VR cinema: the cutscene camera flies around (dolly, spiral, gallop) - that is a headache in a headset. So the
    // shot is filmed by a second camera and shown on a big screen in front of you, the world dims, and YOU stay still.
    Camera cineCam; RenderTexture cineRT; Transform cineScreen, cineDim; int cineMask0; bool cineOcc0; float cineDbg; CameraClearFlags cineClear0; Color cineBg0;
    // Comfort cutscenes: you stand still at the shot's viewpoint. Dolly / spiral / gallop motion inside a shot is
    // ignored (that is what makes VR users sick); only a real CUT (the shot camera jumps somewhere else) moves you,
    // instantly, like a film cut. Turn your head freely to follow the action.
    Vector3 anchorPos; float anchorYaw; bool anchored, horseMode; DarkKnightAI boss; float kdbgAt; bool occ0 = true;
    // Comfort cutscenes: you stand on the ground at normal eye height, 3.5-6 m from what the shot is about (the knight,
    // the boss, or both), on the same side as the film camera, facing it. Dolly / spiral / gallop motion inside a shot
    // never moves you; only a real cut (the shot moves to another side or subject) does, instantly, like a film cut.
    // your real head yaw inside the rig (tracking / test mouse), never the angle a cutscene script just wrote on the camera
    float HeadYaw()
    {
        if (sim) return simYaw;
        return VRInput.TryGetPose(XRNode.Head, out _, out Quaternion hr) ? hr.eulerAngles.y : 0f;
    }
    string KDbg()
    {
        int on = 0, so = 0, dis = 0; string first = "";
        if (knightRenderers != null) foreach (var r in knightRenderers) { if (!r) continue; if (!r.enabled || !r.gameObject.activeInHierarchy) dis++; else if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) so++; else { on++; if (first == "") first = r.name + "@" + r.bounds.center.ToString("F1") + " vis=" + r.isVisible + " occl=" + r.allowOcclusionWhenDynamic + " camOcc=" + cam.useOcclusionCulling + " camFwd=" + cam.transform.forward.ToString("F2") + " camPos=" + cam.transform.position.ToString("F1"); } }
        return "on=" + on + " shadowOnly=" + so + " off=" + dis + " " + first + " layer=" + (knight ? knight.gameObject.layer : -1) + " mask=" + cam.cullingMask;
    }
    void UpdateCinema()
    {
        if (!boss) boss = FindAnyObjectByType<DarkKnightAI>();
        if (knightRenderers != null) foreach (var kr in knightRenderers) if (kr && kr.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.On) kr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;   // a new scene's knight shows in the cutscene too
        if (rightHand && rightHand.gameObject.activeSelf) { rightHand.gameObject.SetActive(false); leftHand.gameObject.SetActive(false); shield.gameObject.SetActive(false); }
        bool horse = MountedCombat.Active && !MountedCombat.Finished;
        Vector3 kp = knight.position, bp = boss ? boss.transform.position : kp;
        Vector3 subject; float dMin, dMax;
        if (horse) { subject = (kp + bp) * 0.5f; dMin = 9f; dMax = 12f; }
        else
        {
            Vector3 f = cineRot * Vector3.forward;
            float ak = Vector3.Angle(f, kp + Vector3.up - cinePos), ab = boss ? Vector3.Angle(f, bp + Vector3.up - cinePos) : 999f;
            bool both = boss && (kp - bp).magnitude < 9f && ak < 40f && ab < 40f;
            subject = both ? (kp + bp) * 0.5f : ak <= ab ? kp : bp;
            dMin = both ? 5f : 3.5f; dMax = both ? 7f : 6f;
        }
        Vector3 side = cinePos - subject; side.y = 0f;
        if (horse || side.sqrMagnitude < 0.25f) { side = -knight.forward; side.y = 0f; }
        if (side.sqrMagnitude < 1e-4f) side = Vector3.back;
        float dist = Mathf.Clamp(new Vector2(cinePos.x - subject.x, cinePos.z - subject.z).magnitude, dMin, dMax);
        Vector3 eyeAt = subject + Vector3.up * 1.6f, dir = side.normalized;
        // never stand inside a wall / pillar / pew
        if (Physics.SphereCast(eyeAt, 0.25f, dir, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(knight) && !(boss && hit.transform.IsChildOf(boss.transform)))
            dist = Mathf.Max(1.8f, hit.distance - 0.3f);
        Vector3 want = subject + dir * dist; want.y = subject.y;
        float wantYaw = Quaternion.LookRotation(-dir, Vector3.up).eulerAngles.y;
        if (!anchored || horse != horseMode || (want - anchorPos).sqrMagnitude > (horse ? 14f * 14f : 3f * 3f) || Mathf.Abs(Mathf.DeltaAngle(wantYaw, anchorYaw)) > (horse ? 120f : 55f))
        { anchored = true; horseMode = horse; anchorPos = want; anchorYaw = wantYaw; kdbgAt = Time.unscaledTime + 1.5f; Debug.Log("[CoWVR] cut: subject=" + subject.ToString("F1") + " knight=" + kp.ToString("F1") + " boss=" + bp.ToString("F1") + " anchor=" + want.ToString("F1") + " yaw=" + wantYaw.ToString("F0") + " dist=" + dist.ToString("F1") + " cineYaw0=" + cineYaw0.ToString("F0") + " shot=" + cinePos.ToString("F1") + " krend=" + KDbg()); }   // first shot or a cut
        if (Time.unscaledTime > kdbgAt && kdbgAt > 0f) { kdbgAt = -1f; Debug.Log("[CoWVR] later: " + KDbg()); }
        var r = Quaternion.Euler(0f, anchorYaw - cineYaw0, 0f);
        Vector3 head = cam.transform.localPosition; head.y = 0f;
        rig.SetPositionAndRotation(anchorPos - r * head, r);
    }
    string RTPixel()
    {
        var prev = RenderTexture.active; RenderTexture.active = cineRT;
        var t = new Texture2D(1, 1); t.ReadPixels(new Rect(800, 450, 1, 1), 0, 0); t.Apply(); var c = t.GetPixel(0, 0);
        RenderTexture.active = prev; Destroy(t); return c.ToString();
    }
    void BuildCinema()
    {
        if (cineCam) return;
        cineRT = new RenderTexture(1600, 900, 24) { name = "VR Cinema" };
        var g = new GameObject("VR Cinema Camera"); cineCam = g.AddComponent<Camera>();
        cineCam.CopyFrom(cam); cineCam.stereoTargetEye = StereoTargetEyeMask.None; cineCam.targetTexture = cineRT;
        cineCam.fieldOfView = 50f; cineCam.nearClipPlane = 0.05f; cineCam.cullingMask = ~((1 << 31) | (1 << 30)); cineCam.depth = cam.depth - 1;
        var ad = cineCam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>() ?? g.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        ad.renderPostProcessing = true;
        // the screen
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "VR Cinema Screen";
        q.transform.SetParent(rig, false); q.transform.localScale = new Vector3(2.6f, 1.4625f, 1f);
        var sm = new Material(Shader.Find("Universal Render Pipeline/Unlit"));   // opaque: the camera's alpha must not hide the picture
        sm.SetTexture("_BaseMap", cineRT); sm.mainTexture = cineRT; sm.SetColor("_BaseColor", Color.white); sm.renderQueue = 3100;   // drawn in the transparent pass (layer 30 is in its mask), no blending
        var sr = q.GetComponent<Renderer>(); sr.allowOcclusionWhenDynamic = false; sr.sharedMaterial = sm; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cineScreen = q.transform; q.layer = 30;

    }
    void ShowCinema(bool on)
    {
        if (on)
        {
            BuildCinema(); cineDbg = Time.unscaledTime;
            // a fixed screen where you were looking: 3.4 m ahead at eye height, it never moves with the shot
            var h = cam.transform; var f = h.forward; f.y = 0f; if (f.sqrMagnitude < 1e-4f) f = rig.forward; f.Normalize();
            cineScreen.SetPositionAndRotation(h.position + f * 3.4f, Quaternion.LookRotation(f, Vector3.up));
            if (cineDim) cineDim.position = h.position;
        }
        if (on && cineMask0 == 0) { cineMask0 = cam.cullingMask; cineClear0 = cam.clearFlags; cineBg0 = cam.backgroundColor; cam.cullingMask = 1 << 30; cineOcc0 = cam.useOcclusionCulling; cam.useOcclusionCulling = false; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.01f, 0.01f, 0.015f); }
        if (!on && cineMask0 != 0) { cam.cullingMask = cineMask0 | (1 << 30); cam.useOcclusionCulling = cineOcc0; cam.clearFlags = cineClear0; cam.backgroundColor = cineBg0; cineMask0 = 0; }
        if (cineCam) cineCam.enabled = on;
        if (cineScreen) cineScreen.gameObject.SetActive(on);
        if (on && cineScreen) Debug.Log("[CoWVR] cinema screen at " + cam.transform.InverseTransformPoint(cineScreen.position).ToString("F2") + " active=" + cineScreen.gameObject.activeInHierarchy + " layer=" + cineScreen.gameObject.layer + " mask=" + cam.cullingMask + " rt=" + (cineCam && cineCam.targetTexture ? "ok" : "none") + " shader=" + cineScreen.GetComponent<Renderer>().sharedMaterial.shader.name);
        if (cineDim) cineDim.gameObject.SetActive(on);
    }
    void OnDestroy() { if (cineRT) cineRT.Release(); }

    void CineLook(bool on)
    {
        if (on)
        {
            if (knightRenderers != null) foreach (var r in knightRenderers) if (r) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var cf = knight ? knight.GetComponent<CharacterForm>() : null;
            if (cf && cf.SamuraiObj) foreach (var r in cf.SamuraiObj.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (rightHand) { rightHand.gameObject.SetActive(false); leftHand.gameObject.SetActive(false); shield.gameObject.SetActive(false); }
            if (hud) hud.gameObject.SetActive(false);
            if (extras) extras.gameObject.SetActive(false);
            if (cam) { occ0 = cam.useOcclusionCulling; cam.useOcclusionCulling = false; }   // baked occlusion hid the knight from the cutscene viewpoint
        }
        else
        {
            anchored = false; if (cam) cam.useOcclusionCulling = occ0;
            if (hud) hud.gameObject.SetActive(true);
            if (extras) extras.gameObject.SetActive(true);
            SetFirstPerson(firstPerson);
        }
    }
    public static bool InCutscene => Instance && Instance.cine;

    // ---------------- rig / head / hands
    void PlaceRig()
    {
        float feet = kcc ? kcc.bounds.min.y : knight.position.y;
        Vector3 p = knight.position; p.y = feet;
        if (!firstPerson)
        {   // third person: over the right shoulder, pulled in when a wall / pillar / horse is in the way
            Vector3 headP = p + Vector3.up * 1.6f, eye = p + Quaternion.Euler(0f, rigYaw, 0f) * new Vector3(0.45f, 0.4f, -2.6f) + Vector3.up * 1.65f, d = eye - headP;
            float dist = d.magnitude;
            foreach (var h in Physics.SphereCastAll(headP, 0.22f, d / dist, dist, ~0, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(knight) && h.distance > 0f && h.distance < dist && !h.rigidbody) dist = h.distance;
            p = headP + d.normalized * Mathf.Max(0.7f, dist) - Vector3.up * 1.65f;
        }
        if (!float.IsNaN(smoothY) && Mathf.Abs(p.y - smoothY) < 0.6f) p.y = smoothY = Mathf.Lerp(smoothY, p.y, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));   // no bobbing on bumpy ground
        else smoothY = p.y;
        rig.SetPositionAndRotation(p, Quaternion.Euler(0f, rigYaw, 0f));
    }

    void UpdateHead()
    {
        if (!cam) return;
        if (sim)
        {
            if (Mouse.current != null && !GameMenu.IsOpen) { var d = Mouse.current.delta.ReadValue() * 0.12f; simYaw += d.x; simPitch = Mathf.Clamp(simPitch - d.y, -70f, 70f); }
            cam.transform.localPosition = new Vector3(0f, 1.65f, 0f);
            cam.transform.localRotation = Quaternion.Euler(simPitch, simYaw, 0f);
            return;
        }
        if (VRInput.TryGetPose(XRNode.Head, out Vector3 p, out Quaternion r)) { lift = p.y < 0.7f ? 1.65f - p.y * 0f : 0f; p.y += lift; cam.transform.localPosition = p; cam.transform.localRotation = r; }   // no floor tracking (seated / device origin): lift to standing eye height
    }

    void UpdateHands(float dt)
    {
        if (!rightHand) return;
        if (!sim)
        {
            if (VRInput.TryGetPose(XRNode.RightHand, out Vector3 p, out Quaternion r)) { rightHand.localPosition = p + Vector3.up * lift; rightHand.localRotation = r; }
            if (VRInput.TryGetPose(XRNode.LeftHand, out p, out r)) { leftHand.localPosition = p + Vector3.up * lift; leftHand.localRotation = r; }
            return;
        }
        var h = cam.transform; Quaternion look = h.localRotation; var k = Keyboard.current; var m = Mouse.current;
        if (m != null && m.leftButton.wasPressedThisFrame && !GameMenu.IsOpen && simSwingT < 0f) simSwingT = 0f;   // left click = a swing
        Quaternion swingRot = Quaternion.identity; Vector3 swingOff = Vector3.zero;
        if (simSwingT >= 0f && dt > 0f)
        {
            simSwingT += dt / 0.22f; float s = Mathf.Clamp01(simSwingT);
            swingRot = Quaternion.Euler(Mathf.Lerp(-60f, 70f, s), Mathf.Lerp(35f, -40f, s), 0f);
            swingOff = new Vector3(Mathf.Lerp(0.15f, -0.25f, s), Mathf.Lerp(0.25f, -0.1f, s), 0f);
            if (simSwingT >= 1.4f) simSwingT = -1f;
        }
        rightHand.localPosition = h.localPosition + look * ((TestHandsUp ? new Vector3(0.12f, -0.12f, 0.3f) : new Vector3(0.3f, -0.42f, 0.34f)) + swingOff);
        rightHand.localRotation = look * swingRot * Quaternion.Euler(-38f, -12f, -20f);
        bool raise = k != null && k.vKey.isPressed && !GameMenu.IsOpen;
        if (dt > 0f) simGuard = Mathf.MoveTowards(simGuard, raise ? 1f : 0f, dt / 0.12f);
        if (TestHandsUp) { leftHand.localPosition = h.localPosition + look * new Vector3(-0.2f, -0.2f, 0.42f); leftHand.localRotation = look * Quaternion.Euler(-35f, 25f, 0f); return; }
        leftHand.localPosition = h.localPosition + look * Vector3.Lerp(new Vector3(-0.3f, -0.42f, 0.45f), new Vector3(-0.05f, -0.08f, 0.42f), simGuard);
        leftHand.localRotation = look * Quaternion.Slerp(Quaternion.Euler(-35f, 25f, 0f), Quaternion.Euler(0f, 0f, -90f), simGuard);
    }

    // ---------------- sword: real swings
    void UpdateSword(float dt)
    {
        if (!swordTip) return;
        Vector3 tipLocal = rig.InverseTransformPoint(swordTip.position);
        bool fresh = Time.frameCount - lastSwordFrame > 1; lastSwordFrame = Time.frameCount;
        float speed = fresh ? 0f : (tipLocal - prevTip).magnitude / dt; prevTip = tipLocal;
        if (trail) trail.emitting = speed > 1.6f;
        swingCooldown -= dt;
        if (speed > swingSpeed && swingCooldown <= 0f && swingTimer <= 0f) { swingTimer = swingWindow; swingCooldown = swingWindow + 0.15f; connected = false; peak = 0f; var sw = knight.GetComponent<KnightSfx>(); if (sw) sw.Swing(); VRInput.Haptic(true, 0.2f, 0.04f); }
        if (swingTimer <= 0f) return;
        swingTimer -= dt; peak = Mathf.Max(peak, speed);
        if (connected) return;
        float power = Mathf.InverseLerp(swingSpeed, swingSpeed + 4.5f, peak);
        Vector3 a = swordHilt.position, b = swordTip.position + rightHand.forward * 0.1f;
        foreach (var col in Physics.OverlapCapsule(a, b, 0.3f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (col.transform.IsChildOf(knight)) continue;
            var d = col.GetComponentInParent<IDamageable>(); if (d == null || d.IsDead) continue;
            var pt = col.ClosestPoint((a + b) * 0.5f);
            if (d.TakeHit(swingDamage * Mathf.Lerp(0.7f, 1.8f, power), pt, knight))
            {
                connected = true;
                VRInput.Haptic(true, Mathf.Lerp(0.5f, 1f, power), Mathf.Lerp(0.07f, 0.16f, power));
                var sfx = knight.GetComponent<KnightSfx>(); if (sfx) { sfx.Hit(); sfx.Clash(); }
                kc.HitSparks(pt);                                             // sparks, lightning crackle, shock ring
                CineFx.HitStop(power > 0.75f ? 0.11f : 0.06f, power > 0.75f ? 0.12f : 0.3f);   // the world freezes for a beat on a big blow
                if (d is DarkKnightAI dk) { var away = dk.transform.position - knight.position; if (power > 0.75f) dk.Knockback(away, 0.9f); else dk.Nudge(away, 0.25f + power * 0.4f); }
                break;
            }
        }
    }

    // ---------------- shield: raise it in front of your face to block
    void UpdateShield(bool allowed)
    {
        if (!shieldFace || !cam) return;
        var head = cam.transform; Vector3 to = shieldFace.position - head.position;
        Vector3 fwd = head.forward; fwd.y = 0f; fwd.Normalize();
        float ahead = Vector3.Dot(to, fwd), below = head.position.y - shieldFace.position.y;
        bool up = allowed && ahead > 0.12f && ahead < 0.75f && below < 0.55f && below > -0.35f;
        if (up && !guarding) VRInput.Haptic(false, 0.25f, 0.04f);
        guarding = up;
        if (shieldMat && shieldMat.HasProperty("_EmissionColor")) shieldMat.SetColor("_EmissionColor", guarding ? new Color(1f, 0.55f, 0.2f) * 0.6f : Color.black);
        // the shield faces out from your chest towards the hand
        Vector3 hand = leftHand.position, chest = head.position - Vector3.up * 0.3f;
        Vector3 outDir = Vector3.Slerp((hand - chest).normalized, leftHand.forward, 0.25f); outDir.y *= 0.5f;
        if (outDir.sqrMagnitude < 0.0001f) outDir = head.forward; outDir.Normalize();
        Vector3 upDir = Vector3.ProjectOnPlane(Vector3.Slerp(Vector3.up, leftHand.up, 0.2f), outDir).normalized;
        shield.SetPositionAndRotation(hand + outDir * 0.075f + upDir * 0.03f, Quaternion.LookRotation(outDir, upDir));
    }

    // ---------------- comfort vignette while moving / turning
    void UpdateVignette(float dt)
    {
        if (!vignetteMat) return;
        float target = firstPerson && !GameMenu.IsOpen ? vignetteStrength * Mathf.Clamp01(Move.magnitude * (Sprint ? 1.2f : 0.9f)) : 0f;
        target = Mathf.Max(target, hurt * 0.85f);
        var c = vignetteMat.color; c.a = Mathf.MoveTowards(c.a, target, dt * (hurt > 0.5f ? 12f : 3f));
        c.r = Mathf.Clamp01(hurt * 1.2f) * 0.75f; c.g = c.b = 0f; vignetteMat.color = c;   // black edges while moving, blood red when hit
        vignette.enabled = c.a > 0.01f;
    }

    // ---------------- building
    bool Find()
    {
        kc = FindAnyObjectByType<KnightController>();
        if (!kc) return false;
        knight = kc.transform; kcc = knight.GetComponent<CharacterController>();
        tpc = FindAnyObjectByType<ThirdPersonCamera>();
        cam = tpc ? tpc.GetComponent<Camera>() : null;
        if (!cam) cam = Camera.main;
        if (!cam) return false;
        if (tpc) tpc.enabled = false;
        if (!rig) rig = new GameObject("VR Rig").transform;
        rigYaw = knight.eulerAngles.y; smoothY = float.NaN; simYaw = 0f;
        if (!sim && VRInput.TryGetPose(XRNode.Head, out _, out Quaternion hr)) rigYaw -= hr.eulerAngles.y;   // start facing the knight's way
        PlaceRig();
        cam.transform.SetParent(rig, false);
        cam.nearClipPlane = 0.05f;
        knightRenderers = knight.GetComponentsInChildren<Renderer>(true);
        BuildHands();
        BuildVignette();
        SetFirstPerson(firstPerson);
        return true;
    }

    void BuildHands()
    {
        if (rightHand) return;
        rightHand = new GameObject("VR Right Hand").transform; rightHand.SetParent(rig, false);
        leftHand = new GameObject("VR Left Hand").transform; leftHand.SetParent(rig, false);
        Material glove = Lit(new Color(0.26f, 0.27f, 0.3f), 0.6f, 0.45f), gold = Lit(new Color(0.85f, 0.62f, 0.2f), 1f, 0.6f);
        // gauntlets
        Prim(PrimitiveType.Cube, rightHand, new Vector3(0f, -0.01f, -0.02f), new Vector3(0.07f, 0.06f, 0.1f), glove);
        Prim(PrimitiveType.Cube, leftHand, new Vector3(0f, -0.01f, -0.02f), new Vector3(0.07f, 0.06f, 0.1f), glove);
        // sword holder: blade along the controller's forward axis, grip at the hand
        swordHolder = new GameObject("Sword").transform; swordHolder.SetParent(rightHand, false);
        swordHilt = new GameObject("Hilt").transform; swordHilt.SetParent(swordHolder, false); swordHilt.localPosition = new Vector3(0f, 0f, 0.09f);
        swordTip = new GameObject("Tip").transform; swordTip.SetParent(swordHolder, false); swordTip.localPosition = new Vector3(0f, 0f, 1.05f);
        trail = swordTip.gameObject.AddComponent<TrailRenderer>();
        trail.time = 0.14f; trail.minVertexDistance = 0.02f; trail.widthCurve = new AnimationCurve(new Keyframe(0f, 0.09f), new Keyframe(1f, 0f));
        trail.material = new Material(Shader.Find("Sprites/Default")) { color = new Color(1f, 0.85f, 0.45f, 0.45f) };
        trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; trail.emitting = false;
        // shield (kite shape: gold rim, crimson face)
        shield = new GameObject("Shield").transform; shield.SetParent(rig, false);
        // a curved heater shield, skinned later with the knight's own armour / cloak / trim materials (SkinShield)
        shieldMat = Lit(new Color(0.5f, 0.08f, 0.08f), 0.2f, 0.4f);
        var sg = new GameObject("Shield Mesh"); sg.transform.SetParent(shield, false);
        sg.AddComponent<MeshFilter>().sharedMesh = ShieldMesh(0.40f, 0.50f, 0.035f);
        shieldRenderer = sg.AddComponent<MeshRenderer>(); shieldRenderer.sharedMaterials = new[] { shieldMat, gold, gold }; shieldRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var faceT = new GameObject("Face").transform; faceT.SetParent(shield, false); faceT.localPosition = new Vector3(0f, 0.02f, 0.03f);
        shieldFace = faceT;
        swordSource = kc ? kc.sword : null;
        BuildSword();
    }

    // A copy of the knight's own sword in your hand (falls back to a simple blade)
    void BuildSword()
    {
        for (int i = swordHolder.childCount - 1; i >= 0; i--) { var c = swordHolder.GetChild(i); if (c != swordHilt && c != swordTip) Destroy(c.gameObject); }
        if (swordSource && kc.BladeReady)
        {
            var hold = new GameObject("tmp"); hold.SetActive(false);   // copy while inactive: the sword's scripts never wake up
            var copy = Instantiate(swordSource.gameObject, hold.transform);
            foreach (var mb in copy.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
            foreach (var co in copy.GetComponentsInChildren<Collider>(true)) DestroyImmediate(co);
            foreach (var ps in copy.GetComponentsInChildren<ParticleSystem>(true)) DestroyImmediate(ps.gameObject);
            copy.transform.SetParent(null, false); Destroy(hold); copy.SetActive(true);
            var srcR = swordSource.GetComponentsInChildren<Renderer>(true); var dstR = copy.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < dstR.Length; i++) { dstR[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; dstR[i].forceRenderingOff = false; dstR[i].enabled = i < srcR.Length ? srcR[i].enabled && srcR[i].gameObject.activeInHierarchy : true; }
            var t = copy.transform; t.SetParent(swordHolder, false); t.localScale = swordSource.lossyScale;
            PlaceSwordInFist(t);
            copyT = t; copyLP = t.localPosition; copyLR = t.localRotation; pairSrc = srcR; pairDst = dstR;
            var on = new System.Text.StringBuilder(); for (int i = 0; i < dstR.Length; i++) if (dstR[i].enabled) on.Append(dstR[i].name).Append(dstR[i].gameObject.activeInHierarchy ? "" : "(off)").Append(',');
            Debug.Log("[CoWVR] sword: len=" + swordLen.ToString("0.00") + " parts=" + dstR.Length + " src=" + swordSource.name + " shown=" + on);
            return;
        }
        Material steel = Lit(new Color(0.72f, 0.75f, 0.8f), 0.9f, 0.78f), gold = Lit(new Color(0.85f, 0.62f, 0.2f), 1f, 0.6f), leather = Lit(new Color(0.22f, 0.13f, 0.08f), 0f, 0.3f);
        Prim(PrimitiveType.Cube, swordHolder, new Vector3(0f, 0f, -0.02f), new Vector3(0.035f, 0.035f, 0.16f), leather);
        Prim(PrimitiveType.Cube, swordHolder, new Vector3(0f, 0f, 0.07f), new Vector3(0.2f, 0.03f, 0.03f), gold);
        Prim(PrimitiveType.Cube, swordHolder, new Vector3(0f, 0f, 0.085f + 0.48f), new Vector3(0.042f, 0.008f, 0.96f), steel);
        swordTip.localPosition = new Vector3(0f, 0f, 1.05f);
    }


    // The weapon's own geometry decides how it sits in your fist: the guard is the widest slice along the blade line,
    // the blade is the long side of it (tip), the grip the short side. Grip at the controller, blade along +Z (out of
    // the top of your fist), guard across +Y. Independent of how the knight happens to hold it in third person.
    void PlaceSwordInFist(Transform t)
    {
        handGripKnown = false; handSlide = Vector3.zero;
        t.localRotation = Quaternion.identity; t.localPosition = Vector3.zero;
        Vector3 A = t.TransformPoint(kc.BladeA), B = t.TransformPoint(kc.BladeB);
        Vector3 a = (B - A).normalized; if (a.sqrMagnitude < 0.5f) a = t.forward;
        var pts = new System.Collections.Generic.List<Vector3>();
        foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<Renderer>(); var m = mf.sharedMesh; if (!r || !r.enabled || !m) continue;
            if (m.isReadable) { var v = m.vertices; int step = Mathf.Max(1, v.Length / 3000); for (int i = 0; i < v.Length; i += step) pts.Add(mf.transform.TransformPoint(v[i])); }
            else { var b = m.bounds; for (int i = 0; i < 8; i++) pts.Add(mf.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)))); }
        }
        if (pts.Count < 8) { pts.Add(A); pts.Add(B); }
        float tMin = float.MaxValue, tMax = float.MinValue;
        foreach (var q in pts) { float d = Vector3.Dot(q - A, a); tMin = Mathf.Min(tMin, d); tMax = Mathf.Max(tMax, d); }
        const int N = 24; var wid = new float[N]; var wdir = new Vector3[N];
        // slice spread (not distance from the axis), so a curved katana blade never looks wider than its tsuba
        Vector3 u = Vector3.Cross(a, Mathf.Abs(Vector3.Dot(a, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right).normalized, w2 = Vector3.Cross(a, u);
        var mn = new Vector2[N]; var mx = new Vector2[N]; for (int i = 0; i < N; i++) { mn[i] = Vector2.one * 1e9f; mx[i] = -Vector2.one * 1e9f; }
        foreach (var q in pts)
        {
            float d = Vector3.Dot(q - A, a); int bi = Mathf.Clamp((int)((d - tMin) / Mathf.Max(1e-4f, tMax - tMin) * N), 0, N - 1);
            var pp = new Vector2(Vector3.Dot(q - A, u), Vector3.Dot(q - A, w2)); mn[bi] = Vector2.Min(mn[bi], pp); mx[bi] = Vector2.Max(mx[bi], pp);
        }
        for (int i = 0; i < N; i++) { if (mx[i].x < mn[i].x) continue; var e = mx[i] - mn[i]; wid[i] = Mathf.Max(e.x, e.y); wdir[i] = e.x >= e.y ? u : w2; }
        // the guard: widest slice, ignoring the very ends (pommel caps / the tip)
        int gb = 1; for (int i = 1; i < N - 1; i++) if (wid[i] > wid[gb]) gb = i;
        float guardT = tMin + (gb + 0.5f) / N * (tMax - tMin);
        bool pole = (kc.StaffMeshT && swordSource == kc.StaffMeshT) || tMax - tMin > 1.4f;
        if (pole) guardT = tMin + (tMax - tMin) * 0.32f;   // staff / naginata: blade end stays where the knight points it (B), hold a third up the shaft
        else if (guardT - tMin > tMax - guardT) { a = -a; float o = tMin; tMin = -tMax; tMax = -o; guardT = -guardT; }   // blade is the long side
        Vector3 g = Vector3.ProjectOnPlane(wdir[gb], a); if (g.sqrMagnitude < 1e-6f) g = Vector3.ProjectOnPlane(t.up, a); g.Normalize();
        float hilt = guardT - tMin, off = pole ? 0f : Mathf.Clamp(hilt * 0.5f, 0.04f, 0.09f);
        Vector3 grip = A + a * (guardT - off);
        // the knight's own fist on this weapon: grip where his hand really is, and roll so his palm faces inwards (-X)
        // on your right controller, like holding a real sword (thumb on top, knuckles out)
        var an = KnightAnim();
        if (an && an.isHuman)
        {
            Transform hb = an.GetBoneTransform(HumanBodyBones.RightHand), ix = an.GetBoneTransform(HumanBodyBones.RightIndexProximal),
                      lt = an.GetBoneTransform(HumanBodyBones.RightLittleProximal), md = an.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            if (hb && ix && lt && md)
            {
                Vector3 W(Vector3 w) => t.TransformPoint(swordSource.InverseTransformPoint(w));   // live skeleton -> this copy
                Vector3 h = W(hb.position), kI = W(ix.position), kL = W(lt.position), kM = W(md.position), kn = (kI + kL) * 0.5f;
                Vector3 palm = (Vector3.Lerp(h, kM, 0.5f) + kn) * 0.5f;
                float gt = Vector3.Dot(palm - A, a);
                if (pole)
                {   // a polearm held like a spear in one hand: near the butt, long end forward; his hand slides down the shaft with it
                    float gNew = tMin + (tMax - tMin) * 0.14f;
                    handSlide = t.InverseTransformVector(a * (gNew - gt)); grip = A + a * gNew; off = 0f; guardT = gNew;
                }
                else if (gt > tMin - 0.05f && gt < tMax) { grip = A + a * gt; off = 0f; guardT = gt; }
                Vector3 pn = Vector3.Cross(kI - kL, kM - h).normalized;
                Vector3 axisPt = A + a * Vector3.Dot(kn - A, a);
                if (Vector3.Dot(pn, axisPt - kn) < 0f) pn = -pn;          // palm side = the side the handle is on
                Vector3 pp = Vector3.ProjectOnPlane(pn, a);
                if (pp.sqrMagnitude > 1e-6f) g = Vector3.Cross(a, -pp.normalized);   // up such that palm -> -X
                handGripKnown = true;
            }
        }
        swordLen = tMax - (guardT - off);
        float s = pole ? Mathf.Min(1f, 1.25f / swordLen) : swordLen > 1.15f ? 1.05f / swordLen : 1f;
        // local (copy space) frame -> holder: a -> +Z, g -> +Y, grip -> origin
        Vector3 al = t.InverseTransformDirection(a), gl = t.InverseTransformDirection(g), pl = t.InverseTransformPoint(grip);
        t.localRotation = Quaternion.Inverse(Quaternion.LookRotation(al, gl));
        t.localScale *= s; swordLen *= s;
        t.localPosition = -(t.localRotation * Vector3.Scale(t.localScale, pl));
        swordTip.localPosition = new Vector3(0f, 0f, swordLen);
        swordHilt.localPosition = new Vector3(0f, 0f, off * s);
        if (pole)
        {   // the naginata's own shaft is only a stub on the samurai model: give it a full lacquered pole from the butt to the blade
            float z0 = float.MaxValue, zb = float.MaxValue; Material lac = null;
            foreach (var r in t.GetComponentsInChildren<Renderer>()) if (r.enabled)
            {
                var c = swordHolder.InverseTransformPoint(r.bounds.center); z0 = Mathf.Min(z0, c.z);
                if (r.name.StartsWith("Cube") && c.z > 0.2f) zb = Mathf.Min(zb, c.z);
                if (r.name.StartsWith("Cylinder") && !lac) lac = r.sharedMaterial;
            }
            if (zb == float.MaxValue) zb = swordLen * 0.6f;
            float butt = Mathf.Min(-0.18f, z0), len = zb - butt;
            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(shaft.GetComponent<Collider>());
            shaft.name = "Naginata Shaft"; shaft.transform.SetParent(t, true);
            shaft.transform.position = swordHolder.TransformPoint(new Vector3(0f, 0f, butt + len * 0.5f));
            shaft.transform.rotation = swordHolder.rotation * Quaternion.Euler(90f, 0f, 0f);
            shaft.transform.localScale = Vector3.one; var ls = shaft.transform.lossyScale; var want = new Vector3(0.034f, len * 0.5f, 0.034f);
            shaft.transform.localScale = new Vector3(want.x / Mathf.Max(1e-5f, ls.x), want.y / Mathf.Max(1e-5f, ls.y), want.z / Mathf.Max(1e-5f, ls.z));
            var sr = shaft.GetComponent<Renderer>(); sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.sharedMaterial = lac ? lac : Lit(new Color(0.35f, 0.03f, 0.02f), 0f, 0.8f);
        }
    }

    // ---------------- shield: same look as the knight (his cloak heraldry on the front, his steel armour behind, gold trim)
    void SkinShield()
    {
        if (!shieldRenderer) return;
        Material Find(params string[] keys)
        {
            foreach (var r in knight.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials)
                    if (m) foreach (var k in keys) if (m.name.ToLower().Contains(k)) return m;
            return null;
        }
        var front = Find("cloak", "cape", "tabard"); var back = Find("center_armor", "top_armor", "armor", "armour"); var trim = Find("details", "detail", "trim") ?? back;
        var mats = shieldRenderer.sharedMaterials;
        if (front) { mats[0] = front; mats[1] = front; } else if (back) mats[1] = back;   // the knight's cloak heraldry on both faces (the armour atlas looked patchy)
        if (trim) mats[2] = trim;
        shieldRenderer.sharedMaterials = mats; shieldMat = null;   // no glow tint on the real materials
        Debug.Log("[CoWVR] shield skin: front=" + (front ? front.name : "-") + " back=" + (back ? back.name : "-") + " trim=" + (trim ? trim.name : "-"));
    }

    // heater-shield outline (flat top, curved sides to a point), bowed outwards; submeshes: 0 front, 1 back, 2 rim
    static Mesh ShieldMesh(float w, float h, float depth)
    {
        var outline = new System.Collections.Generic.List<Vector2>();
        int n = 40;
        for (int i = 0; i <= n; i++)                      // right side: top corner down to the point
        {
            float t = i / (float)n, y = Mathf.Lerp(h * 0.45f, -h * 0.55f, t);
            float x = t < 0.35f ? w * 0.5f : w * 0.5f * Mathf.Cos((t - 0.35f) / 0.65f * Mathf.PI * 0.5f);
            outline.Add(new Vector2(x, y));
        }
        for (int i = n - 1; i >= 1; i--) outline.Add(new Vector2(-outline[i].x, outline[i].y));   // left side back up
        float Bow(Vector2 p) => depth * (1f - (p.x * p.x) / (w * w * 0.25f)) * 0.8f;              // curved like a real shield
        var v = new System.Collections.Generic.List<Vector3>(); var nr = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>();
        var front = new System.Collections.Generic.List<int>(); var back = new System.Collections.Generic.List<int>(); var rim = new System.Collections.Generic.List<int>();
        int cnt = outline.Count;
        Vector2 UV(Vector2 p) => new Vector2(0.30f + (p.x / w) * 0.26f, 0.53f + (p.y / h + 0.05f) * 0.34f);   // the cloak's red-cross panel
        // front fan
        int fc = v.Count; v.Add(new Vector3(0, 0, Bow(Vector2.zero) + depth * 0.2f)); nr.Add(Vector3.forward); uv.Add(UV(Vector2.zero));
        for (int i = 0; i < cnt; i++) { var p = outline[i]; v.Add(new Vector3(p.x, p.y, Bow(p) + depth * 0.2f)); nr.Add(Vector3.forward); uv.Add(UV(p)); }
        for (int i = 0; i < cnt; i++) { front.Add(fc); front.Add(fc + 1 + (i + 1) % cnt); front.Add(fc + 1 + i); }
        // back fan
        int bc = v.Count; v.Add(new Vector3(0, 0, Bow(Vector2.zero) - depth * 0.6f)); nr.Add(Vector3.back); uv.Add(UV(Vector2.zero));
        for (int i = 0; i < cnt; i++) { var p = outline[i]; v.Add(new Vector3(p.x, p.y, Bow(p) - depth * 0.6f)); nr.Add(Vector3.back); uv.Add(UV(p)); }
        for (int i = 0; i < cnt; i++) { back.Add(bc); back.Add(bc + 1 + i); back.Add(bc + 1 + (i + 1) % cnt); }
        // rim band
        for (int i = 0; i < cnt; i++)
        {
            var a = outline[i]; var b = outline[(i + 1) % cnt]; var nn = new Vector3(b.y - a.y, -(b.x - a.x), 0f).normalized; int k = v.Count;
            v.Add(new Vector3(a.x, a.y, Bow(a) + depth * 0.2f)); v.Add(new Vector3(b.x, b.y, Bow(b) + depth * 0.2f)); v.Add(new Vector3(b.x, b.y, Bow(b) - depth * 0.6f)); v.Add(new Vector3(a.x, a.y, Bow(a) - depth * 0.6f));
            for (int q = 0; q < 4; q++) { nr.Add(nn); uv.Add(new Vector2(i / (float)cnt, q < 2 ? 0.9f : 0.1f)); }
            rim.Add(k); rim.Add(k + 1); rim.Add(k + 2); rim.Add(k); rim.Add(k + 2); rim.Add(k + 3);
        }
        System.Collections.Generic.List<int> Both(System.Collections.Generic.List<int> t) { int c0 = t.Count; for (int i = 0; i < c0; i += 3) { t.Add(t[i]); t.Add(t[i + 2]); t.Add(t[i + 1]); } return t; }   // two-sided (winding-proof)
        front = Both(front); back = Both(back); rim = Both(rim);
        var m = new Mesh { name = "Knight Shield" }; m.SetVertices(v); m.SetNormals(nr); m.SetUVs(0, uv); m.subMeshCount = 3;
        m.SetTriangles(front, 0); m.SetTriangles(back, 1); m.SetTriangles(rim, 2); m.RecalculateBounds(); m.RecalculateTangents(); return m;
    }

    // ---------------- real hands: the knight's own gauntlets cut out of his body mesh
    Transform BodyRoot { get { var cf = knight ? knight.GetComponent<CharacterForm>() : null; return CharacterForm.IsSamurai && cf && cf.SamuraiObj ? cf.SamuraiObj.transform : knight; } }

    void BuildHandMeshes()
    {
        knightAnim = BodyRoot.GetComponentInChildren<Animator>();
        Transform rb = Bone(HumanBodyBones.RightHand, "RightHand"), lb = Bone(HumanBodyBones.LeftHand, "LeftHand");
        if (!rb || !lb) { Debug.Log("[CoWVR] hands: no hand bones"); return; }
        Transform swordCopy = null;
        foreach (Transform c in swordHolder) if (c != swordHilt && c != swordTip) swordCopy = c;
        // right: the knight's own hand exactly as it closes around this weapon in his animation (no finger guessing)
        if (swordCopy && handGripKnown)
        {
            // samurai: his glove, moved from his own hand onto the knight's hand that really holds the weapon
            var ka = KnightAnim(); bool sam = knightAnim && ka && knightAnim != ka;
            if (sam && HandFrame(knightAnim, out Vector3 so, out Quaternion sr, out float ss) && HandFrame(ka, out Vector3 ko, out Quaternion kr, out float ks))
            {
                Quaternion d = kr * Quaternion.Inverse(sr); float k = ks / ss;
                rightHandMesh = HandObject("Knight Right Hand", rb, swordCopy, w => swordSource.InverseTransformPoint(ko + d * (w - so) * k), v => swordSource.InverseTransformDirection(d * v));
            }
            else rightHandMesh = HandObject("Knight Right Hand", rb, swordCopy, w => swordSource.InverseTransformPoint(w), v => swordSource.InverseTransformDirection(v));
        }
        if (rightHandMesh && rightHandMesh.transform.parent == swordCopy) rightHandMesh.transform.localPosition = handSlide;
        if (!rightHandMesh) rightHandMesh = FistObject("Knight Right Hand", false, rightHand);
        // left: the same closed fist, mirrored (his left hand is open in the idle pose), wrapped round the shield handle
        leftHandMesh = rightHandMesh ? MirrorFist(rightHandMesh, "Knight Left Hand") : FistObject("Knight Left Hand", true, leftHand);
        foreach (var hm in new[] { rightHandMesh, leftHandMesh }) if (hm) { var rr = hm.GetComponent<Renderer>(); Debug.Log("[CoWVR] " + hm.name + " local=" + rr.localBounds.center.ToString("F2") + " size=" + rr.localBounds.size.ToString("F2") + " mats=" + rr.sharedMaterials.Length + " " + (rr.sharedMaterial ? rr.sharedMaterial.shader.name : "-")); }
        foreach (var h in new[] { rightHand, leftHand }) foreach (var r in h.GetComponentsInChildren<Renderer>()) if (r.enabled && !(r is TrailRenderer)) { var b = r.bounds; Debug.Log("[CoWVR] part " + h.name + "/" + r.name + " c=" + h.InverseTransformPoint(b.center).ToString("F2") + " ext=" + b.extents.ToString("F2") + " mat=" + (r.sharedMaterial ? r.sharedMaterial.name : "-")); }
        Debug.Log("[CoWVR] hands: right=" + (rightHandMesh ? rightHandMesh.GetComponent<MeshFilter>().sharedMesh.vertexCount : 0) + " left=" + (leftHandMesh ? leftHandMesh.GetComponent<MeshFilter>().sharedMesh.vertexCount : 0) + " bones " + rb.name + "/" + lb.name);
        if (rightHandMesh || leftHandMesh)
            foreach (Transform h in new[] { rightHand, leftHand })
                foreach (Transform c in h) if (c.name.StartsWith("Cube")) c.gameObject.SetActive(false);   // the stand-in gauntlets
    }


    // A closed fist cut from the character's own hand: fingers curled around a handle, posed in the controller frame
    // (fist tube along +Z = out of the top of your hand, the way the sword leaves it), centred on the controller.
    GameObject FistObject(string n, bool left, Transform parent)
    {
        if (!knightAnim || !knightAnim.isHuman) { Debug.Log("[CoWVR] fist: no humanoid animator on " + BodyRoot.name); return null; }
        string sd = left ? "Left" : "Right";
        Transform B(string name) { try { return knightAnim.GetBoneTransform((HumanBodyBones)System.Enum.Parse(typeof(HumanBodyBones), sd + name)); } catch { return null; } }
        Transform hand = B("Hand"); if (!hand) return null;
        string[] fn = { "Index", "Middle", "Ring", "Little" }; string[] jn = { "Proximal", "Intermediate", "Distal" };
        var fingers = new Transform[4, 3]; var thumb = new Transform[3];
        for (int f = 0; f < 4; f++) for (int j = 0; j < 3; j++) fingers[f, j] = B(fn[f] + jn[j]);
        for (int j = 0; j < 3; j++) thumb[j] = B("Thumb" + jn[j]);
        if (!fingers[0, 0] || !fingers[1, 0] || !fingers[3, 0]) return null;
        var all = hand.GetComponentsInChildren<Transform>(); var saved = new Quaternion[all.Length];
        for (int i = 0; i < all.Length; i++) saved[i] = all[i].localRotation;
        void Restore() { for (int i = 0; i < all.Length; i++) all[i].localRotation = saved[i]; }
        Vector3 knuckles = fingers[0, 0].position - fingers[3, 0].position;
        Vector3 palmN = Vector3.Cross(knuckles, fingers[1, 0].position - hand.position).normalized;
        Vector3 Dir(Transform b) { var c = b.childCount > 0 ? b.GetChild(0) : null; return (c ? c.position - b.position : b.position - b.parent.position).normalized; }
        Vector3 Tip(Transform b) { var c = b.childCount > 0 ? b.GetChild(0) : null; return c ? c.position : b.position + (b.position - b.parent.position); }
        float[] bend = { 62f, 88f, 62f };
        void Curl(float sign)
        {
            Vector3 toward = palmN * sign;
            for (int f = 0; f < 4; f++) for (int j = 0; j < 3; j++)
            {
                var b = fingers[f, j]; if (!b) continue; var ax = Vector3.Cross(Dir(b), toward); if (ax.sqrMagnitude < 1e-6f) continue;
                b.rotation = Quaternion.AngleAxis(bend[j] + f * 3f, ax.normalized) * b.rotation;
            }
            for (int j = 0; j < 3; j++)
            {
                var b = thumb[j]; if (!b) continue;
                Vector3 target = j == 0 ? (fingers[1, 1] ? fingers[1, 1].position : fingers[1, 0].position) - b.position : toward;
                var ax = Vector3.Cross(Dir(b), target.normalized); if (ax.sqrMagnitude < 1e-6f) continue;
                b.rotation = Quaternion.AngleAxis(j == 0 ? 18f : 32f, ax.normalized) * b.rotation;
            }
        }
        Vector3 palmC = (hand.position + fingers[1, 0].position) * 0.5f; var probe = fingers[0, 2] ? fingers[0, 2] : fingers[0, 0];
        Curl(1f); float dp = (Tip(probe) - palmC).magnitude; Restore();
        Curl(-1f); float dm = (Tip(probe) - palmC).magnitude; Restore();
        float sgn = dp < dm ? 1f : -1f; Vector3 palmOut = palmN * sgn;
        Vector3 z = knuckles.normalized;
        Vector3 x = Vector3.ProjectOnPlane(left ? palmOut : -palmOut, z).normalized;
        Vector3 y = Vector3.Cross(z, x);
        var inv = Quaternion.Inverse(Quaternion.LookRotation(z, y));
        Curl(sgn);
        // the hole of the closed fist (where the handle / controller goes): the ring palm -> knuckles -> middle joints -> fingertips
        Vector3 kn = Vector3.zero, mid = Vector3.zero, tip = Vector3.zero; int c = 0;
        for (int f = 0; f < 4; f++) { if (!fingers[f, 0]) continue; c++; kn += fingers[f, 0].position; mid += (fingers[f, 1] ? fingers[f, 1] : fingers[f, 0]).position; tip += Tip(fingers[f, 2] ? fingers[f, 2] : fingers[f, 1] ? fingers[f, 1] : fingers[f, 0]); }
        kn /= c; mid /= c; tip /= c;
        Vector3 palm = Vector3.Lerp(hand.position, kn, 0.55f);
        Vector3 origin = (palm + kn + mid + tip) * 0.25f;
        var g = HandObject(n, hand, parent, w => inv * (w - origin), v => inv * v);
        Restore();
        return g;
    }



    // the knight's own animator (the samurai body is a separate, retargeted model that may sit under the knight)
    Animator KnightAnim()
    {
        var cf = knight ? knight.GetComponent<CharacterForm>() : null;
        foreach (var a in knight.GetComponentsInChildren<Animator>(true))
            if (a.isHuman && (!cf || !cf.SamuraiObj || !a.transform.IsChildOf(cf.SamuraiObj.transform))) return a;
        return null;
    }
    // a hand-shaped frame (wrist, towards the middle knuckle, across the knuckles) and its size, from any humanoid rig
    static bool HandFrame(Animator a, out Vector3 o, out Quaternion r, out float size)
    {
        o = Vector3.zero; r = Quaternion.identity; size = 1f;
        if (!a || !a.isHuman) return false;
        Transform h = a.GetBoneTransform(HumanBodyBones.RightHand), m = a.GetBoneTransform(HumanBodyBones.RightMiddleProximal),
                  i = a.GetBoneTransform(HumanBodyBones.RightIndexProximal), l = a.GetBoneTransform(HumanBodyBones.RightLittleProximal);
        if (!h || !m || !i || !l) return false;
        Vector3 f = m.position - h.position; size = f.magnitude; if (size < 1e-4f) return false;
        o = h.position; r = Quaternion.LookRotation(f, Vector3.Cross(f, i.position - l.position)); return true;
    }

    // copy of the right fist in controller space, mirrored left/right, on the left controller
    GameObject MirrorFist(GameObject right, string n)
    {
        var src = right.GetComponent<MeshFilter>().sharedMesh; var rt = right.transform;
        var v = src.vertices; var nr = src.normals;
        for (int i = 0; i < v.Length; i++)
        {
            var p = rightHand.InverseTransformPoint(rt.TransformPoint(v[i])); p.x = -p.x; v[i] = p;
            if (i < nr.Length) { var d = rightHand.InverseTransformDirection(rt.TransformDirection(nr[i])).normalized; d.x = -d.x; nr[i] = d; }
        }
        var m = new Mesh { name = n, indexFormat = src.indexFormat }; m.vertices = v; m.normals = nr; m.uv = src.uv; m.subMeshCount = src.subMeshCount;
        for (int k = 0; k < src.subMeshCount; k++) m.SetTriangles(src.GetTriangles(k), k);   // already two-sided
        m.RecalculateBounds();
        var g = new GameObject(n); g.transform.SetParent(leftHand, false);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = right.GetComponent<MeshRenderer>().sharedMaterials; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    Transform Bone(HumanBodyBones hb, string name)
    {
        Transform t = knightAnim && knightAnim.isHuman ? knightAnim.GetBoneTransform(hb) : null;
        if (t) return t;
        foreach (var x in BodyRoot.GetComponentsInChildren<Transform>(true)) if (x.name.EndsWith(name)) return x;
        return null;
    }
    static Vector3 KnuckleDir(Transform hand)
    {
        foreach (var x in hand.GetComponentsInChildren<Transform>()) if (x != hand && x.name.Contains("Middle")) return (x.position - hand.position).normalized;
        return hand.up;
    }
    static Vector3 ThumbDir(Transform hand, Vector3 fwd)
    {
        foreach (var x in hand.GetComponentsInChildren<Transform>()) if (x != hand && x.name.Contains("Thumb")) return Vector3.ProjectOnPlane(x.position - hand.position, fwd).normalized;
        return Vector3.Cross(fwd, hand.right);
    }

    // every triangle skinned to this hand (and its fingers), baked in the current pose
    GameObject HandObject(string n, Transform handBone, Transform parent, System.Func<Vector3, Vector3> toLocal, System.Func<Vector3, Vector3> dirLocal)
    {
        var handBones = new System.Collections.Generic.HashSet<Transform>(handBone.GetComponentsInChildren<Transform>());
        var handNames = new System.Collections.Generic.HashSet<string>(); foreach (var x in handBones) handNames.Add(x.name);
        // keep it to the hand itself: armour plates / sleeves skinned to the hand bone stay out (samurai kote)
        Vector3 hc = Vector3.zero; foreach (var x in handBones) hc += x.position; hc /= Mathf.Max(1, handBones.Count); hc = Vector3.Lerp(handBone.position, hc, 0.6f);
        const float R = 0.13f;
        var verts = new System.Collections.Generic.List<Vector3>(); var norms = new System.Collections.Generic.List<Vector3>(); var uvs = new System.Collections.Generic.List<Vector2>();
        var subs = new System.Collections.Generic.List<System.Collections.Generic.List<int>>(); var mats = new System.Collections.Generic.List<Material>();
        foreach (var smr in BodyRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var sm = smr.sharedMesh; if (!sm || !sm.isReadable) { Debug.Log("[CoWVR] hand skip " + smr.name + (sm ? " (not readable)" : " (no mesh)")); continue; }
            var bones = smr.bones; var bw = sm.boneWeights; if (bw.Length != sm.vertexCount) { Debug.Log("[CoWVR] hand skip " + smr.name + " (no weights)"); continue; }
            var inHand = new bool[bones.Length]; bool any = false;
            for (int i = 0; i < bones.Length; i++) if (bones[i] && (handBones.Contains(bones[i]) || handNames.Contains(bones[i].name))) { inHand[i] = true; any = true; }
            if (!any) { Debug.Log("[CoWVR] hand skip " + smr.name + " (bones not under " + handBone.name + ")"); continue; }
            var baked = new Mesh(); smr.BakeMesh(baked); var bakeM = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);   // baked mesh is unscaled
            var bv = baked.vertices; var bn = baked.normals; var uv = sm.uv; var map = new System.Collections.Generic.Dictionary<int, int>();
            for (int s2 = 0; s2 < sm.subMeshCount; s2++)
            {
                var tris = sm.GetTriangles(s2); System.Collections.Generic.List<int> outT = null;
                for (int t = 0; t + 2 < tris.Length; t += 3)
                {
                    if (!InHand(bw[tris[t]], inHand) || !InHand(bw[tris[t + 1]], inHand) || !InHand(bw[tris[t + 2]], inHand)) continue;
                    if ((bakeM.MultiplyPoint3x4(bv[tris[t]]) - hc).sqrMagnitude > R * R || (bakeM.MultiplyPoint3x4(bv[tris[t + 1]]) - hc).sqrMagnitude > R * R || (bakeM.MultiplyPoint3x4(bv[tris[t + 2]]) - hc).sqrMagnitude > R * R) continue;
                    if (outT == null) { outT = new System.Collections.Generic.List<int>(); subs.Add(outT); mats.Add(smr.sharedMaterials[Mathf.Min(s2, smr.sharedMaterials.Length - 1)]); }
                    for (int k = 0; k < 3; k++)
                    {
                        int vi = tris[t + k];
                        if (!map.TryGetValue(vi, out int ni))
                        {
                            ni = verts.Count; map[vi] = ni;
                            verts.Add(toLocal(bakeM.MultiplyPoint3x4(bv[vi])));
                            norms.Add(bn.Length > vi ? dirLocal(smr.transform.rotation * bn[vi]).normalized : Vector3.up);
                            uvs.Add(uv.Length > vi ? uv[vi] : Vector2.zero);
                        }
                        outT.Add(ni);
                    }
                }
                map.Clear();
            }
            Destroy(baked);
        }
        if (verts.Count < 30) return null;
        var mesh = new Mesh { name = n, indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.subMeshCount = subs.Count;
        for (int i = 0; i < subs.Count; i++) { var tl = subs[i]; int c0 = tl.Count; for (int k = 0; k < c0; k += 3) { tl.Add(tl[k]); tl.Add(tl[k + 2]); tl.Add(tl[k + 1]); } mesh.SetTriangles(tl, i); }
        mesh.RecalculateBounds();
        var g = new GameObject(n); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats.ToArray(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }
    static bool InHand(BoneWeight w, bool[] inHand)
    {
        int b = w.weight0 >= w.weight1 && w.weight0 >= w.weight2 && w.weight0 >= w.weight3 ? w.boneIndex0 : w.weight1 >= w.weight2 && w.weight1 >= w.weight3 ? w.boneIndex1 : w.weight2 >= w.weight3 ? w.boneIndex2 : w.boneIndex3;
        return b >= 0 && b < inHand.Length && inHand[b];
    }

    void BuildVignette()
    {
        if (vignette) return;
        var tex = new Texture2D(128, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 128; y++) for (int x = 0; x < 128; x++)
        { float d = new Vector2(x - 63.5f, y - 63.5f).magnitude / 63.5f; tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, d)))); }
        tex.Apply();
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>()); q.name = "Comfort Vignette";
        q.transform.SetParent(cam.transform, false); q.transform.localPosition = new Vector3(0f, 0f, 0.12f); q.transform.localScale = Vector3.one * 0.34f;
        vignetteMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex, color = new Color(0, 0, 0, 0), renderQueue = 4000 };
        vignette = q.GetComponent<Renderer>(); vignette.sharedMaterial = vignetteMat; vignette.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; vignette.enabled = false;
    }

    static Material Lit(Color c, float metal, float smooth)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); return m;
    }
    static GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Material m)
    {
        var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
    }

    void SetFirstPerson(bool on)
    {
        firstPerson = on;
        if (knightRenderers != null)
            foreach (var r in knightRenderers)
                if (r) r.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
        if (rightHand) { rightHand.gameObject.SetActive(on); leftHand.gameObject.SetActive(on); shield.gameObject.SetActive(on); }
        smoothY = float.NaN;
    }

    // headsets look darker than a monitor and night scenes go nearly black: lift exposure while in VR
    UnityEngine.Rendering.Volume vrVol;
    void VRExposure(bool on)
    {
        if (!on) { if (vrVol) { Destroy(vrVol.sharedProfile); Destroy(vrVol.gameObject); } vrVol = null; return; }
        if (vrVol) return;
        var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
        float ev = sc.Contains("Temple") ? 1.2f : sc.Contains("Church") ? 0.5f : 0.3f;
        float baseEv = 0f;   // the volume stack does not exist yet on the very first frame after a scene loads
        var stack = UnityEngine.Rendering.VolumeManager.instance != null ? UnityEngine.Rendering.VolumeManager.instance.stack : null;
        var cur = stack != null ? stack.GetComponent<UnityEngine.Rendering.Universal.ColorAdjustments>() : null;
        if (cur && cur.postExposure.overrideState) baseEv = cur.postExposure.value;
        vrVol = new GameObject("VR Exposure").AddComponent<UnityEngine.Rendering.Volume>(); vrVol.isGlobal = true; vrVol.priority = 500f;
        var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
        prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(false).postExposure.Override(baseEv + ev);
        vrVol.sharedProfile = prof;
        Debug.Log("[CoWVR] exposure +" + ev + " (" + sc + ")");
    }

    void Enter()
    {
        if (!GetComponent<CoWVRLate>()) gameObject.AddComponent<CoWVRLate>();
        Active = true; VRExposure(true); cineGrace = Time.unscaledTime + 1.5f;
        if (VRInput.HeadsetPresent)
        {
            VRInput.RequestFloorOrigin();
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
            { urp.msaaSampleCount = 4; urp.renderScale = 1.25f; urp.shadowDistance = 60f; }
            QualitySettings.vSyncCount = 0;
        }
        Find(); if (cam) cam.cullingMask |= 1 << 30;
        Debug.Log("[CoWVR] VR on" + (sim ? " (test mode, F8 to leave)" : " (headset)"));
    }

    void Exit()
    {
        Active = false; VRExposure(false); if (cine && cam) ShowCinema(false);
        SetFirstPerson(false);
        if (worldWeapons != null) foreach (var r in worldWeapons) if (r) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; worldWeapons = null;
        if (cam) { cam.transform.SetParent(null, true); cam.nearClipPlane = 0.05f; }
        if (tpc) tpc.enabled = true;
        if (hud) Destroy(hud.gameObject);
        if (extras) Destroy(extras.gameObject);
        if (captions) Destroy(captions.gameObject); cine = false;
        if (cineCam) Destroy(cineCam.gameObject); cineCam = null; cineScreen = cineDim = null;
        if (rig) Destroy(rig.gameObject);
        rig = rightHand = leftHand = shield = null; knight = null; swordSource = null; handsTried = false; rightHandMesh = leftHandMesh = null;
        Clear();
    }

    // used by the editor auto-test
    public static void ToggleView() { if (Instance) Instance.SetFirstPerson(!Instance.firstPerson); }
    public static bool TestHandsUp;
    public static void TestSim(bool on) { if (Instance) Instance.sim = on; }
    public static void TestFirstPerson(bool on) { if (Instance) Instance.SetFirstPerson(on); }

    static void Clear() { Move = Vector2.zero; Sprint = Block = Light = Heavy = Dodge = LockOn = Kick = JumpSlam = Spin = Mount = SendWolf = Pray = false; }
}

// runs CoWVR's camera / hands work after all other LateUpdates (cutscene scripts write the camera there)
[DefaultExecutionOrder(10000)]
public class CoWVRLate : MonoBehaviour
{
    void LateUpdate() { var v = GetComponent<CoWVR>(); if (v) v.LateTick(); }
}
