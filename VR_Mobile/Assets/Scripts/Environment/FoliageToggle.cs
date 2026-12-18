using UnityEngine;
using UnityEngine.InputSystem;

// F1: show/hide terrain grass & bushes (isolates vegetation when testing ray tracing stability / performance).
public class FoliageToggle : MonoBehaviour
{
    void Update()
    {
        return;   /* grass toggle retired: F1 is the RTX toggle now */
        foreach (var t in Terrain.activeTerrains) t.drawTreesAndFoliage = !t.drawTreesAndFoliage;
    }


}
