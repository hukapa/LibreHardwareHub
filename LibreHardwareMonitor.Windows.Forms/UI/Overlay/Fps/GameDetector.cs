// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.IO;

namespace LibreHardwareMonitor.Windows.Forms.UI.Overlay.Fps;

/// <summary>
/// Tells whether a game is being played, from what every update already reads: a window that covers its whole monitor, the
/// graphics card working, and a program that is neither part of Windows nor made to browse or play video. It reads nothing
/// and keeps nothing running; the name of a program is only asked for once, when it already looks like a game.
/// </summary>
public sealed class GameDetector
{
    private const float BusyGpuPercent = 20f;

    // One busy reading can be a window being opened; a loading screen or a menu can leave the graphics card idle for a while.
    private const int BusyReadings = 2;
    private const double MaxQuietSeconds = 30;

    private static readonly HashSet<string> Shell = new(StringComparer.OrdinalIgnoreCase)
    {
        "dwm", "explorer", "LibreHardwareHub", "ShellExperienceHost", "SearchHost", "StartMenuExperienceHost", "LockApp", "TextInputHost"
    };

    private static readonly HashSet<string> Media = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "vlc", "mpc-hc", "mpc-hc64", "mpc-be", "mpc-be64", "mpv",
        "PotPlayerMini64", "Microsoft.Media.Player", "Video.UI", "Netflix", "kodi", "PowerDVD", "POWERPNT", "ApplicationFrameHost"
    };

    private readonly Func<int, string> _nameOf;
    private int _pid;
    private bool? _isGame;
    private int _busyReadings;
    private double _quietSeconds;

    /// <param name="nameOf">Name of the executable of a process, or null when it is not known.</param>
    public GameDetector(Func<int, string> nameOf) => _nameOf = nameOf;

    /// <summary>True for the desktop, the compositor and this application, which present frames without being games.</summary>
    public static bool IsShell(string executable) => Shell.Contains(Path.GetFileNameWithoutExtension(executable));

    /// <summary>One reading; returns whether the program in front is a game being played.</summary>
    /// <param name="pid">Process of the window in front.</param>
    /// <param name="fullscreen">Whether that window covers its monitor.</param>
    /// <param name="gpuLoad">Load of the main graphics card in percent; NaN when unknown.</param>
    /// <param name="seconds">Time since the previous reading.</param>
    public bool Update(int pid, bool fullscreen, float gpuLoad, double seconds)
    {
        if (!fullscreen || pid != _pid)
        {
            _pid = fullscreen ? pid : 0;
            _isGame = null;
            _busyReadings = 0;
        }

        if (_pid <= 0)
            return false;

        if (gpuLoad >= BusyGpuPercent)
        {
            _busyReadings++;
            _quietSeconds = 0;
        }
        else if ((_quietSeconds += seconds) >= MaxQuietSeconds || _busyReadings < BusyReadings)
        {
            _busyReadings = 0;
        }

        return _busyReadings >= BusyReadings && (_isGame ??= IsGame(_nameOf(_pid)));
    }

    private static bool IsGame(string executable) =>
        !string.IsNullOrEmpty(executable) && !IsShell(executable) && !Media.Contains(Path.GetFileNameWithoutExtension(executable));
}
