// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Controls;

/// <summary>
/// Tabs of a page: icon and name, with an accent line under the open one. They spread over the page and, when it is narrow,
/// come closer together and lose the icons, so all of them are always in sight.
/// </summary>
public sealed class PageTabs : SegmentedBar
{
    private const int IconLogicalSize = 16;
    private const int IconLogicalGap = 8;
    private const int SideLogicalRoom = 16;

    private Image[] _icons = Array.Empty<Image>();

    public PageTabs()
    {
        Height = LogicalToDeviceUnits(44);
    }

    protected override int Inset => 0;

    private int IconRoom => LogicalToDeviceUnits(IconLogicalSize + IconLogicalGap);

    public void SetItems(string[] items, Image[] icons, int selected)
    {
        _icons = icons;
        SetItems(items, selected);
    }

    protected override int ItemPadding(int texts) => _icons.Length == 0
        ? 0
        : Math.Clamp((Width - texts) / _icons.Length, LogicalToDeviceUnits(8), IconRoom + LogicalToDeviceUnits(SideLogicalRoom * 2));

    // The page gives the width.
    protected override void FitWidth(int width)
    { }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        Arrange();
    }

    protected override void PaintTrack(Graphics g, Theme theme, Color parent)
    {
        using Pen pen = new(theme.LineColor);
        g.DrawLine(pen, 0, Height - 1, Width, Height - 1);
    }

    protected override void PaintItem(Graphics g, Theme theme, Color parent, Rectangle item, int index, bool selected, bool hover)
    {
        int line = LogicalToDeviceUnits(3);
        Rectangle inner = Rectangle.Inflate(item, -LogicalToDeviceUnits(2), -LogicalToDeviceUnits(5));
        float radius = LogicalToDeviceUnits(FluentStyle.ControlCornerLogical);
        if (hover && !selected)
            FluentStyle.FillRounded(g, FluentStyle.Blend(parent, theme.ForegroundColor, 0.07), inner, radius);
        else if (selected && Focused && ShowFocusCues)
            FluentStyle.DrawRounded(g, theme.AccentColor, inner, radius);

        int text = TextWidthOf(index);
        bool icon = item.Width - text >= IconRoom + LogicalToDeviceUnits(SideLogicalRoom);
        int x = item.X + ((item.Width - text - (icon ? IconRoom : 0)) / 2);
        if (icon)
        {
            int size = LogicalToDeviceUnits(IconLogicalSize);
            g.DrawImage(_icons[index], x, (Height - size) / 2, size, size);
            x += IconRoom;
        }

        // A little more than the measured text, which is the widest it can be.
        Rectangle bounds = new(x - line, 0, text + (line * 2), Height);
        TextRenderer.DrawText(g, TextOf(index), selected ? FluentStyle.UiFontSemibold : FluentStyle.UiFont, bounds, selected ? theme.ForegroundColor : theme.MutedForegroundColor, Centered);
        if (selected)
            FluentStyle.FillRounded(g, theme.AccentColor, new RectangleF(inner.X, Height - line, inner.Width, line), line / 2f);
    }
}
