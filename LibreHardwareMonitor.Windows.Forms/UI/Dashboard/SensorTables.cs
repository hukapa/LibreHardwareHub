// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>
/// Last part of a component page, for whoever wants everything: one table per kind of sensor that has a reading, under a
/// header that folds them away. Folded, the tables do not exist.
/// </summary>
public sealed class SensorTables : StackPanel
{
    private const int ColumnLogical = 440;

    // A device with few sensors gets a single table instead of one per kind of sensor.
    private const int SingleTableSensors = 10;

    // With several devices (drives, memory modules) that limit is higher, or the page would be a pile of tiny tables.
    private const int SingleTableSensorsOfMany = 20;

    // Order of the tables of a device; anything else goes last.
    private static readonly SensorType[] GroupOrder =
    {
        SensorType.Temperature, SensorType.Load, SensorType.Clock, SensorType.Frequency, SensorType.Power, SensorType.Energy, SensorType.Fan, SensorType.Flow,
        SensorType.Control, SensorType.Voltage, SensorType.Current, SensorType.Throughput, SensorType.Data, SensorType.Level
    };

    private readonly GroupHeader _header;
    private readonly WrapGrid _grid;
    private readonly List<SensorGroupCard> _groups = new();
    private readonly List<ISensor> _sensors = new();
    private int _readable;

    public SensorTables()
    {
        _header = new GroupHeader { Text = L("Todas as leituras"), Detail = L("mínimos e máximos desde que a aplicação abriu"), Collapsible = true };
        _header.CollapsedChanged += (_, _) => CollapsedChanged?.Invoke(this, EventArgs.Empty);
        _grid = new WrapGrid { MinColumnWidth = ColumnLogical, BalanceRows = true, Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(8)) };
        Controls.AddRange(new Control[] { _header, _grid });
    }

    /// <summary>Raised when the user folds or unfolds the tables.</summary>
    public event EventHandler CollapsedChanged;

    public bool Collapsed
    {
        get => _header.Collapsed;
        set => _header.Collapsed = value;
    }

    /// <summary>Builds the tables of the devices; <paramref name="alone" /> when the page has nothing else, so they cannot be folded.</summary>
    public void SetDevices(List<IHardware> devices, bool alone)
    {
        SuspendLayout();
        _grid.SuspendLayout();
        foreach (SensorGroupCard group in _groups)
            group.Dispose();

        _groups.Clear();
        _readable = CountReadable(devices);
        Visible = _readable > 0;
        _header.Visible = !alone;
        _grid.Visible = alone || !Collapsed;
        if (_grid.Visible)
        {
            foreach (IHardware device in devices)
                AddTables(device, devices.Count > 1);
        }

        _grid.ResumeLayout(true);
        ResumeLayout(true);
    }

    /// <summary>Draws the new values; false when sensors came or went and the tables have to be built again (some show up a few cycles after the device).</summary>
    public bool RefreshValues(List<IHardware> devices)
    {
        if (CountReadable(devices) != _readable)
            return false;

        foreach (SensorGroupCard group in _groups)
            group.Invalidate();

        return true;
    }

    private int CountReadable(List<IHardware> devices)
    {
        int count = 0;
        foreach (IHardware device in devices)
            count += ReadableSensors(device).Count;

        // Only a scratch list: left filled, it would keep the last device alive after it is removed.
        _sensors.Clear();
        return count;
    }

    private List<ISensor> ReadableSensors(IHardware device)
    {
        _sensors.Clear();
        SensorLookup.Collect(device, _sensors);
        _sensors.RemoveAll(static s => !s.Value.HasValue);
        return _sensors;
    }

    private void AddTables(IHardware device, bool several)
    {
        List<ISensor> sensors = ReadableSensors(device);
        if (sensors.Count > 0 && sensors.Count <= (several ? SingleTableSensorsOfMany : SingleTableSensors))
        {
            Add(NameOf(device), string.Empty, sensors.ToList());
            _sensors.Clear();
            return;
        }

        foreach (IGrouping<string, ISensor> kind in sensors.OrderBy(s => (uint)Array.IndexOf(GroupOrder, s.SensorType)).GroupBy(s => SensorLookup.GroupName(s.SensorType)))
            Add(kind.Key, several ? device.Name : string.Empty, kind.ToList());

        _sensors.Clear();

        void Add(string title, string owner, List<ISensor> rows)
        {
            SensorGroupCard group = new(title, owner, rows);
            _groups.Add(group);
            _grid.Controls.Add(group);
        }
    }

    // The two devices Windows keeps for the memory come with English names.
    private static string NameOf(IHardware device) => device.HardwareType != HardwareType.Memory ? device.Name
        : SensorLookup.IsVirtualMemory(device) ? L("Memória virtual") : device.Name.StartsWith("Total", StringComparison.Ordinal) ? L("Memória RAM") : device.Name;
}
