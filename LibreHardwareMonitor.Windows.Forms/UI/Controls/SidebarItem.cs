using System.Drawing;

namespace LibreHardwareMonitor.Windows.Forms.UI.Controls
{
    /// <summary>A navigation entry of the <see cref="SidebarPanel" />; entries sharing a section are listed under one caption.</summary>
    /// <param name="Tag">What the entry opens; it identifies the entry.</param>
    /// <param name="Section">Caption the entry is listed under; empty for none.</param>
    /// <param name="Footer">True for an entry pinned to the bottom of the pane, outside the scrolling list (it has no section).</param>
    /// <param name="Shortcut">Keyboard shortcut shown in the tooltip, for example "Ctrl+7"; empty when there is none.</param>
    public sealed record SidebarItem(string Text, Image Image, object Tag, string Section = "", bool Footer = false, string Shortcut = "");
}
