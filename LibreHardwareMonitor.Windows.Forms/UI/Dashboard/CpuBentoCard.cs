// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Processor card: temperature, load, consumption, clock and one small bar per logical core.</summary>
public sealed class CpuBentoCard : BentoCardBase
{
    private const string CorePrefix = "CPU Core #";
    private readonly List<float> _coreLoads = new();

    public CpuBentoCard() : base(L("Processador"), HardwareType.Cpu)
    {
    }

    public override void UpdateSensors(IHardware cpu, IList<IHardware> all)
    {
        _coreLoads.Clear();
        BeginUpdate(cpu);

        foreach (ISensor s in cpu.Sensors)
        {
            if (s.SensorType == SensorType.Load && s.Name.StartsWith(CorePrefix, StringComparison.Ordinal))
                _coreLoads.Add(s.Value.GetValueOrDefault());
        }

        float? temperature = SensorLookup.CpuTemperature(cpu)?.Value;
        SetFigures(Temperature(temperature, 70f, 85f), Percent(L("Utilização"), SensorLookup.Find(cpu, SensorType.Load, "Total")?.Value));
        SetBadge(temperature, 70f, 85f);
        AddRow(L("Consumo"), SensorLookup.FindOrFirst(cpu, SensorType.Power, "Package")?.Value?.ToString("0 W"));
        AddRow(L("Frequência mais alta"), SensorLookup.CpuPeakClock(cpu)?.ToString("#,0 MHz"));
    }

    protected override int RowsUsed => _coreLoads.Count > 0 ? MaxRows : base.RowsUsed;

    protected override void DrawExtra(Graphics g, Theme theme, Rectangle area)
    {
        int count = _coreLoads.Count;
        if (count == 0)
            return;

        using SolidBrush brush = new(theme.LineColor);
        g.FillRectangle(brush, area.X, area.Y, area.Width, 1);
        int caption = LogicalToDeviceUnits(22);
        TextRenderer.DrawText(g, L($"Utilização de cada núcleo ({count})"), FluentStyle.UiFontSmall, new Rectangle(area.X, area.Y, area.Width, caption), theme.MutedForegroundColor, TextLeft);

        // The bars share the whole width, whatever the number of cores.
        Rectangle bars = new(area.X, area.Y + caption, area.Width, area.Height - caption);
        int gap = count > 32 ? 1 : LogicalToDeviceUnits(3);
        for (int i = 0; i < count; i++)
        {
            int left = bars.X + (i * (bars.Width + gap) / count);
            int width = Math.Max(1, bars.X + ((i + 1) * (bars.Width + gap) / count) - gap - left);
            brush.Color = TrackColor(theme);
            g.FillRectangle(brush, left, bars.Y, width, bars.Height);
            int height = (int)Math.Round(bars.Height * Math.Clamp(_coreLoads[i] / 100f, 0f, 1f));
            brush.Color = theme.AccentColor;
            g.FillRectangle(brush, left, bars.Bottom - height, width, height);
        }
    }
}
