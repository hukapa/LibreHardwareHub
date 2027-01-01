// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.FanControl;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

public class SystemTray : IDisposable
{
    private readonly PersistentSettings _settings;
    private readonly UnitManager _unitManager;
    private readonly List<SensorNotifyIcon> _sensorList = new();
    private bool _mainIconEnabled;
    private readonly NotifyIconAdv _mainIcon;
    private readonly ContextMenuStrip _contextMenuStrip;

    public bool HasSensors => _sensorList.Count > 0;

    /// <summary>Shows a warning balloon (used for fan alerts, so they are seen even when the window is hidden).</summary>
    public void ShowWarning(string title, string text)
    {
        try
        {
            // Respect the user's choice: no balloon when the tray icon is hidden (the page still shows the alert).
            if (_mainIcon.Visible)
                _mainIcon.ShowBalloonTip(10000, title, text, ToolTipIcon.Warning);
        }
        catch
        {
            // A missing tray area must never affect fan safety.
        }
    }

    public SystemTray(PersistentSettings settings, UnitManager unitManager)
    {
        _settings = settings;
        _unitManager = unitManager;

        _mainIcon = new NotifyIconAdv();

        _contextMenuStrip = new ContextMenuStrip();
        ToolStripItem hideShowItem = new ToolStripMenuItem(L("Mostrar/ocultar"));
        hideShowItem.Click += delegate
        {
            SendHideShowCommand();
        };
        _contextMenuStrip.Items.Add(hideShowItem);
        _contextMenuStrip.Items.Add(new ToolStripSeparator());
        ToolStripItem exitItem = new ToolStripMenuItem(L("Sair"));
        exitItem.Click += delegate
        {
            SendExitCommand();
        };
        _contextMenuStrip.Items.Add(exitItem);
        _mainIcon.ContextMenuStrip = _contextMenuStrip;
        _mainIcon.DoubleClick += delegate
        {
            SendHideShowCommand();
        };
        _mainIcon.Icon = new System.Drawing.Icon(EmbeddedResources.AppIcon, System.Windows.Forms.SystemInformation.SmallIconSize);
        _mainIcon.Text = AppInfo.Name;
    }

    public void SetFanControlEngine(FanControlEngine engine)
    {
        if (engine == null)
            return;

        ToolStripMenuItem fanMenu = new(L("Perfil das ventoinhas"));

        void AddPreset(string text, GlobalFanPreset preset)
        {
            ToolStripMenuItem item = new(text) { Tag = preset };
            item.Click += (_, _) => { engine.ApplyPreset(preset); UpdateChecks(); };
            fanMenu.DropDownItems.Add(item);
        }

        void UpdateChecks()
        {
            foreach (ToolStripMenuItem item in fanMenu.DropDownItems)
                item.Checked = (GlobalFanPreset)item.Tag == engine.ActivePreset;
        }

        AddPreset(L("BIOS (padrão)"), GlobalFanPreset.DefaultBios);
        AddPreset(L("Silencioso"), GlobalFanPreset.Silent);
        AddPreset(L("Equilibrado"), GlobalFanPreset.Balanced);
        AddPreset(L("Desempenho"), GlobalFanPreset.Performance);
        AddPreset(L("Personalizado"), GlobalFanPreset.Custom);

        fanMenu.DropDownOpening += (_, _) => UpdateChecks();
        engine.PresetChanged += (_, _) => UpdateChecks();

        _contextMenuStrip.Items.Insert(1, fanMenu);
    }

    /// <summary>Takes the icons of a device that left. Interface thread only, like <see cref="HardwareAdded" />.</summary>
    public void HardwareRemoved(IHardware hardware)
    {
        hardware.SensorAdded -= SensorAdded;
        hardware.SensorRemoved -= SensorRemoved;

        foreach (ISensor sensor in hardware.Sensors)
            SensorRemoved(sensor);

        foreach (IHardware subHardware in hardware.SubHardware)
            HardwareRemoved(subHardware);
    }

    /// <summary>Shows the icons the user chose for the sensors of this device, now and as they appear.</summary>
    public void HardwareAdded(IHardware hardware)
    {
        foreach (ISensor sensor in hardware.Sensors)
            SensorAdded(sensor);

        hardware.SensorAdded += SensorAdded;
        hardware.SensorRemoved += SensorRemoved;

        foreach (IHardware subHardware in hardware.SubHardware)
            HardwareAdded(subHardware);
    }

    private void SensorAdded(ISensor sensor)
    {
        if (_settings.GetValue(new Identifier(sensor.Identifier, "tray").ToString(), false))
            Add(sensor);
    }

    private void SensorRemoved(ISensor sensor)
    {
        if (Contains(sensor))
            Remove(sensor, false);
    }

    public void Dispose()
    {
        foreach (SensorNotifyIcon icon in _sensorList)
            icon.Dispose();
        _mainIcon.Dispose();
        _contextMenuStrip.Dispose();
    }

    public void Redraw()
    {
        foreach (SensorNotifyIcon icon in _sensorList)
            icon.Update();
    }

    public bool Contains(ISensor sensor)
    {
        foreach (SensorNotifyIcon icon in _sensorList)
            if (icon.Sensor == sensor)
                return true;
        return false;
    }

    public void Add(ISensor sensor)
    {
        if (Contains(sensor))
            return;

        _sensorList.Add(new SensorNotifyIcon(this, sensor, _settings, _unitManager));
        UpdateMainIconVisibility();
        _settings.SetValue(new Identifier(sensor.Identifier, "tray").ToString(), true);
    }

    public void Remove(ISensor sensor)
    {
        Remove(sensor, true);
    }

    private void Remove(ISensor sensor, bool deleteConfig)
    {
        SensorNotifyIcon instance = null;
        foreach (SensorNotifyIcon icon in _sensorList)
            if (icon.Sensor == sensor)
                instance = icon;

        if (instance != null)
        {
            _sensorList.Remove(instance);
            instance.Dispose();
            UpdateMainIconVisibility();
            if (deleteConfig)
                _settings.Remove(new Identifier(sensor.Identifier, "tray").ToString());
        }
    }

    public event EventHandler HideShowCommand;

    public void SendHideShowCommand()
    {
        HideShowCommand?.Invoke(this, null);
    }

    public event EventHandler ExitCommand;

    public void SendExitCommand()
    {
        ExitCommand?.Invoke(this, null);
    }

    private void UpdateMainIconVisibility()
    {
        _mainIcon.Visible = _mainIconEnabled && _sensorList.Count == 0;
    }

    public bool IsMainIconEnabled
    {
        get { return _mainIconEnabled; }
        set
        {
            if (_mainIconEnabled != value)
            {
                _mainIconEnabled = value;
                UpdateMainIconVisibility();
            }
        }
    }
}
