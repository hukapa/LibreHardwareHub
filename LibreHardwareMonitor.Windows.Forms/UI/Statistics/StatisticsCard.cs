// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// One component of the statistics page: a min / average / max table, the time above the thresholds and a sparkline of
/// the main channel with its gaps left blank. Everything is prepared in <see cref="SetData" />; painting only draws
/// (shared fonts, pens kept per theme, the point buffer reused).
/// </summary>
public sealed class StatisticsCard : Control, IThemedControl, IWrapGridItem
{
    private const int PadLogical = 16;
    private const int HeaderLogical = 30;
    private const int RowLogical = 22;
    private const int NoteLogical = 22;
    private const int ChartLogical = 70;
    private const int ChartPoints = 120;
    private const TextFormatFlags AlignLeft = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
    private const TextFormatFlags AlignRight = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;

    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    private readonly List<(string Name, string Min, string Avg, string Max)> _rows = new();
    private readonly HistoryChannel[] _channels;
    private readonly HistoryChannel _chartChannel;
    private float[] _series = Array.Empty<float>();
    private PointF[] _points = Array.Empty<PointF>();
    private float _chartMin;
    private float _chartMax;
    private string _note = string.Empty;
    private string _chartCaption = string.Empty;
    private Pen _linePen;
    private Pen _gridPen;

    public StatisticsCard(string title, HistoryChannel chartChannel, params HistoryChannel[] channels)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Text = title;
        _chartChannel = chartChannel;
        _channels = channels;
        ApplyTheme(Theme.Current);
    }

    public bool FullRow => false;

    public int HeightForWidth(int width) =>
        LogicalToDeviceUnits((PadLogical * 2) + HeaderLogical + (RowLogical * (Math.Max(1, _channels.Length) + 1)) + NoteLogical + ChartLogical + 8);

    /// <summary>Fills the table and the chart from an analysis; <paramref name="note" /> is the line under the table.</summary>
    public void SetData(HistoryAnalysis analysis, string note)
    {
        _rows.Clear();
        foreach (HistoryChannel ch in _channels)
        {
            ChannelSummary s = analysis.Channels[(int)ch];
            string unit = HistoryChannels.Unit(ch);
            _rows.Add(($"{HistoryChannels.Name(ch)} ({unit})", Format(s.Min, ch), Format(s.Avg, ch), Format(s.Max, ch)));
        }

        _note = note ?? string.Empty;
        // Never more slots than minutes, or a short period would show every other slot as a gap.
        _series = analysis.Series(_chartChannel, Math.Clamp(analysis.PeriodMinutes, 2, ChartPoints));
        if (_points.Length != _series.Length)
            _points = new PointF[_series.Length];

        _chartMin = float.NaN;
        _chartMax = float.NaN;
        foreach (float v in _series)
        {
            if (float.IsNaN(v))
                continue;
            if (float.IsNaN(_chartMin) || v < _chartMin)
                _chartMin = v;
            if (float.IsNaN(_chartMax) || v > _chartMax)
                _chartMax = v;
        }

        _chartCaption = float.IsNaN(_chartMin)
            ? $"{HistoryChannels.Name(_chartChannel)}: sem leituras no período"
            : $"{HistoryChannels.Name(_chartChannel)} (média por intervalo): {Format(_chartMin, _chartChannel)} a {Format(_chartMax, _chartChannel)} {HistoryChannels.Unit(_chartChannel)}";
        Invalidate();
    }

    public void ApplyTheme(Theme theme)
    {
        _linePen?.Dispose();
        _gridPen?.Dispose();
        _linePen = new Pen(theme.AccentColor, LogicalToDeviceUnits(1) * 1.5f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        _gridPen = new Pen(theme.LineColor);
        BackColor = theme.BackgroundColor;
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _linePen?.Dispose();
            _gridPen?.Dispose();
        }

        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 1 || Height <= 1)
            return;

        Graphics g = e.Graphics;
        Theme theme = Theme.Current;
        g.Clear(Parent?.BackColor ?? theme.BackgroundColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        RectangleF bounds = new(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float radius = LogicalToDeviceUnits(10);
        FluentStyle.FillRounded(g, theme.SurfaceColor, bounds, radius);
        FluentStyle.DrawRounded(g, theme.SurfaceStrokeColor, bounds, radius, 1f);

        int pad = LogicalToDeviceUnits(PadLogical);
        int width = Width - (pad * 2);
        int y = pad;
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSemibold, new Rectangle(pad, y, width, LogicalToDeviceUnits(HeaderLogical) - LogicalToDeviceUnits(8)), theme.ForegroundColor, AlignLeft);
        y += LogicalToDeviceUnits(HeaderLogical);

        y = DrawTable(g, theme, pad, y, width);
        TextRenderer.DrawText(g, _note, FluentStyle.UiFontSmall, new Rectangle(pad, y, width, LogicalToDeviceUnits(NoteLogical)), theme.MutedForegroundColor, AlignLeft);
        y += LogicalToDeviceUnits(NoteLogical) + LogicalToDeviceUnits(8);

        DrawChart(g, theme, new Rectangle(pad, y, width, Height - y - pad));
    }

    private int DrawTable(Graphics g, Theme theme, int x, int y, int width)
    {
        int row = LogicalToDeviceUnits(RowLogical);
        int column = Math.Min(LogicalToDeviceUnits(64), width / 6);
        int nameWidth = Math.Max(10, width - (column * 3));

        TextRenderer.DrawText(g, "Mín", FluentStyle.UiFontSmallBold, new Rectangle(x + nameWidth, y, column, row), theme.MutedForegroundColor, AlignRight);
        TextRenderer.DrawText(g, "Média", FluentStyle.UiFontSmallBold, new Rectangle(x + nameWidth + column, y, column, row), theme.MutedForegroundColor, AlignRight);
        TextRenderer.DrawText(g, "Máx", FluentStyle.UiFontSmallBold, new Rectangle(x + nameWidth + (column * 2), y, column, row), theme.MutedForegroundColor, AlignRight);
        y += row;

        foreach ((string name, string min, string avg, string max) in _rows)
        {
            g.DrawLine(_gridPen, x, y, x + width, y);
            TextRenderer.DrawText(g, name, FluentStyle.UiFontSmall, new Rectangle(x, y, nameWidth, row), theme.MutedForegroundColor, AlignLeft);
            TextRenderer.DrawText(g, min, FluentStyle.MonoFontSmall, new Rectangle(x + nameWidth, y, column, row), theme.ForegroundColor, AlignRight);
            TextRenderer.DrawText(g, avg, FluentStyle.MonoFontSmall, new Rectangle(x + nameWidth + column, y, column, row), theme.ForegroundColor, AlignRight);
            TextRenderer.DrawText(g, max, FluentStyle.MonoFontSmall, new Rectangle(x + nameWidth + (column * 2), y, column, row), theme.ForegroundColor, AlignRight);
            y += row;
        }

        return y + LogicalToDeviceUnits(2);
    }

    // Sparkline over a subtle panel; a run of empty slots (application closed, computer asleep) breaks the line.
    private void DrawChart(Graphics g, Theme theme, Rectangle area)
    {
        if (area.Height <= 0 || area.Width <= 0)
            return;

        int caption = LogicalToDeviceUnits(16);
        TextRenderer.DrawText(g, _chartCaption, FluentStyle.UiFontMini, new Rectangle(area.X, area.Y, area.Width, caption), theme.MutedForegroundColor, AlignLeft);
        Rectangle plot = new(area.X, area.Y + caption, area.Width, Math.Max(1, area.Height - caption));
        FluentStyle.FillRounded(g, theme.SubtleSurfaceColor, plot, LogicalToDeviceUnits(6));
        if (float.IsNaN(_chartMin) || _series.Length < 2)
            return;

        // A flat series (or almost) is drawn through the middle instead of along the bottom edge.
        float range = _chartMax - _chartMin;
        float low = range < 1f ? _chartMin - ((1f - range) / 2f) : _chartMin;
        range = Math.Max(1f, range);
        float inset = LogicalToDeviceUnits(4);
        float step = (plot.Width - (inset * 2)) / (_series.Length - 1);
        int run = 0;
        for (int i = 0; i <= _series.Length; i++)
        {
            float v = i < _series.Length ? _series[i] : float.NaN;
            if (!float.IsNaN(v))
            {
                _points[run++] = new PointF(plot.X + inset + (i * step), plot.Bottom - inset - ((v - low) / range * (plot.Height - (inset * 2))));
                continue;
            }

            // A lone point between two gaps is drawn as a short dash so it does not vanish.
            if (run == 1)
                g.DrawLine(_linePen, _points[0].X - 1, _points[0].Y, _points[0].X + 1, _points[0].Y);
            else if (run > 1)
                DrawRun(g, run);

            run = 0;
        }
    }

    // DrawLines needs an exact-length array; drawing segment by segment keeps the shared buffer allocation free.
    private void DrawRun(Graphics g, int count)
    {
        for (int i = 1; i < count; i++)
            g.DrawLine(_linePen, _points[i - 1], _points[i]);
    }

    private static string Format(float value, HistoryChannel ch) =>
        float.IsNaN(value) ? "-" : value.ToString("F" + HistoryChannels.Decimals(ch), Pt);
}
