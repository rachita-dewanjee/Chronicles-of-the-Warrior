using UnityEngine;

// Seats the morning star in the knight's fist like a real mace grip: the haft runs along the knuckle line (little finger
// -> index), through the closed fist, pommel below the little finger, spiked head out past the thumb. Parented to the hand
// bone so the grip holds through every animation.
public class MorningStarGrip : MonoBehaviour
{
    public KnightController knight; public Animator anim; public Vector3 axisLocal;
    int seatedFor = -1;
    void LateUpdate()
    {
        if (!knight || !anim) return;
        int w = knight.CurrentWeapon; if (w != seatedFor) { seatedFor = w; Seat(w); }
    }
    void Seat(int w)
    {
        bool right = w == 1;
        Transform B(HumanBodyBones b) => anim.GetBoneTransform(b);
        var hand = B(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand); if (!hand) return;
        var idx = B(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
        var lit = B(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
        var mid = B(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
        Vector3 axis, fist;
        if (idx && lit && mid)
        {
            axis = (idx.position - lit.position).normalized;                                    // knuckle line = haft direction in a closed fist
            if (axis.y < 0f) axis = -axis;                                                      // carry head-up (reference grip)
            var fingers = (mid.position - hand.position).normalized;
            var palm = Vector3.Cross(fingers, axis).normalized; if (Vector3.Dot(palm, knight.transform.position + Vector3.up - hand.position) < 0f) palm = -palm;   // toward the body ~ palm side
            fist = mid.position + fingers * 0.03f + palm * 0.025f;                              // inside the curled fingers
        }
        else { axis = Vector3.up; fist = hand.position; }
        transform.SetParent(hand, true);
        transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
        transform.position = fist - axis * 0.2f;                                               // pommel just below the little finger
    }
}
