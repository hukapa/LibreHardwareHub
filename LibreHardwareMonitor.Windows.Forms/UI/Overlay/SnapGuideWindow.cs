// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Overlay;

/// <summary>
/// One alignment line over the screen while the HUD is dragged. Never takes the focus or the clicks, and only lives for the
/// duration of the drag.
/// </summary>
internal sealed class SnapGuideWindow : Form
{
    private const int WsExTransparent = 0x00000020;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;
    private const int WsExTopMost = 0x00000008;

    public SnapGuideWindow()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Theme.Current.AccentColor;
        Opacity = 0.9;
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WsExTransparent | WsExToolWindow | WsExNoActivate | WsExTopMost;
            return cp;
        }
    }

    /// <summary>Shows the line at <paramref name="bounds" />, or hides it when null.</summary>
    public void ShowAt(Rectangle? bounds)
    {
        // Windows enforces a minimum size while a window is being created, so the thin bounds only hold after that.
        if (!IsHandleCreated)
            CreateHandle();

        if (bounds is { } area)
            Bounds = area;

        if (Visible != bounds.HasValue)
            Visible = bounds.HasValue;
    }
}
