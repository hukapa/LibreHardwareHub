// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.IO;
using System.Windows.Forms;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.Utilities;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI;

/// <summary>Wiring of the telemetry history: fed by the existing update cycle, never by a timer of its own.</summary>
public sealed partial class MainForm
{
    private TelemetryHistoryService _history;
    private StatisticsPanel _statisticsPanel;

    private void InitializeHistory()
    {
        _history = new TelemetryHistoryService(_settings, Path.Combine(AppInfo.DataDirectory, "history"));
    }

    /// <summary>
    /// Called on the update thread right after the sensors were read. The frame rate is only there while a game is measured:
    /// see <see cref="UpdateFpsMonitor" />.
    /// </summary>
    private void RecordHistory()
    {
        if (_history is { Enabled: true })
            _history.Record(_computer, _fpsMonitor?.GetSnapshot() ?? default);
    }

    private void OnHistorySuspend() => _history?.OnSuspend();

    private void OnHistoryResume() => _history?.OnResume();

    private void DisposeHistory()
    {
        _history?.Dispose();
    }
}
