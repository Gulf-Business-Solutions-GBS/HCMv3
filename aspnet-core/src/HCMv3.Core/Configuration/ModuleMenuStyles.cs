using System;

namespace HCMv3.Configuration;

/// <summary>
/// How the user picks a module: from a burger menu, or from tabs across the top. Whichever is chosen, the
/// left menu then shows that module's own screens.
/// </summary>
public static class ModuleMenuStyles
{
    public const string Burger = "burger";

    public const string Top = "top";

    /// <summary>
    /// Anything that is not a known style becomes the burger menu, so a bad or missing value can never
    /// leave somebody without a way to change module.
    /// </summary>
    public static string Normalize(string value)
    {
        return string.Equals(value?.Trim(), Top, StringComparison.OrdinalIgnoreCase) ? Top : Burger;
    }
}
