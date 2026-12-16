using System.Windows.Media;

namespace Maestro.Wpf;

public static class Theme
{
    // The vatSys colours, fonts, and bevels come from VatSysExtensions.Wpf. These colours are only for Maestro.

    public static SolidColorBrush UnstableColor { get; set; } = new(System.Drawing.Color.FromArgb(255, 255, 205, 105).ToWindowsColor());
    public static SolidColorBrush StableColor { get; set; } = new(System.Drawing.Color.FromArgb(255, 0, 0, 96).ToWindowsColor());
    public static SolidColorBrush SuperStableColor { get; set; } = new(System.Drawing.Color.FromArgb(255, 255, 255, 255).ToWindowsColor());
    public static SolidColorBrush FrozenColor { get; set; } = new(System.Drawing.Color.FromArgb(255, 96, 0, 0).ToWindowsColor());
    public static SolidColorBrush LandedColor { get; set; } = new(System.Drawing.Color.FromArgb(255, 0, 235, 235).ToWindowsColor());

    public static SolidColorBrush Expedite { get; set; } = new(System.Drawing.Color.FromArgb(255, 0, 105, 0).ToWindowsColor());
    public static SolidColorBrush NoDelay { get; set; } = new(System.Drawing.Color.FromArgb(255, 0, 0, 96).ToWindowsColor());
    public static SolidColorBrush DelayMinor { get; set; } = new(System.Drawing.Color.FromArgb(255, 0, 235, 235).ToWindowsColor());
    public static SolidColorBrush TmaPressure { get; set; } = new(System.Drawing.Color.FromArgb(255, 255, 255, 255).ToWindowsColor());
    public static SolidColorBrush DelayMajor { get; set; } = new(System.Drawing.Color.FromArgb(255, 235, 235, 0).ToWindowsColor());
}
