// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// Partial Copyright (C) Michael Möller <mmoeller@openhardwaremonitor.org> and Contributors.
// All Rights Reserved.

using System;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Aga.Controls.Tree.NodeControls;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Storage;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI;

public sealed partial class MainForm
{
    private void ExitClick(object sender, EventArgs e)
    {
        CloseApplication();
    }

    /// <summary>Full shutdown requested from outside the window (the "--exit" command line of another process).</summary>
    public void RequestExit() => CloseApplication();

    /// <summary>True when the application must open again after closing.</summary>
    public bool RestartRequested { get; private set; }

    // The texts are read when each control is created, so a new language needs a new start.
    private void ChangeLanguage(string choice)
    {
        if (!Loc.IsCurrent(choice))
        {
            if (!FluentConfirmDialog.Ask(this, L("Mudar o idioma?"),
                    L("A aplicação fecha e volta a abrir no novo idioma, o que demora alguns segundos.\n\nAs definições, os perfis e o histórico mantêm-se. Se cancelar, fica tudo como está."),
                    L("Reiniciar agora")))
                return;

            RestartRequested = true;
        }

        _settings.SetValue(Loc.SettingKey, choice);
        if (RestartRequested)
            BeginInvoke(CloseApplication);
    }

    private void CloseApplication()
    {
        FormClosed -= MainForm_FormClosed;

        // Static system event: detach so a resume after shutdown never resets the closed computer.
        Microsoft.Win32.SystemEvents.PowerModeChanged -= PowerModeChanged;

        Visible = false;
        _systemTray.IsMainIconEnabled = false;
        timer.Enabled = false;
        DisposeHistory();
        FanControl.FanControlEngine.RestoreAllControlsToDefault();
        _computer.Close();
        SaveConfiguration();
        _systemTray.Dispose();
        _gpuTuningEngine?.Dispose();
        _cpuTuningEngine?.Dispose();
        _hotkeyManager?.Dispose();
        DisposeFpsMonitor();
        _overlayForm?.Dispose();
        DisposeUpdates();
        timer.Dispose();
        backgroundUpdater.Dispose();

        Application.Exit();
    }

    private void MainForm_FormClosed(object sender, FormClosedEventArgs e)
    {
        CloseApplication();
    }


    private bool _startupComplete;

    // Started elevated from a non-elevated shell, Windows tends to open the window behind the others.
    private void BringToForeground()
    {
        Activate();
        TopMost = true;
        TopMost = false;
    }

    private void SysTrayHideShow()
    {
        // The tray icon exists while the constructor is still detecting hardware; showing the half-built
        // window at that point crashed on options that were not created yet.
        if (!_startupComplete)
            return;

        // A window minimized to the taskbar comes back instead of being hidden.
        Visible = !Visible || WindowState == FormWindowState.Minimized;
        if (Visible)
        {
            // Restore returns to the previous size, so a maximized window stays maximized.
            if (WindowState == FormWindowState.Minimized)
                ShowWindow(Handle, SW_RESTORE);
            ResetWorkingSetTrimmed();
            BringToForeground();
            ApplyAdaptivePolling();
            treeView.Invalidate();
        }
        else
        {
            OnHiddenToTray();
        }
    }

    private void OnHiddenToTray()
    {
        ApplyAdaptivePolling();
        TryTrimWorkingSetOnce();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && _minimizeOnClose.Value)
        {
            e.Cancel = true;
            Visible = false;
            OnHiddenToTray();
            return;
        }

        FanControl.FanControlEngine.RestoreAllControlsToDefault();
        base.OnFormClosing(e);
    }

    private const int SW_RESTORE = 9;

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int command);

    [DllImport("psapi.dll")]
    private static extern int EmptyWorkingSet(IntPtr hwProc);

    public static void TrimWorkingSet()
    {
        try
        {
            GC.Collect(2, GCCollectionMode.Aggressive, true, true);
            GC.WaitForPendingFinalizers();
            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                using var process = System.Diagnostics.Process.GetCurrentProcess();
                EmptyWorkingSet(process.Handle);
            }
        }
        catch
        {
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (HandleTitleBarMessage(ref m))
            return;

        const int WM_HOTKEY = 0x0312;
        if (m.Msg == WM_HOTKEY)
        {
            _hotkeyManager?.HandleWmHotkey(m.WParam.ToInt32());
            return;
        }

        // The back button of the mouse (or of the keyboard): Windows sends it up to the window from whatever is under it.
        const int WM_APPCOMMAND = 0x0319, APPCOMMAND_BROWSER_BACKWARD = 1;
        if (m.Msg == WM_APPCOMMAND && (((long)m.LParam >> 16) & 0xFFF) == APPCOMMAND_BROWSER_BACKWARD && GoBack())
        {
            m.Result = 1;
            return;
        }

        const int WM_WININICHANGE = 0x001A;
        if (m.Msg == WM_WININICHANGE && Marshal.PtrToStringUni(m.LParam) == "ImmersiveColorSet" && _settings.GetValue("theme", AutoTheme) == AutoTheme)
        {
            Theme.SetAutoTheme();
        }
        else
        {
            base.WndProc(ref m);
        }
    }

    private void HideShowClick(object sender, EventArgs e)
    {
        SysTrayHideShow();
    }


    private void ResetClick(object sender, EventArgs e)
    {
        // disable the fallback MainIcon during reset, otherwise icon visibility
        // might be lost
        _systemTray.IsMainIconEnabled = false;
        _computer.Reset();
        _systemTray.IsMainIconEnabled = true;
    }

}
