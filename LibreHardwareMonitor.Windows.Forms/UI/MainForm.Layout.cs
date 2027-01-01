// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Dashboard;
using LibreHardwareMonitor.Windows.Forms.UI.FanControl;
using LibreHardwareMonitor.Windows.Forms.UI.Icons;
using LibreHardwareMonitor.Windows.Forms.UI.Overlay;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.UI.Tuning;
using LibreHardwareMonitor.Windows.Forms.Utilities;

namespace LibreHardwareMonitor.Windows.Forms.UI;

/// <summary>
/// Shell layout: navigation pane, the header of the pages, the pages themselves and the footer with the version.
/// Which page is on screen is decided in MainForm.Navigation.cs.
/// </summary>
public sealed partial class MainForm
{
    private const string SidebarModeSettingKey = "navigation.sidebar";
    private const string ReadingsSettingKey = "navigation.readingsCollapsed";
    private const string WarnLinkSettingKey = "gpu.warnNarrowLink";
    private const int SidebarLogicalWidth = 232;
    private const int SidebarCompactLogicalWidth = 56;
    private const int CompactBreakpointLogical = 860;

    private SidebarPanel _sidebar;
    private AppFooter _footer;
    private Panel _content;

    // Header of the pages: the way back, what the page is and, on the sensor list, its options and the search box.
    private ToolbarRow _header;
    private FluentButton _back;
    private GroupHeader _headerTitle;
    private SearchBox _search;
    private FluentButton _listOptions;

    // Pages. The statistics and settings ones are built on first use.
    private HardwareBentoPanel _hardwareBentoPanel;
    private CardPanel _treeCard;
    private FanControlPanel _fanControlPanel;
    private CpuTuningPanel _cpuTuningPanel;
    private GpuTuningPanel _gpuTuningPanel;
    private OverlayEditorPanel _overlayEditorPanel;

    private void InitializeShell()
    {
        SuspendLayout();

        Controls.Remove(splitContainer);
        _treeCard = new CardPanel { Dock = DockStyle.Fill, Visible = false };
        _treeCard.Controls.Add(splitContainer);

        _hardwareBentoPanel = new HardwareBentoPanel(() => _computer, () => _history, AppliedProfile)
        {
            ReadingsCollapsed = _settings.GetValue(ReadingsSettingKey, false),
            WarnNarrowLink = _settings.GetValue(WarnLinkSettingKey, true)
        };
        _hardwareBentoPanel.NarrowLinkDismissed += delegate { _settings.SetValue(WarnLinkSettingKey, false); };
        _hardwareBentoPanel.ReadingsCollapsedChanged += delegate { _settings.SetValue(ReadingsSettingKey, _hardwareBentoPanel.ReadingsCollapsed); };
        _hardwareBentoPanel.ComponentRequested += kind => OpenPage(kind, linked: true);
        _hardwareBentoPanel.DriveRequested += drive => OpenPage(drive, linked: true);
        _hardwareBentoPanel.ActionRequested += kind => OpenPage(kind switch
        {
            ComponentKind.Cpu => CpuTuningPage,
            ComponentKind.Gpu => GpuTuningPage,
            _ => FansPage
        }, linked: true);
        _hardwareBentoPanel.StatisticsRequested += area =>
        {
            ((StatisticsPanel)PageControl(StatisticsPage)).ChooseToday();
            OpenPage((object)area ?? StatisticsPage, linked: true);
        };
        _overlayEditorPanel = new OverlayEditorPanel(_overlayConfig, _overlayTelemetry, () => _computer, ApplyOverlayConfig) { Visible = false };
        _fanControlPanel = new FanControlPanel { Dock = DockStyle.Fill, Visible = false };
        _gpuTuningPanel = new GpuTuningPanel { Dock = DockStyle.Fill, Visible = false };
        _cpuTuningPanel = new CpuTuningPanel { Dock = DockStyle.Fill, Visible = false };

        _back = new FluentButton { Visible = false };
        _back.Click += delegate { GoBack(); };
        _headerTitle = new GroupHeader { PageTitle = true, Tag = PageMetrics.Fill };
        _search = new SearchBox { Width = LogicalToDeviceUnits(300), Tag = PageMetrics.AlignRight };
        _search.SearchChanged += Search_SearchChanged;
        _listOptions = PageMetrics.FitButton(new FluentButton { Text = L("Opções da lista"), Tag = PageMetrics.AlignRight });
        _header = new ToolbarRow
        {
            Dock = DockStyle.Top,
            Visible = false,
            Height = LogicalToDeviceUnits(48),
            Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(12))
        };
        _header.Controls.AddRange(new Control[] { _back, _headerTitle, _listOptions, _search });

        // Docking runs from the back of the z-order: the header first, then the page. Same gutter on both sides, so the
        // cards never touch the navigation pane.
        int gutter = LogicalToDeviceUnits(12);
        _content = new Panel { Dock = DockStyle.Fill, Padding = new Padding(gutter, LogicalToDeviceUnits(8), gutter, 0) };
        _content.Controls.AddRange(new Control[] { _overlayEditorPanel, _cpuTuningPanel, _gpuTuningPanel, _fanControlPanel, _hardwareBentoPanel, _treeCard, _header });

        _footer = new AppFooter { Dock = DockStyle.Bottom, Padding = new Padding(gutter + LogicalToDeviceUnits(2), 0, 0, 0), HasNews = _settings.GetValue(SeenNotesSettingKey, string.Empty) != AppInfo.Version };
        _footer.NewsRequested += delegate { ShowReleaseNotes(); };

        _sidebar = new SidebarPanel { Dock = DockStyle.Left, Width = LogicalToDeviceUnits(SidebarLogicalWidth) };
        _sidebar.SelectionChanged += delegate { OpenPage(_sidebar.SelectedItem?.Tag); };
        _sidebar.CompactToggleRequested += delegate
        {
            _settings.SetValue(SidebarModeSettingKey, _sidebar.Compact ? "wide" : "compact");
            UpdateShellDensity();
        };

        // Docking runs from the back of the z-order: sidebar first, then the footer and the content.
        Controls.Add(_content);
        Controls.Add(_footer);
        Controls.Add(_sidebar);

        ReadStartPage();
        Resize += delegate { UpdateShellDensity(); };
        UpdateShellDensity();
        ResumeLayout(true);
    }

    // What the card that opens the tuning of a component says about it; null when the values match no profile.
    private string AppliedProfile(ComponentKind kind) => kind switch
    {
        ComponentKind.Cpu => _cpuTuningPanel.AppliedProfile,
        ComponentKind.Gpu => _gpuTuningPanel.AppliedProfile,
        _ => null
    };

    private void UpdateShellDensity()
    {
        if (_sidebar == null)
            return;

        // Automatic by window width unless the user chose a mode with the navigation button.
        string mode = _settings.GetValue(SidebarModeSettingKey, "auto");
        bool compact = mode == "auto" ? ClientSize.Width < LogicalToDeviceUnits(CompactBreakpointLogical) : mode == "compact";
        _sidebar.Compact = compact;
        _sidebar.Width = LogicalToDeviceUnits(compact ? SidebarCompactLogicalWidth : SidebarLogicalWidth);
    }

    /// <summary>Rebuilds the navigation pane after hardware was added or removed.</summary>
    private void RefreshShell()
    {
        if (_sidebar == null)
            return;

        _overlayTelemetry.Invalidate();
        _history?.InvalidateSensors();

        string components = L("Componentes"), tools = L("Ferramentas");
        List<SidebarItem> items = new() { new SidebarItem(L("Visão geral"), FluentIcons.Computer, null, Shortcut: "Ctrl+1") };

        // One entry per kind of component, whatever the number of memory modules, drives or network adapters.
        foreach (IGrouping<ComponentKind, IHardware> kind in _computer.Hardware.GroupBy(h => ComponentKinds.Of(h.HardwareType)).OrderBy(g => g.Key))
        {
            HardwareType icon = (SensorLookup.PrimaryGpu(kind) ?? kind.First()).HardwareType;
            items.Add(new SidebarItem(kind.Key.Title(), FluentIcons.ForHardware(icon), kind.Key, components));
        }

        items.Add(new SidebarItem(L("Ventoinhas"), FluentIcons.ForSensorType(SensorType.Fan), FansPage, tools, Shortcut: "Ctrl+2"));
        items.Add(new SidebarItem("Overlay HUD", FluentIcons.ForSensorType(SensorType.Level), OverlayPage, tools, Shortcut: "Ctrl+5"));
        items.Add(new SidebarItem(L("Todos os sensores"), FluentIcons.ForSensorType(SensorType.Load), SensorsPage, tools, Shortcut: "Ctrl+F"));
        items.Add(new SidebarItem(L("Estatísticas"), FluentIcons.Statistics, StatisticsPage, Footer: true, Shortcut: "Ctrl+7"));
        items.Add(new SidebarItem(L("Definições"), FluentIcons.Settings, SettingsPage, Footer: true, Shortcut: "Ctrl+8"));

        _sidebar.SetItems(items, _open.Entry);
        ShowStartPage(items);
    }
}
