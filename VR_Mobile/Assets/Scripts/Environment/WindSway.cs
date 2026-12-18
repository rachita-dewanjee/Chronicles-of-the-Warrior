using UnityEngine;

// Cheap wind for the glade: every child (tree/bush, pivot at its base) leans and sways with gusty Perlin noise.
public class WindSway : MonoBehaviour
{
    public float strength = 2.2f, gustSpeed = 0.35f, flutter = 1.6f; public Vector3 windDir = new Vector3(1f, 0f, 0.4f);
    Transform[] items; Quaternion[] baseRot; float[] seed;

    void Start()
    {
        int n = transform.childCount; items = new Transform[n]; baseRot = new Quaternion[n]; seed = new float[n];
        for (int i = 0; i < n; i++) { items[i] = transform.GetChild(i); baseRot[i] = items[i].localRotation; seed[i] = Random.value * 100f; }
    }

    void Update()
    {
        float t = Time.time; var axis = Vector3.Cross(Vector3.up, windDir.normalized);
        for (int i = 0; i < items.Length; i++)
        {
            var p = items[i].position; float gust = Mathf.PerlinNoise(p.x * 0.03f + t * gustSpeed, p.z * 0.03f);   // gust fronts roll across the glade
            float a = strength * (0.4f + gust) + Mathf.Sin(t * flutter + seed[i]) * 0.6f * gust;
            items[i].localRotation = Quaternion.AngleAxis(a, axis) * baseRot[i];
        }
    }
}
