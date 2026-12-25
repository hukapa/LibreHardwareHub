// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>
/// Base of the Bento hardware cards: a header, a fixed-height summary (drawn by the subclass) and a footer with how the day
/// went. The size never changes, so the overview does not move; a click opens the page of the device.
/// </summary>
public abstract partial class BentoCardBase : ClickableCard, IWrapGridItem
{
    private const int HeaderLogical = 58;
    private const int PadLogical = 18;
    private const int FooterLogical = 22;
    private const int MinSummaryLogical = 176;
    private static readonly string OpenText = L("Ver tudo");

    private string _note = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public Image Icon { get; set; }
    public string BadgeText { get; set; } = string.Empty;
    public Color BadgeColor { get; set; } = Color.Empty;

    /// <summary>The device the card stands for (the page a click opens).</summary>
    public IHardware Hardware { get; protected set; }

    /// <summary>Quiet line at the bottom, for example the average and the maximum of the day.</summary>
    public string Note
    {
        get => _note;
        set
        {
            _note = value ?? string.Empty;
            Invalidate();
        }
    }

    /// <summary>Height of the summary area in logical units (without header and paddings).</summary>
    protected abstract int SummaryHeight { get; }

    /// <summary>Draws the summary inside <paramref name="area" />.</summary>
    protected abstract void DrawSummary(Graphics g, Theme theme, Rectangle area);

    /// <summary>Call at the end of a sensor update.</summary>
    protected void EndUpdate()
    {
        AccessibleName = Title;
        Invalidate();
    }

    public bool FullRow => false;

    public int HeightForWidth(int width) => LogicalToDeviceUnits(HeaderLogical + Math.Max(MinSummaryLogical, SummaryHeight) + PadLogical + FooterLogical);

    protected override void PaintContent(Graphics g, Theme theme)
    {
        int pad = LogicalToDeviceUnits(PadLogical);
        int top = LogicalToDeviceUnits(HeaderLogical);
        DrawHeader(g, theme, pad);
        DrawSummary(g, theme, new Rectangle(pad, top, Width - (pad * 2), LogicalToDeviceUnits(Math.Max(MinSummaryLogical, SummaryHeight))));

        // Footer: how the day went, and where a click leads.
        int footer = LogicalToDeviceUnits(FooterLogical);
        Rectangle bounds = new(pad, Height - pad - footer + LogicalToDeviceUnits(8), Width - (pad * 2), footer);
        if (Clickable)
        {
            Color color = Hovered ? theme.AccentColor : theme.MutedForegroundColor;
            int arrow = LogicalToDeviceUnits(12);
            int link = TextWidth(OpenText, FluentStyle.UiFontSmall) + arrow;
            TextRenderer.DrawText(g, OpenText, FluentStyle.UiFontSmall, new Rectangle(bounds.Right - link, bounds.Y, link, footer), color, TextLeft);
            using Pen chevron = new(color, 1.25f);
            DrawChevron(g, chevron, bounds.Right - LogicalToDeviceUnits(3), bounds.Y + (footer / 2f));
            bounds.Width -= link + pad;
        }

        TextRenderer.DrawText(g, _note, FluentStyle.UiFontSmall, bounds, theme.MutedForegroundColor, TextLeft);
    }

    private void DrawHeader(Graphics g, Theme theme, int pad)
    {
        int iconBox = LogicalToDeviceUnits(28);
        int x = pad;

        if (Icon != null)
        {
            // Icon on a barely visible tile (about 6% of the foreground).
            Rectangle iconRect = new(x, pad, iconBox, iconBox);
            FluentStyle.FillRounded(g, Color.FromArgb(15, theme.ForegroundColor), iconRect, LogicalToDeviceUnits(8));
            int inset = LogicalToDeviceUnits(6);
            g.DrawImage(Icon, x + inset, pad + inset, iconBox - (inset * 2), iconBox - (inset * 2));
            x += iconBox + LogicalToDeviceUnits(12);
        }

        int right = Width - pad;
        if (!string.IsNullOrEmpty(BadgeText))
        {
            // Soft pill: state color at about 14% over the surface, hairline border at 25%, crisp text in the state color.
            int badgeHeight = LogicalToDeviceUnits(22);
            int badgeWidth = TextRenderer.MeasureText(BadgeText, FluentStyle.UiFontSmallBold).Width + LogicalToDeviceUnits(18);
            Rectangle badge = new(right - badgeWidth, pad + ((iconBox - badgeHeight) / 2), badgeWidth, badgeHeight);
            Color color = BadgeColor.IsEmpty ? theme.AccentColor : BadgeColor;
            FluentStyle.FillRounded(g, FluentStyle.Blend(theme.SurfaceColor, color, 0.14), badge, badgeHeight / 2f);
            FluentStyle.DrawRounded(g, FluentStyle.Blend(theme.SurfaceColor, color, 0.25), badge, badgeHeight / 2f);
            TextRenderer.DrawText(g, BadgeText, FluentStyle.UiFontSmallBold, badge, color,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            right = badge.Left - LogicalToDeviceUnits(10);
        }

        TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        int textWidth = Math.Max(10, right - x);
        TextRenderer.DrawText(g, Title, FluentStyle.UiFontSemibold, new Rectangle(x, pad - LogicalToDeviceUnits(1), textWidth, LogicalToDeviceUnits(16)), theme.ForegroundColor, flags);
        TextRenderer.DrawText(g, Subtitle, FluentStyle.UiFontSmall, new Rectangle(x, pad + LogicalToDeviceUnits(15), textWidth, LogicalToDeviceUnits(14)), theme.MutedForegroundColor, flags);
    }
}
