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
    /// Called on the update thread right after the sensors were read. The frame rate is the one the HUD already measured
    /// (no second reading of the frame-rate monitor); it is only there while a game is measured.
    /// </summary>
    private void RecordHistory()
    {
        _history?.Record(_computer, _overlayTelemetry.LastFps);
    }

    /// <summary>The statistics page is built on first use and reads the history each time it is shown.</summary>
    private void ShowStatistics()
    {
        if (_statisticsPanel == null)
        {
            _statisticsPanel = new StatisticsPanel(_history, () => _computer) { Dock = DockStyle.Fill, Visible = false };
            _content.Controls.Add(_statisticsPanel);
        }

        // Becoming visible reads the history.
        _statisticsPanel.Visible = true;
        _statisticsPanel.BringToFront();
    }

    private void OnHistorySuspend() => _history?.OnSuspend();

    private void OnHistoryResume() => _history?.OnResume();

    private void DisposeHistory()
    {
        _history?.Dispose();
    }
}
