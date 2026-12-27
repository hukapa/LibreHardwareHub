// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Statistics;

/// <summary>
/// Actions shared by the Estatisticas page, the AI preview and the settings card: build and copy the AI summary, and
/// show or open the folder where the history lives.
/// </summary>
internal static class HistoryActions
{
    public static readonly string CopiedText = L("Copiado!");
    public static readonly string BusyText = L("Tente de novo");

    /// <summary>Reads and analyses a period on the thread pool.</summary>
    public static void Load(TelemetryHistoryService history, HistoryRange range, Control owner, Action<Task<HistoryAnalysis>> done) =>
        OnPool(() => HistoryAnalysis.Load(history, range, DateTime.UtcNow), owner, done);

    /// <summary>
    /// Runs <paramref name="work" /> on the thread pool; the result is handed back to the UI thread of <paramref name="owner" />
    /// explicitly, whatever the caller's context, and dropped when the owner is gone.
    /// </summary>
    public static void OnPool<T>(Func<T> work, Control owner, Action<Task<T>> done)
    {
        Task.Run(work).ContinueWith(task =>
        {
            try
            {
                if (!owner.IsDisposed && owner.IsHandleCreated)
                    owner.BeginInvoke(new Action(() => done(task)));
            }
            catch (InvalidOperationException)
            {
                // The page was closed while the work was being done.
            }
        }, TaskScheduler.Default);
    }

    /// <summary>Hardware names are read here (UI thread); the files are read and analysed on the thread pool.</summary>
    public static Task<string> BuildMarkdownAsync(TelemetryHistoryService history, IComputer computer, HistoryRange range)
    {
        string hardware = AiDiagnosticsExporter.DescribeHardware(computer);
        bool names = history.IncludeProcessNames;
        return Task.Run(() => AiDiagnosticsExporter.Build(HistoryAnalysis.Load(history, range, DateTime.UtcNow), hardware, names));
    }

    /// <summary>Copies the Markdown with Windows line breaks; false when another application holds the clipboard.</summary>
    public static bool TryCopy(string markdown)
    {
        try
        {
            Clipboard.SetText(markdown.Replace("\n", Environment.NewLine));
            return true;
        }
        catch (ExternalException)
        {
            return false;
        }
    }

    /// <summary>Opens the folder in File Explorer, creating it first. The path goes as a single argument, never through a shell.</summary>
    public static void OpenFolder(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            ProcessStartInfo start = new(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe")) { UseShellExecute = false };
            start.ArgumentList.Add(directory);
            using Process _ = Process.Start(start);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or Win32Exception)
        {
            // Nothing to open; the path stays visible and selectable next to the button.
        }
    }

    /// <summary>Row with the full, selectable path of the folder and an "Abrir pasta" button.</summary>
    public static ToolbarRow FolderRow(string directory, bool onSurface, string caption = null)
    {
        ToolbarRow row = new() { OnSurface = onSurface };
        if (caption != null)
            row.Controls.Add(new MutedLabel { Text = caption, AutoSize = true, Font = FluentStyle.UiFontSmall });

        // As wide as the path itself, with the button right after it; on a row of the settings it shrinks when there is no room.
        PathBox path = new() { Text = directory };
        row.Controls.Add(path);
        FluentButton open = PageMetrics.FitButton(new FluentButton { Text = L("Abrir pasta") }, 28);
        open.Click += (_, _) => OpenFolder(directory);
        if (caption == null)
        {
            path.Tag = PageMetrics.Fill;
            open.Tag = PageMetrics.AlignRight;
        }

        row.Controls.Add(open);
        return row;
    }

    /// <summary>Read-only, borderless path that can be selected and copied; muted like secondary text.</summary>
    private sealed class PathBox : TextBox, IThemedControl
    {
        public PathBox()
        {
            ReadOnly = true;
            BorderStyle = BorderStyle.None;
            Font = FluentStyle.UiFontSmall;
        }

        public void ApplyTheme(Theme theme)
        {
            BackColor = Parent is ToolbarRow { OnSurface: true } ? theme.SurfaceColor : theme.BackgroundColor;
            ForeColor = theme.MutedForegroundColor;
        }
    }

    private sealed class MutedLabel : Label, IThemedControl
    {
        public void ApplyTheme(Theme theme)
        {
            BackColor = Parent is ToolbarRow { OnSurface: true } ? theme.SurfaceColor : theme.BackgroundColor;
            ForeColor = theme.MutedForegroundColor;
        }
    }
}

/// <summary>Button that confirms an action on itself for 2 s ("Copiado!") without taking focus or changing width.</summary>
public sealed class FeedbackButton : FluentButton
{
    private Timer _timer;
    private string _idleText;

    public void Flash(string text)
    {
        if (_timer == null)
        {
            _timer = new Timer { Interval = 2000 };
            _timer.Tick += (_, _) =>
            {
                _timer.Stop();
                Text = _idleText;
            };
        }

        if (!_timer.Enabled)
            _idleText = Text;

        _timer.Stop();
        Text = text;
        _timer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _timer?.Dispose();

        base.Dispose(disposing);
    }
}
