// Fonts for the on-screen text. On PC the menus use Windows fonts (Georgia, Segoe UI ...). Phones don't have those,
// and asking for a missing font gives text that never shows up - so on phones this picks the phone's own
// serif / sans / Japanese font, or Unity's built-in font as a last resort (null = default GUI font).
using System.Linq;
using UnityEngine;

public static class CoWFonts
{
    static string[] installed;

    public static Font OS(string[] names, int size)
    {
        if (!Application.isMobilePlatform) return Font.CreateDynamicFontFromOSFont(names, size);
        if (installed == null) { try { installed = Font.GetOSInstalledFontNames(); } catch { installed = new string[0]; } }
        string all = string.Join(" ", names).ToLower();
        bool jp = all.Contains("mincho") || all.Contains("gothic") || all.Contains("meiryo");
        bool serif = all.Contains("georgia") || all.Contains("times") || all.Contains("serif") || all.Contains("garamond");
        string[] want = jp ? new[] { "NotoSansCJK", "NotoSerifCJK", "DroidSansFallback", "NotoSansJP" }
                      : serif ? new[] { "NotoSerif", "DroidSerif", "Serif" } : new[] { "Roboto", "NotoSans", "DroidSans", "Sans" };
        foreach (var w in want)
        {
            var hit = installed.FirstOrDefault(n => n.Replace(" ", "").IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0);
            if (hit != null) { var f = Font.CreateDynamicFontFromOSFont(hit, size); if (f) return f; }
        }
        return null;   // Unity's built-in font
    }
}
