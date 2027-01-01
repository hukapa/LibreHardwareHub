// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Gpu;
using LibreHardwareMonitor.Windows.Forms.UI.Icons;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Graphics card: temperature, load, video memory, hot spot, consumption and fan.</summary>
public sealed class GpuBentoCard : BentoCardBase
{
    public GpuBentoCard() : base(L("Placa gráfica"), HardwareType.GpuNvidia)
    {
    }

    /// <summary>The link to warn about; null when there is nothing wrong with it.</summary>
    public PcieLink? NarrowLink { get; set; }

    public override void UpdateSensors(IHardware gpu, IList<IHardware> all)
    {
        BeginUpdate(gpu);

        Icon = FluentIcons.ForHardware(gpu.HardwareType);
        float? temperature = SensorLookup.GpuCoreTemperature(gpu)?.Value;
        SetFigures(Temperature(temperature, 70f, 83f), Percent(L("Utilização"), SensorLookup.GpuCoreLoad(gpu)?.Value));
        SetBadge(temperature, 70f, 83f);
        if (NarrowLink is { } link)
        {
            AddRow(L("Ligação PCIe"), L($"{link.Width} de {link.MaxWidth} vias"), Theme.Current.StateWarmColor);
            if (!(temperature >= 70f))
                SetBadge(L("Rever"), Theme.Current.StateWarmColor);
        }

        float? used = UnitManager.BytesToGigaBytes(SensorLookup.Find(gpu, SensorType.Data, "Memory Used")?.Value);
        float? total = UnitManager.BytesToGigaBytes(SensorLookup.Find(gpu, SensorType.Data, "Memory Total")?.Value)
                       ?? used + UnitManager.BytesToGigaBytes(SensorLookup.Find(gpu, SensorType.Data, "Memory Free")?.Value);
        AddRow(L("Memória de vídeo"), UsedOfTotal(used, total));
        AddRow(L("Ponto mais quente"), SensorLookup.GpuHotSpotTemperature(gpu)?.Value?.ToString("0 °C"));
        AddRow(L("Consumo"), SensorLookup.FindOrFirst(gpu, SensorType.Power, "Package", "GPU")?.Value?.ToString("0 W"));

        // A graphics card that stops its fan when it is cool is doing what it should.
        if (SensorLookup.FindOrFirst(gpu, SensorType.Fan)?.Value is float rpm)
            AddRow(L("Ventoinha"), rpm > 0 ? $"{rpm:N0} RPM" : L("parada"));
    }
}
