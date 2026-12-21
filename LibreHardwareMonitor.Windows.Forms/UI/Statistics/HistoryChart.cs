// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Large chart of the detail page: hovering a day or a moment shows its values, and clicking a day opens it minute by
/// minute (<see cref="DayClicked" />).
/// </summary>
public sealed class HistoryChart : Control, IThemedControl
{
    private const int ChartLogicalHeight = 280;
    private const int LegendLogicalHeight = 26;
    private const TextFormatFlags TipFlags = TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding;

    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    private readonly ChartPainter _painter;
    private int _hover = -1;
    private string _tipTitle = string.Empty;
    private string _tipText = string.Empty;

    public HistoryChart()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        _painter = new ChartPainter(this, false);
        Height = LogicalToDeviceUnits(ChartLogicalHeight + LegendLogicalHeight);
    }

    /// <summary>Raised with the local day when a column with data is clicked.</summary>
    public event Action<DateTime> DayClicked;

    public void SetData(ChartData data)
    {
        _painter.Data = data;
        SetHover(-1);
        Invalidate();
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.SurfaceColor;
        _painter.ApplyTheme(theme);
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        SetHover(_painter.IndexAt(e.X));
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        SetHover(-1);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int index = _painter.IndexAt(e.X);
        if (e.Button == MouseButtons.Left && index >= 0 && _painter.Data.Days is { } days && days[index].HasData)
            DayClicked?.Invoke(days[index].Day);
    }

    // The texts of the tooltip are formatted when the hovered item changes, not on every paint.
    internal void SetHover(int index)
    {
        if (index == _hover)
            return;

        _hover = index;
        Cursor = Cursors.Default;
        if (index >= 0)
        {
            ChartData data = _painter.Data;
            HistoryChannel ch = data.Channel;
            if (data.Days != null)
            {
                DayRange d = data.Days[index];
                _tipTitle = d.Day.ToString("dddd, d 'de' MMMM", Pt);
                _tipText = d.HasData
                    ? $"Máximo: {ChartData.Format(ch, d.Max)}\nMédia: {ChartData.Format(ch, d.Avg)}\nHabitual: {ChartData.FormatRange(ch, d.Low, d.High)}\nRegistado: {ChartData.FormatMinutes(d.Minutes)}\nClique para ver este dia"
                    : "Sem registo: a aplicação esteve fechada";
                if (d.HasData)
                    Cursor = Cursors.Hand;
            }
            else
            {
                TimeSlice s = data.Slices[index];
                _tipTitle = s.Utc.ToLocalTime().ToString("dd/MM 'às' HH:mm", Pt);
                _tipText = s.HasData
                    ? $"Média: {ChartData.Format(ch, s.Avg)}\nMínimo: {ChartData.Format(ch, s.Min)}\nMáximo: {ChartData.Format(ch, s.Max)}"
                    : "Sem registo neste momento";
            }
        }

        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(theme.SurfaceColor);
        if (_painter.Data == null || Width < 40)
            return;

        g.SmoothingMode = SmoothingMode.AntiAlias;
        int legend = LogicalToDeviceUnits(LegendLogicalHeight);
        DrawLegend(g, theme, legend);
        _painter.Paint(g, new Rectangle(0, legend, Width, Height - legend), _hover);
        if (_hover >= 0)
            DrawTip(g, theme);
    }

    private void DrawLegend(Graphics g, Theme theme, int height)
    {
        if (!_painter.Data.HasData)
            return;

        bool days = _painter.Data.Days != null;
        int x = _painter.AxisWidth;
        x = LegendItem(g, theme, x, height, theme.AccentColor, days ? 10 : 3, days ? "Habitual (80 % do tempo)" : "Média");
        x = LegendItem(g, theme, x, height, FluentStyle.Blend(theme.SurfaceColor, theme.AccentColor, days ? 0.45 : 0.3), days ? 3 : 10, days ? "Até ao máximo do dia" : "Entre o mínimo e o máximo");
        float limit = _painter.Data.Limit;
        if (limit > _painter.Data.AxisMin && limit < _painter.Data.AxisMax)
            LegendItem(g, theme, x, height, theme.StateHotColor, 2, "Zona de atenção: " + ChartData.Format(_painter.Data.Channel, limit));
    }

    private int LegendItem(Graphics g, Theme theme, int x, int height, Color color, int markLogical, string text)
    {
        int mark = LogicalToDeviceUnits(markLogical);
        int width = LogicalToDeviceUnits(12);
        int textHeight = FluentStyle.UiFontSmall.Height;
        FluentStyle.FillRounded(g, color, new RectangleF(x, (textHeight - mark) / 2f, width, mark), mark / 4f);
        int textWidth = TextRenderer.MeasureText(g, text, FluentStyle.UiFontSmall, Size.Empty, TipFlags).Width;
        TextRenderer.DrawText(g, text, FluentStyle.UiFontSmall, new Point(x + width + LogicalToDeviceUnits(6), 0), theme.MutedForegroundColor, TipFlags);
        return x + width + LogicalToDeviceUnits(6 + 18) + textWidth;
    }

    private void DrawTip(Graphics g, Theme theme)
    {
        int pad = LogicalToDeviceUnits(10);
        Size title = TextRenderer.MeasureText(g, _tipTitle, FluentStyle.UiFontSemibold, Size.Empty, TipFlags);
        Size text = TextRenderer.MeasureText(g, _tipText, FluentStyle.UiFontSmall, Size.Empty, TipFlags);
        int width = Math.Max(title.Width, text.Width) + (pad * 2);
        int height = title.Height + LogicalToDeviceUnits(4) + text.Height + (pad * 2);
        int center = (int)_painter.CenterOf(_hover);
        int offset = LogicalToDeviceUnits(16);
        int x = center + offset + width <= Width ? center + offset : Math.Max(0, center - offset - width);
        Rectangle box = new(x, _painter.Plot.Top + LogicalToDeviceUnits(6), width, height);
        Color fill = FluentStyle.Blend(theme.SurfaceColor, theme.ForegroundColor, theme.IsDark ? 0.1 : 0.02);
        FluentStyle.FillRounded(g, fill, box, LogicalToDeviceUnits(6));
        FluentStyle.DrawRounded(g, FluentStyle.Blend(theme.SurfaceColor, theme.ForegroundColor, 0.25), box, LogicalToDeviceUnits(6));
        TextRenderer.DrawText(g, _tipTitle, FluentStyle.UiFontSemibold, new Point(box.X + pad, box.Y + pad), theme.ForegroundColor, TipFlags);
        TextRenderer.DrawText(g, _tipText, FluentStyle.UiFontSmall, new Rectangle(box.X + pad, box.Y + pad + title.Height + LogicalToDeviceUnits(4), text.Width + 2, text.Height + 2), theme.ForegroundColor, TipFlags);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _painter.Dispose();

        base.Dispose(disposing);
    }
}
