// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Wide button of a component page that opens what can be done about it: its tuning, the control of the fans.</summary>
public sealed class ActionCard : ClickableCard
{
    private const int PadLogical = 18;
    private const int HeightLogical = 64;

    private Image _icon;
    private string _detail = string.Empty;
    private Pen _chevronPen;

    public ActionCard()
    {
        Height = LogicalToDeviceUnits(HeightLogical);
    }

    public void Set(Image icon, string title, string detail)
    {
        _icon = icon;
        _detail = detail;
        Text = title;
        AccessibleName = $"{title}. {detail}";
        Invalidate();
    }

    public override void ApplyTheme(Theme theme)
    {
        base.ApplyTheme(theme);
        _chevronPen?.Dispose();
        _chevronPen = new Pen(theme.AccentColor, LogicalToDeviceUnits(1) * 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
    }

    protected override void PaintContent(Graphics g, Theme theme)
    {
        if (_icon == null || _chevronPen == null)
            return;

        int pad = LogicalToDeviceUnits(PadLogical);
        int icon = LogicalToDeviceUnits(20);
        int x = pad + icon + LogicalToDeviceUnits(14);
        int width = Width - x - (pad * 2);
        int half = Height / 2;
        int inset = LogicalToDeviceUnits(12);
        g.DrawImage(_icon, pad, (Height - icon) / 2, icon, icon);
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSemibold, new Rectangle(x, inset, width, half - inset), Hovered ? theme.AccentColor : theme.ForegroundColor, TextLeft);
        TextRenderer.DrawText(g, _detail, FluentStyle.UiFontSmall, new Rectangle(x, half, width, half - inset), theme.MutedForegroundColor, TextLeft);
        DrawChevron(g, _chevronPen, Width - pad - LogicalToDeviceUnits(Hovered ? 1 : 4), Height / 2f);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _chevronPen?.Dispose();

        base.Dispose(disposing);
    }
}
