namespace HCMv3.Configuration.Dto;

public class ThemeMenuSettingsDto
{
    public string Position { get; set; }

    public string AsideSkin { get; set; }

    public bool FixedAside { get; set; }

    public bool AllowAsideMinimizing { get; set; }

    public bool DefaultMinimizedAside { get; set; }

    public string SubmenuToggle { get; set; }

    public bool SearchActive { get; set; }

    public bool EnableSecondary { get; set; }

    public bool HoverableAside { get; set; }

    /// <summary>
    /// How modules are picked: "burger" or "top". Only the default layout (and Theme14, which is the same
    /// layout in other colours) uses it.
    /// </summary>
    public string ModuleMenuStyle { get; set; }
}

