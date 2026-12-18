using UnityEngine;

// The hero's sound effects, spatialised (Steam Audio HRTF on 3D sources):
//  - armour foley on every footfall (chainmail/plates for the knight, cloth + light armour for the samurai),
//    water splashes instead when wading; footfalls detected from the feet touching down
//  - weapon swings on attack starts, blade ring on weapon switch, clangs on hits, ground slam
public class KnightSfx : MonoBehaviour
{
    public AudioClip[] clangs;   // steel-on-steel clash layer
    // Phantom-Blade style steel clash: sharp high clang + bright ringing tail + low thud, each on its own source (own pitch)
    AudioSource clashA, clashB, clashC;
    public void Clash()
    {
        if (clangs == null || clangs.Length == 0) return;
        if (!clashA) { clashA = Make("SFX Clash A", 1.2f); clashB = Make("SFX Clash B", 1.2f); clashC = Make("SFX Clash C", 1.2f); }
        var ring = clangs[clangs.Length - 1];                                   // MetalRing
        clashA.pitch = Random.Range(1.12f, 1.3f); clashA.PlayOneShot(clangs[Random.Range(0, Mathf.Max(1, clangs.Length - 1))], 1f);
        clashB.pitch = Random.Range(1.45f, 1.7f); clashB.PlayOneShot(ring, 0.55f);
        if (slams != null && slams.Length > 0) { clashC.pitch = Random.Range(0.62f, 0.72f); clashC.PlayOneShot(slams[Random.Range(0, slams.Length)], 0.45f); }
    }
    public AudioClip[] swings, unsheathe, hits, slams, knightSteps, samuraiSteps, waterSteps;
    [Range(0, 1)] public float stepVolume = 0.35f, swingVolume = 0.8f, hitVolume = 0.9f;

    AudioSource src, feet; Animator anim; Transform lf, rf; float lPrev, rPrev, lastStep;
    bool lDown = true, rDown = true;

    void Start()
    {
        anim = GetComponent<Animator>();
        lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot); rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
        src = Make("SFX Body", 1.2f); feet = Make("SFX Feet", 0.1f);
    }

    AudioSource Make(string n, float y)
    {
        var go = new GameObject(n); go.transform.SetParent(transform, false); go.transform.localPosition = Vector3.up * y;
        var s = go.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 1f; s.spatialize = true;
        s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 2f; s.maxDistance = 45f; s.dopplerLevel = 0f; return s;
    }

    static AudioClip Pick(AudioClip[] c) => c == null || c.Length == 0 ? null : c[Random.Range(0, c.Length)];
    void Play(AudioSource s, AudioClip[] set, float vol, float pitchJitter = 0.08f)
    {
        var c = Pick(set); if (!c || !s) return;
        s.pitch = Random.Range(1f - pitchJitter, 1f + pitchJitter) * Mathf.Lerp(0.75f, 1f, Time.timeScale);   // heavier in slow-mo
        s.PlayOneShot(c, vol);
    }

    // samurai: sharper, higher swish; layered impact (cut + low thud) for weight
    public void Swing() { Play(src, swings, swingVolume, 0.12f); if (CharacterForm.IsSamurai && src) src.pitch *= 1.18f; }
    public void Unsheathe() => Play(src, unsheathe, 0.7f, 0.04f);
    public void Hit() { Play(src, hits, hitVolume, 0.12f); if (CharacterForm.IsSamurai && slams != null && slams.Length > 0) { var c = Pick(slams); if (c) src.PlayOneShot(c, 0.35f); } }
    public void Slam() => Play(src, slams, 1f, 0.05f);

    void LateUpdate()
    {
        if (!lf || !rf) return;
        float ground = transform.position.y;
        float ly = lf.position.y - ground, ry = rf.position.y - ground;
        // a footfall = the foot coming down to the ground after being lifted
        Foot(ref lDown, ly, ref lPrev); Foot(ref rDown, ry, ref rPrev);
    }

    void Foot(ref bool down, float y, ref float prev)
    {
        bool nowDown = y < 0.13f && y <= prev + 0.002f;
        if (nowDown && !down && Time.time - lastStep > 0.18f)
        {
            lastStep = Time.time;
            var wading = GetComponent<WaterWading>();
            bool inWater = wading && wading.waterHeight - transform.position.y > 0.02f;
            var set = inWater ? waterSteps : CharacterForm.IsSamurai ? samuraiSteps : knightSteps;
            Play(feet, set, inWater ? 0.8f : stepVolume, 0.12f);
        }
        if (y > 0.18f) down = false; else if (nowDown) down = true;
        prev = y;
    }
}
