// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Aga.Controls.Tree;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Dashboard;
using LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;
using LibreHardwareMonitor.Windows.Forms.UI.Icons;

namespace LibreHardwareMonitor.Windows.Forms.UI;

/// <summary>
/// Navigation. A page is named by the tag of its entry in the navigation pane: null is the overview, a
/// <see cref="ComponentKind" /> the page of a component and a string one of the tools.
/// </summary>
public sealed partial class MainForm
{
    private const string FansPage = "fan_control";
    private const string OverlayPage = "overlay_hud";
    private const string SensorsPage = "sensors";
    private const string StatisticsPage = "statistics";
    private const string SettingsPage = "settings";
    private const string StartPageSettingKey = "navigation.page";

    /// <summary>Tabs of a component page.</summary>
    private enum PageTab
    {
        Summary,
        Tuning,
        Health,
        Sensors
    }

    private static readonly PageTab[] TunableTabs = { PageTab.Summary, PageTab.Tuning, PageTab.Sensors };
    private static readonly PageTab[] DiskTabs = { PageTab.Summary, PageTab.Health, PageTab.Sensors };
    private static readonly PageTab[] PlainTabs = { PageTab.Summary, PageTab.Sensors };
    private static readonly PageTab[] SingleTab = { PageTab.Summary };

    // Ctrl+1..8 (Ctrl+9 shows the release notes).
    private static readonly (object Page, PageTab Tab)[] Shortcuts =
    {
        (null, PageTab.Summary), (FansPage, PageTab.Summary), (ComponentKind.Cpu, PageTab.Tuning), (ComponentKind.Gpu, PageTab.Tuning),
        (OverlayPage, PageTab.Summary), (ComponentKind.Storage, PageTab.Health), (StatisticsPage, PageTab.Summary), (SettingsPage, PageTab.Summary)
    };

    private object _openPage;
    private bool _shellReady;
    private string _startPage;

    private static PageTab[] TabsOf(object page) => page switch
    {
        ComponentKind.Cpu or ComponentKind.Gpu => TunableTabs,
        ComponentKind.Storage => DiskTabs,
        ComponentKind.Memory or ComponentKind.Motherboard => PlainTabs,
        _ => SingleTab
    };

    private static string TabTitle(PageTab tab) => tab switch
    {
        PageTab.Tuning => L("Ajuste"),
        PageTab.Health => L("Saúde"),
        PageTab.Sensors => L("Sensores"),
        _ => L("Resumo")
    };

    /// <summary>Goes to a page: selects its entry in the navigation pane, shows it and remembers it for the next start.</summary>
    private void OpenPage(object page, PageTab tab = PageTab.Summary)
    {
        _startPage = null;
        if (!_sidebar.SelectTag(page))
            return; // The PC does not have that component.

        if (page is null or ComponentKind or SensorsPage)
            _settings.SetValue(StartPageSettingKey, page?.ToString() ?? string.Empty);

        ShowPage(page, tab);
    }

    /// <summary>Swaps the page on screen.</summary>
    private void ShowPage(object page, PageTab tab)
    {
        _openPage = page;
        _shellReady = true;
        _content.SuspendLayout();
        ShowHeader(page, tab);
        Control target = PageControl(page, tab);
        if (target == _hardwareBentoPanel)
            _hardwareBentoPanel.Open(page as ComponentKind?, tab == PageTab.Sensors);

        foreach (Control c in _content.Controls)
        {
            if (c != target && c != _header)
                c.Visible = false;
        }

        target.BringToFront();
        target.Visible = true;
        _content.ResumeLayout(true);
        RefreshPage(target);
    }

    private void ShowHeader(object page, PageTab tab)
    {
        PageTab[] tabs = TabsOf(page);
        bool list = page is SensorsPage;
        _header.Visible = list || page is ComponentKind;
        if (!_header.Visible)
            return;

        _header.SuspendLayout();
        _headerTitle.Icon = _sidebar.SelectedItem?.Image;
        _headerTitle.Text = _sidebar.SelectedItem?.Text ?? string.Empty;
        _headerTitle.Detail = tab == PageTab.Sensors ? L("mínimos e máximos desde que a aplicação abriu") : string.Empty;
        _search.Visible = list;
        _tabs.Visible = tabs.Length > 1;
        if (_tabs.Visible)
            _tabs.SetItems(Array.ConvertAll(tabs, TabTitle), Array.IndexOf(tabs, tab));

        _header.ResumeLayout(true);
    }

    private Control PageControl(object page, PageTab tab) => page switch
    {
        ComponentKind.Cpu when tab == PageTab.Tuning => _cpuTuningPanel,
        ComponentKind.Gpu when tab == PageTab.Tuning => _gpuTuningPanel,
        ComponentKind.Storage when tab == PageTab.Health => Built(ref _diskHealthPanel, () => new DiskHealthPanel(() => _computer?.Hardware)),
        FansPage => _fanControlPanel,
        OverlayPage => _overlayEditorPanel,
        SensorsPage => _treeCard,
        StatisticsPage => Built(ref _statisticsPanel, () => new Statistics.StatisticsPanel(_history, () => _computer)),
        SettingsPage => Built(ref _settingsPanel, CreateSettingsPanel),
        _ => _hardwareBentoPanel
    };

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
        else if (page == _diskHealthPanel)
        {
            _diskHealthPanel.UpdateTelemetry(force: true);
        }
    }

    // ---- Start page ----

    // The page of the last session. Whoever used the "complete table" view of earlier versions starts on the sensor list.
    private void ReadStartPage()
    {
        _startPage = _settings.GetValue(StartPageSettingKey, _settings.GetValue("ui.view_mode", string.Empty) == "table" ? SensorsPage : string.Empty);
        foreach (string old in new[] { "ui.view_mode", "navigation.scope", "navigation.collapsed" })
            _settings.Remove(old);
    }

    // Devices show up one by one while the application starts: the page opens as soon as its entry exists.
    private void ShowStartPage(List<Controls.SidebarItem> items)
    {
        if (!string.IsNullOrEmpty(_startPage) && items.FirstOrDefault(i => i.Tag?.ToString() == _startPage) is { } start)
            OpenPage(start.Tag);
        else if (!_shellReady || !Equals(_sidebar.SelectedItem?.Tag, _openPage))
            ShowPage(_sidebar.SelectedItem?.Tag, PageTab.Summary);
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
            OpenPage(SensorsPage);
            _search.FocusSearch();
            return true;
        }

        if (keyData == (Keys.Control | Keys.D9))
        {
            ShowReleaseNotes();
            return true;
        }

        int shortcut = (int)(keyData & Keys.KeyCode) - (int)Keys.D1;
        if ((keyData & Keys.Modifiers) == Keys.Control && shortcut >= 0 && shortcut < Shortcuts.Length)
        {
            OpenPage(Shortcuts[shortcut].Page, Shortcuts[shortcut].Tab);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }
}
