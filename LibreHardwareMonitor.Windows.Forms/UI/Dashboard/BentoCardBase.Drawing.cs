// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Drawing of a component card: header, figures, lines of detail and footer.</summary>
public abstract partial class BentoCardBase
{
    private const int PadLogical = 18;
    private const int HeaderLogical = 64;
    private const int FigureLogical = 72;
    private const int RowLogical = 25;
    private const int FooterLogical = 40;
    private static readonly string OpenText = L("Ver tudo");

    public int HeightForWidth(int width) => LogicalToDeviceUnits(HeaderLogical + FigureLogical + (MaxRows * RowLogical) + FooterLogical);

    /// <summary>Draws in the space left under the lines of detail (nothing by default).</summary>
    protected virtual void DrawExtra(Graphics g, Theme theme, Rectangle area)
    {
    }

    protected override void PaintContent(Graphics g, Theme theme)
    {
        int pad = LogicalToDeviceUnits(PadLogical);
        int width = Width - (pad * 2);
        int y = LogicalToDeviceUnits(HeaderLogical);
        DrawHeader(g, theme, pad);

        int gap = LogicalToDeviceUnits(24);
        int figureWidth = (width - gap) / 2;
        for (int i = 0; i < _figures.Length; i++)
            DrawFigure(g, theme, _figures[i], new Rectangle(pad + (i * (figureWidth + gap)), y, figureWidth, LogicalToDeviceUnits(FigureLogical)));

        y += LogicalToDeviceUnits(FigureLogical);
        int row = LogicalToDeviceUnits(RowLogical);
        using SolidBrush line = new(theme.LineColor);
        for (int i = 0; i < _rows.Count; i++)
        {
            Rectangle bounds = new(pad, y + (i * row), width, row);
            g.FillRectangle(line, bounds.X, bounds.Y, bounds.Width, 1);
            DrawRow(g, theme, bounds, _rows[i].Label, _rows[i].Value, _rows[i].Color ?? theme.ForegroundColor);
        }

        int free = (MaxRows - _rows.Count) * row;
        if (free > 0)
        {
            Rectangle extra = new(pad, y + (_rows.Count * row), width, free);
            DrawExtra(g, theme, extra);
        }

        DrawFooter(g, theme, new Rectangle(pad, y + (MaxRows * row) + LogicalToDeviceUnits(8), width, LogicalToDeviceUnits(22)));
    }

    private void DrawHeader(Graphics g, Theme theme, int pad)
    {
        int iconBox = LogicalToDeviceUnits(32);
        FluentStyle.FillRounded(g, Color.FromArgb(15, theme.ForegroundColor), new Rectangle(pad, pad, iconBox, iconBox), LogicalToDeviceUnits(8));
        int inset = LogicalToDeviceUnits(8);
        g.DrawImage(Icon, pad + inset, pad + inset, iconBox - (inset * 2), iconBox - (inset * 2));

        int x = pad + iconBox + LogicalToDeviceUnits(12);
        int right = Width - pad;
        if (_badgeText != null)
        {
            // Soft pill: the state color at about 14% over the surface, with crisp text in the same color.
            int height = LogicalToDeviceUnits(22);
            int width = TextWidth(_badgeText, FluentStyle.UiFontSmallBold) + LogicalToDeviceUnits(20);
            Rectangle badge = new(right - width, pad + ((iconBox - height) / 2), width, height);
            FluentStyle.FillRounded(g, FluentStyle.Blend(theme.SurfaceColor, _badgeColor, 0.14), badge, height / 2f);
            FluentStyle.DrawRounded(g, FluentStyle.Blend(theme.SurfaceColor, _badgeColor, 0.25), badge, height / 2f);
            TextRenderer.DrawText(g, _badgeText, FluentStyle.UiFontSmallBold, badge, _badgeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            right = badge.Left - LogicalToDeviceUnits(10);
        }

        int half = iconBox / 2;
        TextRenderer.DrawText(g, Title, FluentStyle.UiFontSemibold, new Rectangle(x, pad, right - x, half), theme.ForegroundColor, TextLeft);
        TextRenderer.DrawText(g, Model, FluentStyle.UiFontSmall, new Rectangle(x, pad + half, right - x, half), theme.MutedForegroundColor, TextLeft);
    }

    // Label, number with the unit on the same baseline, bar.
    private void DrawFigure(Graphics g, Theme theme, Figure figure, Rectangle bounds)
    {
        int label = LogicalToDeviceUnits(16);
        TextRenderer.DrawText(g, figure.Label, FluentStyle.UiFontSmall, new Rectangle(bounds.X, bounds.Y, bounds.Width, label), theme.MutedForegroundColor, TextLeft);

        string value = figure.Value ?? "--";
        int height = LogicalToDeviceUnits(30);
        int width = TextWidth(value, FluentStyle.DisplayFont);
        TextRenderer.DrawText(g, value, FluentStyle.DisplayFont, new Rectangle(bounds.X, bounds.Y + label, bounds.Width, height), figure.Color ?? theme.ForegroundColor, TextLeft);
        if (figure.Unit != null && figure.Value != null)
        {
            int unitX = width + LogicalToDeviceUnits(4);
            TextRenderer.DrawText(g, figure.Unit, FluentStyle.UiFont, new Rectangle(bounds.X + unitX, bounds.Y + label + LogicalToDeviceUnits(4), bounds.Width - unitX, height - LogicalToDeviceUnits(4)),
                theme.MutedForegroundColor, TextLeft);
        }

        if (figure.Ratio is not float ratio)
            return;

        RectangleF bar = new(bounds.X, bounds.Y + label + height + LogicalToDeviceUnits(4), bounds.Width, LogicalToDeviceUnits(4));
        FluentStyle.FillRounded(g, TrackColor(theme), bar, bar.Height / 2f);
        bar.Width = Math.Max(bar.Height, bar.Width * Math.Clamp(ratio, 0f, 1f));
        FluentStyle.FillRounded(g, figure.Color ?? theme.AccentColor, bar, bar.Height / 2f);
    }

    /// <summary>Quiet background of the bars.</summary>
    protected static Color TrackColor(Theme theme) => Color.FromArgb(30, theme.MutedForegroundColor);

    // The value keeps its space; the label gives way.
    private void DrawRow(Graphics g, Theme theme, Rectangle bounds, string label, string value, Color color)
    {
        int gap = LogicalToDeviceUnits(12);
        int labelWidth = Math.Min(TextWidth(label, FluentStyle.UiFontSmall), bounds.Width / 2);
        TextRenderer.DrawText(g, label, FluentStyle.UiFontSmall, new Rectangle(bounds.X, bounds.Y, labelWidth, bounds.Height), theme.MutedForegroundColor, TextLeft);
        TextRenderer.DrawText(g, value, FluentStyle.UiFontSmallBold, new Rectangle(bounds.X + labelWidth + gap, bounds.Y, bounds.Width - labelWidth - gap, bounds.Height), color, TextRight);
    }

    // How the day went, and where a click leads.
    private void DrawFooter(Graphics g, Theme theme, Rectangle bounds)
    {
        if (Clickable)
        {
            Color color = Hovered ? theme.AccentColor : theme.MutedForegroundColor;
            int link = TextWidth(OpenText, FluentStyle.UiFontSmall) + LogicalToDeviceUnits(12);
            TextRenderer.DrawText(g, OpenText, FluentStyle.UiFontSmall, new Rectangle(bounds.Right - link, bounds.Y, link, bounds.Height), color, TextLeft);
            using Pen chevron = new(color, 1.25f);
            DrawChevron(g, chevron, bounds.Right - LogicalToDeviceUnits(3), bounds.Y + (bounds.Height / 2f));
            bounds.Width -= link + LogicalToDeviceUnits(PadLogical);
        }

        TextRenderer.DrawText(g, _note, FluentStyle.UiFontSmall, bounds, theme.MutedForegroundColor, TextLeft);
    }
}
