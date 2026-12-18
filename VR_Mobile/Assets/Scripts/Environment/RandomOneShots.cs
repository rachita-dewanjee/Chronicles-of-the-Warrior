using UnityEngine;

// Plays a random clip from the set at random intervals (gentle wave washes out at sea), with small pitch/volume variation
// so the bed never sounds like an obvious loop. 3D, so it pans and attenuates with the listener.
[RequireComponent(typeof(AudioSource))]
public class RandomOneShots : MonoBehaviour
{
    public AudioClip[] clips;
    public Vector2 interval = new Vector2(2.5f, 5f), volume = new Vector2(0.5f, 0.9f), pitch = new Vector2(0.9f, 1.08f);
    AudioSource src; float next;

    void Start() { src = GetComponent<AudioSource>(); next = Time.time + Random.Range(0f, interval.y); }

    void Update()
    {
        if (clips == null || clips.Length == 0 || Time.time < next) return;
        src.pitch = Random.Range(pitch.x, pitch.y);
        src.PlayOneShot(clips[Random.Range(0, clips.Length)], Random.Range(volume.x, volume.y));
        next = Time.time + Random.Range(interval.x, interval.y);
    }
}
