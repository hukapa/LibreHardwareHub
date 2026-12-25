// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Card of one area on the statistics page: state, headline value, one sentence and a small chart. The whole card is a
/// button that opens the detail of the area.
/// </summary>
public sealed class StatisticsCard : ClickableCard, IWrapGridItem
{
    private const int PadLogical = 16;
    private const int CardLogicalHeight = 268;

    private readonly ChartPainter _painter;
    private AreaSummary _summary;
    private Pen _chevronPen;

    public StatisticsCard(HistoryArea area)
    {
        Area = area;
        Text = HistoryAreas.Title(area);
        _painter = new ChartPainter(this, true);
        ApplyTheme(Theme.Current);
    }

    public HistoryArea Area { get; set; }

    public bool FullRow => false;

    public int HeightForWidth(int width) => LogicalToDeviceUnits(CardLogicalHeight);

    public void SetData(HistoryAnalysis analysis)
    {
        _summary = AreaSummary.Create(analysis, Area);
        _painter.Data = ChartData.Create(analysis, HistoryAreas.Channels(Area)[0]);
        AccessibleName = L($"{Text}: {_summary.State}. {_summary.Message}. Ver detalhes");
        Invalidate();
    }

    public override void ApplyTheme(Theme theme)
    {
        base.ApplyTheme(theme);
        _painter?.ApplyTheme(theme);
        _chevronPen?.Dispose();
        _chevronPen = new Pen(theme.AccentColor, LogicalToDeviceUnits(1) * 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
    }

    protected override void PaintContent(Graphics g, Theme theme)
    {
        if (_summary == null)
            return;

        int pad = LogicalToDeviceUnits(PadLogical);
        int width = Width - (pad * 2);
        int icon = LogicalToDeviceUnits(16);
        int gap = LogicalToDeviceUnits(8);

        // Title, with the state as a coloured dot and its name on the right.
        int row = FluentStyle.UiFontSemibold.Height + LogicalToDeviceUnits(2);
        int y = LogicalToDeviceUnits(14);
        g.DrawImage(AreaSummary.IconOf(Area), new Rectangle(pad, y + ((row - icon) / 2), icon, icon));
        int stateWidth = TextWidth(_summary.State, FluentStyle.UiFontSmallBold);
        Color state = _summary.HasData ? AreaSummary.ColorOf(theme, _summary.Severity) : theme.MutedForegroundColor;
        TextRenderer.DrawText(g, _summary.State, FluentStyle.UiFontSmallBold, new Rectangle(Width - pad - stateWidth, y, stateWidth + 2, row), state, TextLeft);
        int dot = LogicalToDeviceUnits(8);
        FluentStyle.FillRounded(g, state, new RectangleF(Width - pad - stateWidth - dot - LogicalToDeviceUnits(6), y + ((row - dot) / 2f), dot, dot), dot / 2f);
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSemibold, new Rectangle(pad + icon + gap, y, width - icon - stateWidth - dot - (gap * 3), row), theme.ForegroundColor, TextLeft);
        y += row + LogicalToDeviceUnits(8);

        // Headline value and what it is; the maximum on the right.
        int valueHeight = FluentStyle.DisplayFont.Height;
        int valueWidth = TextWidth(_summary.Value, FluentStyle.DisplayFont);
        TextRenderer.DrawText(g, _summary.Value, FluentStyle.DisplayFont, new Rectangle(pad, y, valueWidth + 4, valueHeight), theme.ForegroundColor, TextLeft);
        int baseline = y + valueHeight - FluentStyle.UiFontSmall.Height - LogicalToDeviceUnits(5);
        int detailWidth = TextWidth(_summary.Detail, FluentStyle.UiFontSmall);
        TextRenderer.DrawText(g, _summary.Detail, FluentStyle.UiFontSmall, new Rectangle(Width - pad - detailWidth, baseline, detailWidth + 2, FluentStyle.UiFontSmall.Height), theme.MutedForegroundColor, TextLeft);
        TextRenderer.DrawText(g, _summary.Caption, FluentStyle.UiFontSmall,
            new Rectangle(pad + valueWidth + gap, baseline, width - valueWidth - detailWidth - (gap * 2), FluentStyle.UiFontSmall.Height), theme.MutedForegroundColor, TextLeft);
        y += valueHeight + LogicalToDeviceUnits(2);

        int message = FluentStyle.UiFont.Height + LogicalToDeviceUnits(2);
        TextRenderer.DrawText(g, _summary.Message, FluentStyle.UiFont, new Rectangle(pad, y, width, message), theme.ForegroundColor, TextLeft);
        y += message + LogicalToDeviceUnits(10);

        int footer = LogicalToDeviceUnits(34);
        _painter.Paint(g, new Rectangle(pad, y, width, Height - y - footer), -1);

        Rectangle link = new(pad, Height - footer, width, footer - LogicalToDeviceUnits(4));
        TextRenderer.DrawText(g, L("Ver detalhes"), FluentStyle.UiFontSmallBold, link, theme.AccentColor, TextLeft);
        DrawChevron(g, _chevronPen, pad + TextWidth(L("Ver detalhes"), FluentStyle.UiFontSmallBold) + LogicalToDeviceUnits(Hovered ? 12 : 9), link.Y + (link.Height / 2f) + 1);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _painter.Dispose();
            _chevronPen?.Dispose();
        }

        base.Dispose(disposing);
    }
}
