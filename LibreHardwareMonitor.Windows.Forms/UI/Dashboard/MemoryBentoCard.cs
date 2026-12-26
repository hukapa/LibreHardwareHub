// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using LibreHardwareMonitor.Hardware;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Memory card: how full it is, what is left, what the programs reserved and the module temperature.</summary>
public sealed class MemoryBentoCard : BentoCardBase
{
    // Past these limits Windows is about to refuse memory to the programs (the same 90 % as the "memory_pressure" rule).
    private const float WarnPercent = 80f;
    private const float CriticalPercent = 90f;

    public MemoryBentoCard() : base(L("Memória RAM"), HardwareType.Memory)
    {
    }

    public void UpdateSensors(IList<IHardware> hardware)
    {
        IHardware physical = SensorLookup.PhysicalMemory(hardware);
        if (!BeginUpdate(physical))
            return;

        float? reservedGb = null, reservedTotalGb = null, moduleTemp = null;
        foreach (IHardware hw in hardware)
        {
            if (hw.HardwareType != HardwareType.Memory)
                continue;

            // Windows calls it virtual memory: what the programs asked for, RAM and page file together.
            if (hw != physical && SensorLookup.IsVirtualMemory(hw))
                (reservedGb, reservedTotalGb) = Usage(hw);

            // Hottest module.
            if (SensorLookup.FindOrFirst(hw, SensorType.Temperature)?.Value is float temp && !(temp <= moduleTemp))
                moduleTemp = temp;
        }

        (float? usedGb, float? totalGb) = Usage(physical);
        float? percent = SensorLookup.Find(physical, SensorType.Load, "Memory")?.Value;
        float? reservedPercent = reservedGb / reservedTotalGb * 100f;

        Model = totalGb is float total ? L($"{total:F0} GB instalados") : string.Empty;
        SetFigures(Percent(L("Em uso"), percent, WarnPercent, CriticalPercent), new Figure(L("Livre"), (totalGb - usedGb)?.ToString("F1"), "GB"));
        SetBadge(reservedPercent > percent ? reservedPercent : percent, WarnPercent, CriticalPercent, L("Quase cheia"), L("Cheia"));
        AddRow(L("Ocupada"), UsedOfTotal(usedGb, totalGb));
        AddRow(L("Reservada pelos programas"), UsedOfTotal(reservedGb, reservedTotalGb), StateColor(reservedPercent, WarnPercent, CriticalPercent));
        AddRow(L("Módulo mais quente"), moduleTemp?.ToString("0 °C"));
    }

    private static (float? Used, float? Total) Usage(IHardware memory)
    {
        float? used = UnitManager.BytesToGigaBytes(SensorLookup.Find(memory, SensorType.Data, "Memory Used")?.Value);
        return (used, used + UnitManager.BytesToGigaBytes(SensorLookup.Find(memory, SensorType.Data, "Memory Available")?.Value));
    }
}
