// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Aga.Controls.Tree;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Dashboard;
using LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI;

/// <summary>
/// Navigation. A page is named by an object: null is the overview, a <see cref="ComponentKind" /> the page of a component,
/// a <see cref="HistoryArea" /> how its day or week went, an <see cref="Identifier" /> a drive and a string one of the tools. The first ones and the tools have an
/// entry in the navigation pane; the others are opened from a page and go back to it.
/// </summary>
public sealed partial class MainForm
{
    private const string FansPage = "fan_control";
    private const string OverlayPage = "overlay_hud";
    private const string SensorsPage = "sensors";
    private const string StatisticsPage = "statistics";
    private const string SettingsPage = "settings";
    private const string CpuTuningPage = "cpu_tuning";
    private const string GpuTuningPage = "gpu_tuning";
    private const string StartPageSettingKey = "navigation.page";
    private const int MaxTrail = 30;

    // Ctrl+1..8 (Ctrl+9 shows the release notes).
    private static readonly object[] Shortcuts = { null, FansPage, CpuTuningPage, GpuTuningPage, OverlayPage, ComponentKind.Storage, StatisticsPage, SettingsPage };

    /// <summary>A page as the user left it.</summary>
    /// <param name="Page">What it shows.</param>
    /// <param name="Entry">The entry of the navigation pane it belongs to.</param>
    /// <param name="Linked">True when it was opened from another page, which it offers to go back to.</param>
    /// <param name="Scroll">How far down it was.</param>
    /// <param name="Focus">What had the keyboard focus.</param>
    private readonly record struct Place(object Page, object Entry, bool Linked = false, int Scroll = 0, Control Focus = null);

    private readonly List<Place> _trail = new();
    private Place _open;
    private bool _shellReady;
    private string _startPage;
    private int _warmUp = -3;
    private DiskHealthPanel _diskHealthPanel;

    /// <summary>
    /// Goes to a page and remembers the one left behind. <paramref name="linked" /> is for what is opened from inside a page:
    /// the new one then shows the button to go back.
    /// </summary>
    private void OpenPage(object page, bool linked = false)
    {
        _startPage = null;
        if (_shellReady && Equals(page, _open.Page))
            return;

        // How a component is tuned or how its day went still belongs to the page it was opened from.
        object entry = page switch
        {
            CpuTuningPage => ComponentKind.Cpu,
            GpuTuningPage => ComponentKind.Gpu,
            Identifier => ComponentKind.Storage,
            HistoryArea => _open.Entry,
            _ => page
        };
        if (!_sidebar.SelectTag(entry))
            return; // The PC does not have that component.

        if (_shellReady)
        {
            if (_trail.Count == MaxTrail)
                _trail.RemoveAt(0);

            _trail.Add(_open with { Scroll = _hardwareBentoPanel.ScrollPosition, Focus = ActiveControl });
        }

        Go(new Place(page, entry, linked || !Equals(page, entry)));
    }

    /// <summary>Returns to the page the user came from, as it was; false when there is none.</summary>
    private bool GoBack()
    {
        if (_open.Page is HistoryArea && _statisticsPanel.CloseDay())
            return true;

        while (_trail.Count > 0)
        {
            Place last = _trail[^1];
            _trail.RemoveAt(_trail.Count - 1);
            if (!_sidebar.SelectTag(last.Entry))
                continue; // The component was removed meanwhile.

            Go(last);
            return true;
        }

        return false;
    }

    // Shows a page whose entry is already selected and remembers it for the next start.
    private void Go(Place place)
    {
        if (place.Page is null or ComponentKind or SensorsPage)
            _settings.SetValue(StartPageSettingKey, place.Page?.ToString() ?? string.Empty);

        ShowPage(place);
        (place.Focus is { IsDisposed: false, CanFocus: true } ? place.Focus : _sidebar).Focus();
    }

    /// <summary>
    /// Swaps the page on screen. Drawing is suspended meanwhile, so the new page appears at once and complete instead of
    /// being seen while it is put together.
    /// </summary>
    private void ShowPage(Place place)
    {
        _open = place;
        _shellReady = true;
        bool drawn = _content.IsHandleCreated;
        if (drawn)
            SendMessage(_content.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);

        try
        {
            _content.SuspendLayout();
            ShowHeader();
            Control target = PageControl(place.Page);
            if (target == _hardwareBentoPanel)
                _hardwareBentoPanel.Open(place.Page as ComponentKind?);
            else if (target == _statisticsPanel)
                _statisticsPanel.Open(place.Page as HistoryArea?);
            else if (place.Page is Identifier drive)
                _diskHealthPanel.Open(drive);

            foreach (Control c in _content.Controls)
            {
                if (c != target && c != _header)
                    c.Visible = false;
            }

            target.BringToFront();
            target.Visible = true;
            _content.ResumeLayout(true);
            if (target == _hardwareBentoPanel)
                _hardwareBentoPanel.ScrollPosition = place.Scroll;

            RefreshPage(target);
        }
        finally
        {
            if (drawn)
            {
                SendMessage(_content.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                RedrawWindow(_content.Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW);
            }
        }
    }

    private void ShowHeader()
    {
        object page = _open.Page;
        // Not read back from the controls: before the window is on screen all of them say they are hidden.
        bool linked = _open.Linked && _trail.Count > 0;
        bool shown = linked || page is not (null or FansPage or OverlayPage or SettingsPage);
        _back.Visible = linked;
        _header.Visible = shown;
        if (!shown)
            return;

        _header.SuspendLayout();
        if (linked)
        {
            object from = _trail[^1].Page;
            _back.Text = from == null ? L("Voltar à Visão geral") : L($"Voltar a {TitleOf(from)}");
            PageMetrics.FitButton(_back);
        }

        _headerTitle.Icon = page is HistoryArea area ? AreaSummary.IconOf(area) : _sidebar.SelectedItem?.Image;
        _headerTitle.Text = TitleOf(page);
        _search.Visible = _listOptions.Visible = page is SensorsPage;
        _header.ResumeLayout(true);
    }

    private string TitleOf(object page) => page switch
    {
        CpuTuningPage => L("Ajustar o processador"),
        GpuTuningPage => L("Ajustar a placa gráfica"),
        Identifier => L("Saúde do disco"),
        HistoryArea area => L($"Histórico: {HistoryAreas.Title(area).ToLowerFirst()}"),
        _ => _sidebar.Find(page)?.Text ?? string.Empty
    };

    private Control PageControl(object page) => page switch
    {
        CpuTuningPage => _cpuTuningPanel,
        GpuTuningPage => _gpuTuningPanel,
        FansPage => _fanControlPanel,
        OverlayPage => _overlayEditorPanel,
        SensorsPage => _treeCard,
        StatisticsPage or HistoryArea => Built(ref _statisticsPanel, CreateStatisticsPanel),
        Identifier => Built(ref _diskHealthPanel, () => new DiskHealthPanel(() => _computer.Hardware)),
        SettingsPage => Built(ref _settingsPanel, CreateSettingsPanel),
        _ => _hardwareBentoPanel
    };

    private StatisticsPanel CreateStatisticsPanel()
    {
        StatisticsPanel panel = new(_history, () => _computer);
        panel.DetailRequested += area => OpenPage(area, linked: true);
        return panel;
    }

    // Pages that are not needed at startup are built the first time they are asked for.
    private T Built<T>(ref T page, Func<T> create) where T : Control
    {
        if (page == null)
        {
            page = create();
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            _content.Controls.Add(page);
        }

        return page;
    }

    // Fresh readings for a page that just came on screen. The others read what they need when they become visible.
    private void RefreshPage(Control page)
    {
        if (page == _fanControlPanel)
        {
            if (_fanControlPanel.CardCount == 0)
                _fanControlPanel.RefreshChannels();
            _fanControlPanel.UpdateTelemetry();
        }
        else if (page == _cpuTuningPanel)
        {
            _cpuTuningPanel.UpdateTelemetry();
        }
        else if (page == _gpuTuningPanel)
        {
            _gpuTuningPanel.UpdateTelemetry();
        }
        else if (page == _overlayEditorPanel)
        {
            _overlayTelemetry.Update(_computer);
            _overlayEditorPanel.SyncState();
        }
    }

    /// <summary>
    /// The two pages with the most controls take a few tenths of a second to open for the first time. They are prepared
    /// here, one per sensor cycle while the window is open, so the first click is as fast as the next ones.
    /// </summary>
    private void WarmUpNextPage()
    {
        if (_warmUp > 1)
            return;

        switch (_warmUp++)
        {
            case 0:
                CreateHandles(_overlayEditorPanel);
                break;
            case 1:
                CreateHandles(PageControl(SettingsPage));
                break;
        }

        static void CreateHandles(Control control)
        {
            _ = control.Handle;
            foreach (Control child in control.Controls)
                CreateHandles(child);
        }
    }

    // ---- Start page ----

    // The page of the last session. Whoever used the "complete table" view of earlier versions starts on the sensor list.
    private void ReadStartPage()
    {
        _startPage = _settings.GetValue(StartPageSettingKey, _settings.GetValue("ui.view_mode", string.Empty) == "table" ? SensorsPage : string.Empty);
        foreach (string old in new[] { "ui.view_mode", "navigation.scope", "navigation.collapsed", "plotStroke", "splitPanelScalingSetting" })
            _settings.Remove(old);
    }

    // Devices show up one by one while the application starts: the page opens as soon as its entry exists.
    private void ShowStartPage(List<Controls.SidebarItem> items)
    {
        if (!string.IsNullOrEmpty(_startPage) && items.FirstOrDefault(i => i.Tag?.ToString() == _startPage) is { } start)
            OpenPage(start.Tag);
        else if (!_shellReady || !Equals(_sidebar.SelectedItem?.Tag, _open.Entry))
            ShowPage(new Place(_sidebar.SelectedItem?.Tag, _sidebar.SelectedItem?.Tag));
    }

    // ---- Sensor list ----

    private void Search_SearchChanged(object sender, EventArgs e)
    {
        if (treeView.Model is TreeModel model)
        {
            model.Filter = _search.Query;
            RestoreExpandedState();
        }
    }

    /// <summary>
    /// Re-applies the expand state to nodes reloaded by a filter change: everything is expanded while searching (without
    /// persisting), otherwise the persisted state is used.
    /// </summary>
    private void RestoreExpandedState()
    {
        bool searching = (treeView.Model as TreeModel)?.Filter.Length > 0;
        treeView.BeginUpdate();
        foreach (TreeNodeAdv node in treeView.AllNodes.ToList())
            node.IsExpanded = searching || node.Tag is not IExpandPersistNode persist || persist.Expanded;

        treeView.EndUpdate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.F))
        {
            // The settings have a search of their own; from anywhere else it is the one of the sensors.
            if (_open.Page is SettingsPage)
            {
                _settingsPanel.FocusSearch();
                return true;
            }

            OpenPage(SensorsPage);
            _search.FocusSearch();
            return true;
        }

        if (keyData == (Keys.Control | Keys.D9))
        {
            ShowReleaseNotes();
            return true;
        }

        if (keyData == (Keys.Alt | Keys.Left) && GoBack())
            return true;

        int shortcut = (int)(keyData & Keys.KeyCode) - (int)Keys.D1;
        if ((keyData & Keys.Modifiers) == Keys.Control && shortcut >= 0 && shortcut < Shortcuts.Length)
        {
            OpenPage(Shortcuts[shortcut]);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    // Only reached when the control with the focus has no use for the key (an open list closes itself with it).
    protected override bool ProcessDialogKey(Keys keyData) => (keyData == Keys.Escape && _back.Visible && GoBack()) || base.ProcessDialogKey(keyData);

    private const int WM_SETREDRAW = 0x000B;
    private const uint RDW_INVALIDATE = 0x0001, RDW_ERASE = 0x0004, RDW_ALLCHILDREN = 0x0080, RDW_UPDATENOW = 0x0100;

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr region, uint flags);
}
