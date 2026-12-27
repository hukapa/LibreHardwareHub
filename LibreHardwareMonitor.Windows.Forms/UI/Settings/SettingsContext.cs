// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using LibreHardwareMonitor.Windows.Forms.UI.Updates;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Settings;

/// <summary>
/// What the Definicoes page needs from the main window: the options it edits (the same objects the window uses) and the actions that apply a theme or a unit.
/// </summary>
public sealed class SettingsContext
{
    public UserOption Startup { get; init; }

    public bool StartupAvailable { get; init; }

    public UserOption StartMinimized { get; init; }

    public UserOption MinimizeOnClose { get; init; }

    /// <summary>The kinds of component that can be read or left out.</summary>
    public IReadOnlyList<(string Text, UserOption Option)> Components { get; init; }

    public UserRadioGroup UpdateInterval { get; init; }

    public UserRadioGroup SmartCycle { get; init; }

    public UserOption WakeDrives { get; init; }

    public UserOption IgnoreUsbDrives { get; init; }

    public UserOption LogSensors { get; init; }

    public UserRadioGroup LogInterval { get; init; }

    public UserRadioGroup LogRotation { get; init; }

    /// <summary>The saved theme choice: "auto" or a theme id.</summary>
    public Func<string> GetTheme { get; init; }

    public Func<TemperatureUnit> GetUnit { get; init; }

    public Action<TemperatureUnit> SetUnit { get; init; }

    /// <summary>Applies a theme choice ("auto", "dark", "black" or "light") and remembers it.</summary>
    public Action<string> SetTheme { get; init; }

    /// <summary>The saved language choice: "auto" or a culture name.</summary>
    public Func<string> GetLanguage { get; init; }

    /// <summary>Asks to restart in another language; the choice stays as it was when the user cancels.</summary>
    public Action<string> SetLanguage { get; init; }

    public UpdateService Updates { get; init; }

    public TelemetryHistoryService History { get; init; }

    /// <summary>Hardware for the AI export (names of the CPU and GPU).</summary>
    public LibreHardwareMonitor.Hardware.IComputer Computer { get; init; }
}
