// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Draws a <see cref="ChartData" /> for a card (compact) or for the detail page. The geometry of a timeline is built when
/// the data or the size changes, and pens and brushes when the theme changes: painting only draws.
/// </summary>
public sealed class ChartPainter : IDisposable
{
    private const TextFormatFlags AxisLeft = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
    private const TextFormatFlags AxisBottom = TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

    private readonly Control _owner;
    private readonly bool _compact;
    private GraphicsPath _line;
    private GraphicsPath _band;
    private Rectangle _builtFor;
    private ChartData _data;
    private Pen _linePen, _gridPen, _limitPen, _whiskerPen, _averagePen, _hoverPen;
    private SolidBrush _barBrush, _bandBrush, _emptyBrush, _hoverBrush, _pointBrush;

    public ChartPainter(Control owner, bool compact)
    {
        _owner = owner;
        _compact = compact;
        ApplyTheme(Theme.Current);
    }

    public ChartData Data
    {
        get => _data;
        set
        {
            _data = value;
            _builtFor = Rectangle.Empty;
            AxisWidth = 0;
            if (value is not { HasData: true })
                return;

            // As wide as the longest label ("3 000 RPM" needs more than "80 °C").
            for (float v = value.AxisMin; v <= value.AxisMax + (value.AxisStep / 2); v += value.AxisStep)
                AxisWidth = Math.Max(AxisWidth, TextRenderer.MeasureText(ChartData.Format(value.Channel, v), FluentStyle.UiFontSmall, Size.Empty, AxisLeft).Width + Px(8));
        }
    }

    /// <summary>Room taken by the labels of the vertical axis.</summary>
    public int AxisWidth { get; private set; }

    /// <summary>Area where the values are drawn, inside the labels of both axes.</summary>
    public Rectangle Plot { get; private set; }

    private int Px(int logical) => _owner.LogicalToDeviceUnits(logical);

    public void ApplyTheme(Theme theme)
    {
        DisposeTools();
        Color accent = theme.AccentColor;
        _linePen = new Pen(accent, Px(2)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
        _gridPen = new Pen(theme.IsDark ? theme.PlotGridMinorColor : theme.PlotGridMajorColor);
        _limitPen = new Pen(theme.StateHotColor) { DashPattern = new[] { 4f, 4f } };
        _whiskerPen = new Pen(FluentStyle.Blend(theme.SurfaceColor, accent, 0.45), Px(2)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        _averagePen = new Pen(theme.SurfaceColor, Px(2));
        _hoverPen = new Pen(FluentStyle.Blend(theme.SurfaceColor, theme.ForegroundColor, 0.4));
        _barBrush = new SolidBrush(accent);
        _bandBrush = new SolidBrush(Color.FromArgb(theme.IsDark ? 50 : 40, accent));
        _emptyBrush = new SolidBrush(FluentStyle.Blend(theme.SurfaceColor, theme.ForegroundColor, 0.18));
        _hoverBrush = new SolidBrush(FluentStyle.Blend(theme.SurfaceColor, theme.ForegroundColor, 0.06));
        _pointBrush = new SolidBrush(accent);
    }

    /// <summary>Index of the day or slice under a horizontal position; -1 outside the plot.</summary>
    public int IndexAt(int x)
    {
        if (_data == null || !_data.HasData || Plot.Width <= 0 || x < Plot.Left || x >= Plot.Right)
            return -1;

        return Math.Clamp((int)((x - Plot.Left) * (long)_data.Count / Plot.Width), 0, _data.Count - 1);
    }

    /// <summary>Horizontal centre of a day or slice.</summary>
    public float CenterOf(int index) => Plot.Left + ((index + 0.5f) * Plot.Width / _data.Count);

    public void Paint(Graphics g, Rectangle bounds, int hover)
    {
        Theme theme = Theme.Current;
        if (_data == null || !_data.HasData)
        {
            TextRenderer.DrawText(g, L("Sem leituras neste período"), FluentStyle.UiFontSmall, bounds, theme.MutedForegroundColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }

        int labelHeight = FluentStyle.UiFontSmall.Height;
        Plot = new Rectangle(bounds.X + AxisWidth, bounds.Y + (labelHeight / 2), Math.Max(1, bounds.Width - AxisWidth - Px(4)), Math.Max(1, bounds.Height - (labelHeight / 2) - labelHeight - Px(6)));

        if (hover >= 0 && _data.Days != null)
            g.FillRectangle(_hoverBrush, Plot.Left + ((float)hover * Plot.Width / _data.Count), Plot.Top, (float)Plot.Width / _data.Count, Plot.Height);

        DrawGrid(g, theme, bounds, labelHeight);
        if (_data.Days != null)
            DrawDays(g);
        else
            DrawTimeline(g, hover);
    }

    private float Y(float value) => Plot.Bottom - ((Math.Clamp(value, _data.AxisMin, _data.AxisMax) - _data.AxisMin) / (_data.AxisMax - _data.AxisMin) * Plot.Height);

    private void DrawGrid(Graphics g, Theme theme, Rectangle bounds, int labelHeight)
    {
        // A card only has room for the ends and the middle of the scale.
        int steps = Math.Max(1, (int)Math.Round((_data.AxisMax - _data.AxisMin) / _data.AxisStep));
        int every = _compact && steps > 2 ? (steps % 2 == 0 ? steps / 2 : steps) : 1;
        for (int i = 0; i <= steps; i += every)
        {
            float value = _data.AxisMin + (i * _data.AxisStep);
            float y = Y(value);
            g.DrawLine(_gridPen, Plot.Left, y, Plot.Right, y);
            TextRenderer.DrawText(g, ChartData.Format(_data.Channel, value), FluentStyle.UiFontSmall,
                new Rectangle(bounds.X, (int)y - (labelHeight / 2), Plot.Left - bounds.X - Px(6), labelHeight), theme.MutedForegroundColor, AxisLeft);
        }

        if (_data.Limit > _data.AxisMin && _data.Limit < _data.AxisMax)
            g.DrawLine(_limitPen, Plot.Left, Y(_data.Limit), Plot.Right, Y(_data.Limit));

        // Labels that would touch the previous one are skipped, evenly.
        int labelWidth = Px(42);
        int skip = 1;
        if (_data.TimeLabels.Count > 1)
        {
            double gap = (_data.TimeLabels[1].Position - _data.TimeLabels[0].Position) * Plot.Width;
            skip = Math.Max(1, (int)Math.Ceiling(labelWidth / Math.Max(1, gap)));
        }

        for (int i = (_data.TimeLabels.Count - 1) % skip; i < _data.TimeLabels.Count; i += skip)
        {
            int x = Plot.Left + (int)(_data.TimeLabels[i].Position * Plot.Width);
            int left = Math.Clamp(x - (labelWidth / 2), Plot.Left - (labelWidth / 2), bounds.Right - labelWidth + Px(4));
            TextRenderer.DrawText(g, _data.TimeLabels[i].Text, FluentStyle.UiFontSmall, new Rectangle(left, Plot.Bottom + Px(5), labelWidth, labelHeight), theme.MutedForegroundColor, AxisBottom);
        }
    }

    // Per day: the solid bar is where the value stayed 80 % of the time, the thin line reaches the maximum and the notch
    // is the average. A day without data is a dot on the baseline, so it reads as "off" and not as zero.
    private void DrawDays(Graphics g)
    {
        float slot = (float)Plot.Width / _data.Count;
        float width = Math.Clamp(slot * 0.5f, Px(4), Px(26));
        for (int i = 0; i < _data.Count; i++)
        {
            var day = _data.Days[i];
            float x = CenterOf(i);
            if (!day.HasData)
            {
                float dot = Px(3);
                g.FillEllipse(_emptyBrush, x - (dot / 2), Plot.Bottom - dot, dot, dot);
                continue;
            }

            float top = Y(day.High);
            float height = Math.Max(Px(4), Y(day.Low) - top);
            if (top + height > Plot.Bottom)
                top = Plot.Bottom - height;
            g.DrawLine(_whiskerPen, x, Y(day.Max), x, top);
            FluentStyle.FillRounded(g, _barBrush.Color, new RectangleF(x - (width / 2), top, width, height), Math.Min(Px(4), width / 2));
            if (height > Px(10))
            {
                float average = Math.Clamp(Y(day.Avg), top + Px(3), top + height - Px(3));
                g.DrawLine(_averagePen, x - (width / 2), average, x + (width / 2), average);
            }
        }
    }

    private void DrawTimeline(Graphics g, int hover)
    {
        if (_builtFor != Plot)
            BuildTimeline();

        g.FillPath(_bandBrush, _band);
        g.DrawPath(_linePen, _line);
        if (hover < 0)
            return;

        float x = CenterOf(hover);
        g.DrawLine(_hoverPen, x, Plot.Top, x, Plot.Bottom);
        if (_data.Slices[hover].HasData)
        {
            float size = Px(8);
            g.FillEllipse(_pointBrush, x - (size / 2), Y(_data.Slices[hover].Avg) - (size / 2), size, size);
        }
    }

    // Runs of consecutive slices with data; a stretch without data (application closed, computer asleep) stays blank.
    private void BuildTimeline()
    {
        _line?.Dispose();
        _band?.Dispose();
        _line = new GraphicsPath();
        _band = new GraphicsPath(FillMode.Winding);
        _builtFor = Plot;
        int start = -1;
        for (int i = 0; i <= _data.Count; i++)
        {
            bool has = i < _data.Count && _data.Slices[i].HasData;
            if (has && start < 0)
                start = i;
            if (has || start < 0)
                continue;

            int n = i - start;
            float half = (float)Plot.Width / _data.Count / 2;
            PointF[] line = new PointF[Math.Max(2, n)];
            PointF[] band = new PointF[Math.Max(2, n) * 2];
            for (int k = 0; k < line.Length; k++)
            {
                // A lone slice becomes a short dash as wide as its own time.
                var slice = _data.Slices[start + Math.Min(k, n - 1)];
                float x = n == 1 ? CenterOf(start) + (k == 0 ? -half : half) : CenterOf(start + k);
                line[k] = new PointF(x, Y(slice.Avg));
                band[k] = new PointF(x, Y(slice.Max));
                band[^(k + 1)] = new PointF(x, Y(slice.Min));
            }

            _line.StartFigure();
            _line.AddLines(line);
            _band.StartFigure();
            _band.AddPolygon(band);
            start = -1;
        }
    }

    private void DisposeTools()
    {
        foreach (IDisposable tool in new IDisposable[] { _linePen, _gridPen, _limitPen, _whiskerPen, _averagePen, _hoverPen, _barBrush, _bandBrush, _emptyBrush, _hoverBrush, _pointBrush })
            tool?.Dispose();
    }

    public void Dispose()
    {
        DisposeTools();
        _line?.Dispose();
        _band?.Dispose();
    }
}
