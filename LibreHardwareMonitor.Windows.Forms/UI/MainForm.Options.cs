// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using LibreHardwareMonitor.Hardware.Storage;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

/// <summary>What is read, how often, and the CSV log. The user changes it on the settings page.</summary>
public sealed partial class MainForm
{
    private static readonly int[] UpdateMilliseconds = { 250, 500, 1000, 2000, 5000, 10000 };
    private static readonly uint[] SmartCycles = { 1, 10, 25, 50, 100 };
    private static readonly int[] LogSeconds = { 1, 2, 5, 10, 30, 60, 120, 300, 600, 1800, 3600, 7200, 21600 };

    // Every kind of component with a switch of its own, in the order they are detected.
    private readonly List<(string Text, UserOption Option)> _components = new();
    private UserRadioGroup _updateInterval;
    private UserRadioGroup _smartUpdateCycle;
    private UserOption _wakeDrives;
    private UserOption _ignoreUsbDrives;
    private UserOption _logSensors;
    private UserRadioGroup _logInterval;
    private UserRadioGroup _logRotation;

    private void InitializeReadingOptions()
    {
        // Before the drives are detected, which is when it counts.
        _ignoreUsbDrives = new UserOption("excludeUsbDevicesItem", false, null, _settings);
        _ignoreUsbDrives.Changed += delegate { StorageDevice.ExcludeUsbDevices = _ignoreUsbDrives.Value; };

        AddComponent("Motherboard", "mainboardMenuItem", on => _computer.IsMotherboardEnabled = on);
        AddComponent("CPU", "cpuMenuItem", on => _computer.IsCpuEnabled = on);
        AddComponent("RAM", "ramMenuItem", on => _computer.IsMemoryEnabled = on);
        AddComponent("GPU", "gpuMenuItem", on => _computer.IsGpuEnabled = on);
        AddComponent(L("Medidores de energia"), "powerMonitorMenuItem", on => _computer.IsPowerMonitorEnabled = on);
        AddComponent(L("Controladores de ventoinhas"), "fanControllerMenuItem", on => _computer.IsControllerEnabled = on);
        AddComponent(L("Armazenamento"), "hddMenuItem", on => _computer.IsStorageEnabled = on);
        AddComponent(L("Rede"), "nicMenuItem", on => _computer.IsNetworkEnabled = on);
        AddComponent(L("Fontes de alimentação"), "psuMenuItem", on => _computer.IsPsuEnabled = on);
        AddComponent(L("Baterias"), "batteryMenuItem", on => _computer.IsBatteryEnabled = on);

        _wakeDrives = new UserOption("forceDriveWakeupItem", false, null, _settings);
        _wakeDrives.Changed += delegate
        {
            foreach (StorageDevice drive in _computer.Hardware.OfType<StorageDevice>())
                drive.ForceWakeup = _wakeDrives.Value;
        };

        _updateInterval = new UserRadioGroup("updateIntervalMenuItem", 2, Array.ConvertAll(UpdateMilliseconds, ms => ms < 1000 ? $"{ms} ms" : Duration(ms / 1000)), _settings);
        _updateInterval.Changed += delegate { ApplyAdaptivePolling(); };

        _smartUpdateCycle = new UserRadioGroup("smartUpdateCycle", 0, Array.ConvertAll(SmartCycles, n => n == 1 ? L("A cada leitura") : L($"A cada {n} leituras")), _settings);
        _smartUpdateCycle.Changed += delegate { StorageDevice.SmartUpdateCycleCount = SmartCycles[_smartUpdateCycle.Value]; };

        _logSensors = new UserOption("logSensorsMenuItem", false, null, _settings);
        _logInterval = new UserRadioGroup("loggingInterval", 0, Array.ConvertAll(LogSeconds, Duration), _settings);
        _logInterval.Changed += delegate { _logger.LoggingInterval = TimeSpan.FromSeconds(LogSeconds[_logInterval.Value]); };

        // In the order of LoggerFileRotation.
        _logRotation = new UserRadioGroup("logger.fileRotation", 0, new[] { L("Um por sessão"), L("Um por dia") }, _settings);
        _logRotation.Changed += delegate { _logger.FileRotationMethod = (LoggerFileRotation)_logRotation.Value; };
    }

    private void AddComponent(string text, string setting, Action<bool> read)
    {
        UserOption option = new(setting, true, null, _settings);
        option.Changed += delegate { read(option.Value); };
        _components.Add((text, option));
    }

    private static string Duration(int seconds) => seconds < 60 ? $"{seconds} s" : seconds < 3600 ? $"{seconds / 60} min" : $"{seconds / 3600} h";
}
