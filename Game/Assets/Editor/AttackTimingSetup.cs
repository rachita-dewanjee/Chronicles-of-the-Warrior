using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Measures each attack clip's real strike: samples it on X Bot and finds where the sword hand moves fastest.
// Writes Resources/AttackTimings.txt  (form|state|hitStart|hitEnd|exitAt, normalized) for KnightController.
public static class AttackTimingSetup
{
    static readonly string[] States = { "Light1", "Light2", "Light3", "Heavy", "SprintAttack", "Special", "Spin", "Kick1", "Kick2", "Kick3", "Kick4", "Kick5", "Kick6", "Kick7", "Kick8", "Kick9", "Kick10", "Kick11" };
    public static void RunBatch()
    {
        var bot = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Animations/GreatSword/X Bot.fbx"));
        var an = bot.GetComponent<Animator>(); var hand = an.GetBoneTransform(HumanBodyBones.RightHand); var foot = an.GetBoneTransform(HumanBodyBones.RightFoot);
        var ctl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/Characters/ForgottenKnight/Knight.controller");
        var baseClip = ctl.layers[0].stateMachine.states.Where(s => s.state.motion is AnimationClip).ToDictionary(s => s.state.name, s => (AnimationClip)s.state.motion);
        var sb = new StringBuilder();
        foreach (var (form, res) in new[] { ("Knight", "KnightMoves"), ("Samurai", "SamuraiMoves") })
        {
            var ov = Resources.Load<AnimatorOverrideController>(res); if (!ov) continue;
            foreach (var st in States)
            {
                if (!baseClip.TryGetValue(st, out var bc)) continue;
                var clip = ov[bc] ?? bc; var limb = st.StartsWith("Kick") && st != "Kick6" && st != "Kick7" ? foot : hand;   // Kick6/7 are punches
                int n = 60; Vector3 prev = Vector3.zero; float best = 0f; int bi = 0; var sp = new float[n];
                for (int i = 0; i < n; i++)
                {
                    clip.SampleAnimation(bot, clip.length * i / (n - 1f)); var p = limb.position - bot.transform.position;
                    if (i > 0) { sp[i] = (p - prev).magnitude; if (sp[i] > best) { best = sp[i]; bi = i; } }
                    prev = p;
                }
                // strike window: around the peak while speed stays above 45% of it
                int a = bi, b = bi; while (a > 1 && sp[a - 1] > best * 0.45f) a--; while (b < n - 1 && sp[b + 1] > best * 0.45f) b++;
                float hs = Mathf.Max(0.05f, (a - 1) / (n - 1f)), he = Mathf.Min(0.95f, (b + 1) / (n - 1f)), ex = Mathf.Clamp(he + 0.25f, 0.6f, 0.92f);
                sb.AppendLine($"{form}|{st}|{hs:0.000}|{he:0.000}|{ex:0.000}");
                Debug.Log($"[Timing] {form} {st} ({clip.name}): hit {hs:0.00}-{he:0.00} exit {ex:0.00}");
            }
        }
        System.IO.File.WriteAllText("Assets/Resources/AttackTimings.txt", sb.ToString()); AssetDatabase.Refresh();
        EditorApplication.Exit(0);
    }
}
