using UnityEngine;
using UnityEngine.InputSystem;

// Test helper: K toggles knight <-> samurai form.
public class FormToggleKey : MonoBehaviour
{
    public static bool Immortal;                       // arena: nobody takes damage (hits still react)
    void Awake() { Immortal = true; }
    void OnDestroy() { Immortal = false; }
    void Update()
    {
        var kb = Keyboard.current; if (kb == null || !kb.kKey.wasPressedThisFrame) return;
        var f = GetComponent<CharacterForm>(); if (f) f.SetSamurai(!CharacterForm.IsSamurai);
    }
}
