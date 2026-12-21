// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>One line of a <see cref="BarListCard" />: name, share of the longest bar (0 to 1), value and an optional second value.</summary>
public readonly record struct BarItem(string Name, double Share, string Value, string Extra = null);

/// <summary>Card with a ranked list of horizontal bars (time per program, time per temperature band).</summary>
public sealed class BarListCard : Control, IThemedControl, IWrapGridItem
{
    private const int PadLogical = 16;
    private const int HeaderLogical = 58;
    private const int RowLogical = 30;
    private const TextFormatFlags NameFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding;
    private const TextFormatFlags ValueFlags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    private readonly List<BarItem> _items = new();
    private readonly string _subtitle;
    private readonly string _empty;
    private int _nameWidth;
    private int _valueWidth;
    private int _extraWidth;

    public BarListCard(string title, string subtitle, string empty)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Text = title;
        _subtitle = subtitle;
        _empty = empty;
        Height = HeightForWidth(0);
    }

    public bool FullRow => false;

    public int HeightForWidth(int width) => LogicalToDeviceUnits(HeaderLogical + (RowLogical * Math.Max(1, _items.Count)) + PadLogical);

    public void SetItems(IEnumerable<BarItem> items)
    {
        _items.Clear();
        _items.AddRange(items);
        _nameWidth = _valueWidth = _extraWidth = 0;
        foreach (BarItem item in _items)
        {
            _nameWidth = Math.Max(_nameWidth, Measure(item.Name, FluentStyle.UiFont));
            _valueWidth = Math.Max(_valueWidth, Measure(item.Value, FluentStyle.UiFontSemibold));
            _extraWidth = Math.Max(_extraWidth, Measure(item.Extra, FluentStyle.UiFontSmall));
        }

        Height = HeightForWidth(Width);
        Invalidate();
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        Invalidate();
    }

    private static int Measure(string text, Font font) =>
        string.IsNullOrEmpty(text) ? 0 : TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width + 2;

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.BackgroundColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        RectangleF bounds = new(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        FluentStyle.FillRounded(g, theme.SurfaceColor, bounds, LogicalToDeviceUnits(theme.CornerRadius + 2));
        FluentStyle.DrawRounded(g, theme.SurfaceStrokeColor, bounds, LogicalToDeviceUnits(theme.CornerRadius + 2));

        int pad = LogicalToDeviceUnits(PadLogical);
        int width = Width - (pad * 2);
        int y = LogicalToDeviceUnits(12);
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSemibold, new Rectangle(pad, y, width, FluentStyle.UiFontSemibold.Height), theme.ForegroundColor, NameFlags);
        y += FluentStyle.UiFontSemibold.Height + LogicalToDeviceUnits(2);
        TextRenderer.DrawText(g, _subtitle, FluentStyle.UiFontSmall, new Rectangle(pad, y, width, FluentStyle.UiFontSmall.Height), theme.MutedForegroundColor, NameFlags);

        y = LogicalToDeviceUnits(HeaderLogical);
        int row = LogicalToDeviceUnits(RowLogical);
        if (_items.Count == 0)
        {
            TextRenderer.DrawText(g, _empty, FluentStyle.UiFont, new Rectangle(pad, y, width, row), theme.MutedForegroundColor, NameFlags);
            return;
        }

        int gap = LogicalToDeviceUnits(12);
        int nameWidth = Math.Min(_nameWidth, width * 2 / 5);
        int extra = _extraWidth > 0 && width > LogicalToDeviceUnits(330) ? _extraWidth + gap : 0;
        int barLeft = pad + nameWidth + gap;
        int barWidth = Math.Max(LogicalToDeviceUnits(20), Width - pad - _valueWidth - extra - gap - barLeft);
        int thickness = LogicalToDeviceUnits(8);
        Color track = FluentStyle.Blend(theme.SurfaceColor, theme.ForegroundColor, 0.06);
        foreach (BarItem item in _items)
        {
            TextRenderer.DrawText(g, item.Name, FluentStyle.UiFont, new Rectangle(pad, y, nameWidth, row), theme.ForegroundColor, NameFlags);
            RectangleF bar = new(barLeft, y + ((row - thickness) / 2f), barWidth, thickness);
            FluentStyle.FillRounded(g, track, bar, thickness / 2f);
            if (item.Share > 0)
            {
                bar.Width = (float)Math.Max(thickness, barWidth * Math.Min(1, item.Share));
                FluentStyle.FillRounded(g, theme.AccentColor, bar, thickness / 2f);
            }

            TextRenderer.DrawText(g, item.Value, FluentStyle.UiFontSemibold, new Rectangle(barLeft + barWidth + gap, y, _valueWidth, row), theme.ForegroundColor, ValueFlags);
            if (extra > 0)
                TextRenderer.DrawText(g, item.Extra, FluentStyle.UiFontSmall, new Rectangle(Width - pad - _extraWidth, y, _extraWidth, row), theme.MutedForegroundColor, ValueFlags);
            y += row;
        }
    }
}
