// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using LibreHardwareMonitor.Hardware;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Motherboard card: its temperature and the fans plugged into it.</summary>
public sealed class SystemBentoCard : BentoCardBase
{
    private readonly List<ISensor> _fans = new();

    public SystemBentoCard() : base(L("Placa-mãe e ventoinhas"), HardwareType.Motherboard)
    {
    }

    public override void UpdateSensors(IHardware board, IList<IHardware> all)
    {
        _fans.Clear();
        BeginUpdate(board);

        float? temperature = SensorLookup.FindOrFirst(board, SensorType.Temperature, "System", "Motherboard", "Mainboard")?.Value;
        SensorLookup.Collect(board, _fans, SensorType.Fan);
        _fans.RemoveAll(static f => !(f.Value > 0));

        SetFigures(Temperature(temperature, 50f, 70f), new Figure(L("Ventoinhas"), _fans.Count.ToString(), L("a rodar")));
        SetBadge(temperature, 50f, 70f);

        // The last line stands for the fans that do not fit.
        int shown = _fans.Count > MaxRows ? MaxRows - 1 : _fans.Count;
        for (int i = 0; i < shown; i++)
            AddRow(_fans[i].Name, $"{_fans[i].Value:N0} RPM");
        if (shown < _fans.Count)
            AddRow(L("Outras"), L($"mais {_fans.Count - shown} a rodar"));
    }
}
