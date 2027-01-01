// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using System.Linq;
using DiskInfoToolkit.Core;
using DiskInfoToolkit.Monitoring;
using StorageDIT = DiskInfoToolkit.Storage;

namespace LibreHardwareMonitor.Hardware.Storage;

internal class StorageGroup : IGroup, IHardwareChanged
{
    // Replaced and never changed: the library reports disks that come and go from a thread of its own.
    private List<StorageDevice> _hardware = [];

    private readonly ISettings _settings;

    public event HardwareEventHandler HardwareAdded;
    public event HardwareEventHandler HardwareRemoved;

    public StorageGroup(ISettings settings)
    {
        _settings = settings;

        AddHardware(settings);
    }

    public IReadOnlyList<IHardware> Hardware => _hardware;

    private void AddHardware(ISettings settings)
    {
        StorageDIT.DevicesChanged -= OnStoragesChanged;

        // A drive that takes more than 3 seconds to answer, as a hard disk spinning up does, is left alone for a while. The
        // library waits 5 minutes and forgets the values after 3 failed readings, so one slow answer emptied the drive.
        WindowsStorageIoControl.OpenDeviceTimeoutCooldownMilliseconds = 60_000;
        StorageDIT.MaxConsecutiveRefreshFailureCount = 40;

        //Get all disks
        var disks = StorageDIT.GetDisks();

        //Transform storage device to hardware
        _hardware = disks.Select(s => new StorageDevice(s, settings)).ToList();

        StorageDIT.DevicesChanged += OnStoragesChanged;
    }

    private void OnStoragesChanged(object sender, StorageDevicesChangedEventArgs e)
    {
        foreach (var added in e.Added)
        {
            var storageDevice = new StorageDevice(added, _settings);

            _hardware = [.. _hardware, storageDevice];
            HardwareAdded?.Invoke(storageDevice);
        }

        foreach (var removed in e.Removed)
        {
            var storageDevice = _hardware.Find(sd => sd.Storage == removed);
            if (storageDevice != null)
            {
                _hardware = _hardware.Where(sd => sd != storageDevice).ToList();
                HardwareRemoved?.Invoke(storageDevice);
            }
        }
    }

    public void Close()
    {
        StorageDIT.DevicesChanged -= OnStoragesChanged;

        foreach (var hardware in _hardware)
        {
            hardware.Close();
        }
    }

    public string GetReport() => null;
}
