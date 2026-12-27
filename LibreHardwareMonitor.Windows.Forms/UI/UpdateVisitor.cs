// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using LibreHardwareMonitor.Hardware;

namespace LibreHardwareMonitor.Windows.Forms.UI;

public class UpdateVisitor : IVisitor
{
    /// <summary>How often the drives are read in the low power mode.</summary>
    public const int LowPowerDriveMilliseconds = 60000;

    private readonly Dictionary<IHardware, long> _lastUpdateTicks = new();
    private long _currentTickMs;
    private volatile bool _reset;

    public bool LowPowerMode { get; set; }

    public bool ActiveFanControl { get; set; }

    public void VisitComputer(IComputer computer)
    {
        if (_reset)
        {
            _reset = false;
            _lastUpdateTicks.Clear();
        }

        _currentTickMs = Environment.TickCount64;
        computer.Traverse(this);
    }

    public void VisitHardware(IHardware hardware)
    {
        if (hardware == null)
            return;

        if (ShouldUpdate(hardware, _currentTickMs))
        {
            hardware.Update();
            _lastUpdateTicks[hardware] = _currentTickMs;
        }

        if (hardware.SubHardware != null)
        {
            foreach (IHardware subHardware in hardware.SubHardware)
                subHardware.Accept(this);
        }
    }

    private bool ShouldUpdate(IHardware hardware, long now)
    {
        if (!LowPowerMode)
            return true;

        if (!_lastUpdateTicks.TryGetValue(hardware, out long lastUpdate))
            return true;

        long elapsedMs = now - lastUpdate;
        return hardware.HardwareType switch
        {
            HardwareType.Storage or HardwareType.Battery => elapsedMs >= LowPowerDriveMilliseconds,
            HardwareType.Memory or HardwareType.Network or HardwareType.Psu => elapsedMs >= 5000,
            _ => elapsedMs >= 2500
        };
    }

    /// <summary>
    /// Forgets when each device was read, or the ones that were removed (a USB drive, a VPN adapter) would never leave the
    /// memory. Done at the start of the next update, which runs on another thread.
    /// </summary>
    public void Reset() => _reset = true;

    public void VisitSensor(ISensor sensor) { }

    public void VisitParameter(IParameter parameter) { }
}
