// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>
/// Table with every sensor of one kind of a device: current value (coloured by severity), minimum and maximum. A long list
/// takes a full row of the grid and spreads over several columns.
/// </summary>
public sealed class SensorGroupCard : Control, IThemedControl, IWrapGridItem
{
    private const int PadLogical = 16;
    private const int TitleLogical = 44;
    private const int CaptionLogical = 20;
    private const int RowLogical = 24;
    private const int ValueLogical = 78;
    private const int MinColumnLogical = 380;
    private const int SingleColumnRows = 10;

    private const TextFormatFlags NameFlags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
    private const TextFormatFlags ValueFlags = TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

    private readonly List<ISensor> _sensors;
    private readonly string _device;

    /// <param name="title">What the table lists.</param>
    /// <param name="device">Whose sensors they are; empty when the page has a single device.</param>
    /// <param name="sensors">The rows.</param>
    public SensorGroupCard(string title, string device, List<ISensor> sensors)
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Text = title;
        _device = device;
        _sensors = sensors;
    }

    public bool FullRow => _sensors.Count > SingleColumnRows;

    public int HeightForWidth(int width) =>
        LogicalToDeviceUnits(TitleLogical + CaptionLogical + PadLogical) + (Rows(Columns(width)) * LogicalToDeviceUnits(RowLogical));

    private int Columns(int width) => FullRow ? Math.Max(1, (width - LogicalToDeviceUnits(PadLogical)) / LogicalToDeviceUnits(MinColumnLogical + PadLogical)) : 1;

    private int Rows(int columns) => (_sensors.Count + columns - 1) / columns;

    public void ApplyTheme(Theme theme) => Invalidate();

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width <= 2 || Height <= 2)
            return;

        Theme theme = Theme.Current;
        Graphics g = e.Graphics;
        g.Clear(Parent?.BackColor ?? theme.BackgroundColor);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        RectangleF bounds = FluentStyle.Outline(Size);
        float radius = LogicalToDeviceUnits(theme.CornerRadius + 2);
        FluentStyle.FillRounded(g, theme.SurfaceColor, bounds, radius);
        FluentStyle.DrawRounded(g, theme.SurfaceStrokeColor, bounds, radius);

        int pad = LogicalToDeviceUnits(PadLogical);
        int title = LogicalToDeviceUnits(TitleLogical);
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSemibold, new Rectangle(pad, 0, Width - (pad * 2), title), theme.ForegroundColor, NameFlags);
        int titleWidth = TextRenderer.MeasureText(Text, FluentStyle.UiFontSemibold).Width + pad;
        TextRenderer.DrawText(g, _device, FluentStyle.UiFontSmall, new Rectangle(pad + titleWidth, 0, Math.Max(0, Width - (pad * 2) - titleWidth), title), theme.MutedForegroundColor, NameFlags);

        int columns = Columns(Width);
        int rows = Rows(columns);
        int columnWidth = (Width - (pad * (columns + 1))) / columns;
        int caption = LogicalToDeviceUnits(CaptionLogical);
        int rowHeight = LogicalToDeviceUnits(RowLogical);
        using SolidBrush brush = new(theme.LineColor);

        for (int c = 0; c < columns; c++)
        {
            int x = pad + (c * (columnWidth + pad));
            DrawValues(g, L("Atual"), L("Mínimo"), L("Máximo"), FluentStyle.UiFontSmall, new Rectangle(x, title, columnWidth, caption), theme.MutedForegroundColor, theme.MutedForegroundColor);

            // Column by column: reading down keeps related sensors (Core #1, #2, ...) together.
            for (int i = c * rows; i < Math.Min(_sensors.Count, (c + 1) * rows); i++)
            {
                Rectangle row = new(x, title + caption + ((i - (c * rows)) * rowHeight), columnWidth, rowHeight);
                DrawSensor(g, theme, brush, _sensors[i], row);
            }
        }
    }

    private void DrawSensor(Graphics g, Theme theme, SolidBrush brush, ISensor sensor, Rectangle row)
    {
        // Percentages carry their own bar: a quiet fill behind the row.
        if (sensor.SensorType is SensorType.Load or SensorType.Control or SensorType.Level && sensor.Value is float percent)
        {
            brush.Color = Color.FromArgb(theme.IsDark ? 34 : 26, theme.AccentColor);
            g.FillRectangle(brush, row.X, row.Y + 1, row.Width * Math.Clamp(percent / 100f, 0f, 1f), row.Height - 1);
        }

        brush.Color = theme.LineColor;
        g.FillRectangle(brush, row.X, row.Y, row.Width, 1);

        int values = LogicalToDeviceUnits(ValueLogical) * 3;
        TextRenderer.DrawText(g, sensor.Name, FluentStyle.UiFontSmall, new Rectangle(row.X, row.Y, Math.Max(0, row.Width - values), row.Height), theme.ForegroundColor, NameFlags);
        DrawValues(g, SensorLookup.Format(sensor.SensorType, sensor.Value), SensorLookup.Format(sensor.SensorType, sensor.Min), SensorLookup.Format(sensor.SensorType, sensor.Max),
            FluentStyle.MonoFontSmall, row, SensorSeverity.ColorFor(SensorSeverity.Classify(sensor), theme, theme.ForegroundColor), theme.MutedForegroundColor);
    }

    private void DrawValues(Graphics g, string current, string min, string max, Font font, Rectangle row, Color currentColor, Color color)
    {
        int width = LogicalToDeviceUnits(ValueLogical);
        TextRenderer.DrawText(g, current, font, new Rectangle(row.Right - (width * 3), row.Y, width, row.Height), currentColor, ValueFlags);
        TextRenderer.DrawText(g, min, font, new Rectangle(row.Right - (width * 2), row.Y, width, row.Height), color, ValueFlags);
        TextRenderer.DrawText(g, max, font, new Rectangle(row.Right - width, row.Y, width, row.Height), color, ValueFlags);
    }
}
