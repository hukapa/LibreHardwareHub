// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Hardware.Gpu;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;
using LibreHardwareMonitor.Windows.Forms.UI.Icons;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>
/// Visual page of the hardware. The overview shows how the day went and one card of fixed size per component; the page of a
/// component reads from top to bottom: its cards and its day, what can be done about it and, last, every
/// sensor.
/// </summary>
public sealed class HardwareBentoPanel : Panel, IThemedControl
{
    private const int CardColumnLogical = 340;
    private static readonly TimeSpan TodayInterval = TimeSpan.FromMinutes(5);

    private readonly Func<IComputer> _computer;
    private readonly Func<TelemetryHistoryService> _history;
    private readonly Dictionary<IHardware, BentoCardBase> _cards = new();
    private readonly Func<ComponentKind, string> _profile;
    private readonly List<IHardware> _devices = new();

    // Devices with a card on the page, in the order they are shown, and the same list being built for the next update.
    private List<IHardware> _shown = new();
    private List<IHardware> _next = new();

    private readonly HealthHeader _health;
    private StorageBentoCard _worstDrive;
    private int _worstDrives;
    private bool _healthShown;
    private (HistoryAnalysis, DiskHealthReport, int, PcieLink?) _sentence;
    private PcieLink? _narrowLink;
    private readonly NarrowLinkCard _linkCard;
    private readonly StatisticsCard _dayCard;
    private readonly DetailsCard _details;
    private readonly WrapGrid _grid;
    private readonly ActionCard _action;
    private readonly SensorTables _readings;
    private readonly StackPanel _page;
    private readonly ScrollHost _host;

    private ComponentKind? _kind;
    private HistoryAnalysis _today;
    private DateTime _todayTime;

    /// <param name="computer">Where the devices come from.</param>
    /// <param name="history">Where the day comes from.</param>
    /// <param name="profile">Name of the tuning profile a component is using, if any.</param>
    public HardwareBentoPanel(Func<IComputer> computer, Func<TelemetryHistoryService> history, Func<ComponentKind, string> profile)
    {
        _profile = profile;
        _computer = computer;
        _history = history;
        DoubleBuffered = true;
        Dock = DockStyle.Fill;

        _health = new HealthHeader { Visible = false, Cursor = Cursors.Hand };
        _health.Click += (_, _) => OpenHealth();
        _details = new DetailsCard { Visible = false };
        _dayCard = new StatisticsCard(HistoryArea.Cpu) { Visible = false };
        _dayCard.Click += (_, _) => StatisticsRequested?.Invoke(_dayCard.Area);

        _grid = new WrapGrid { MinColumnWidth = CardColumnLogical, BalanceRows = true };
        _grid.Controls.Add(_details);
        _grid.Controls.Add(_dayCard);

        _linkCard = new NarrowLinkCard { Visible = false };
        _linkCard.Dismissed += (_, _) =>
        {
            WarnNarrowLink = false;
            Rebuild();
            NarrowLinkDismissed?.Invoke(this, EventArgs.Empty);
        };

        _action = new ActionCard { Visible = false };
        _action.Click += (_, _) => ActionRequested?.Invoke(_kind.GetValueOrDefault());
        _readings = new SensorTables { Visible = false };
        _readings.CollapsedChanged += (_, _) =>
        {
            Rebuild();
            ReadingsCollapsedChanged?.Invoke(this, EventArgs.Empty);
        };

        _page = new StackPanel { Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(8)) };
        _page.Controls.AddRange(new Control[] { _health, _linkCard, _grid, _action, _readings });
        _host = new ScrollHost(_page) { Dock = DockStyle.Fill };
        Controls.Add(_host);
    }

    /// <summary>Raised when a card of the overview is opened.</summary>
    public event Action<ComponentKind> ComponentRequested;

    /// <summary>Raised when a drive is opened, from its card on the page of the drives or from the sentence of the overview.</summary>
    public event Action<Identifier> DriveRequested;

    /// <summary>Raised when the user wants to tune the component or, on the motherboard, to control its fans.</summary>
    public event Action<ComponentKind> ActionRequested;

    /// <summary>Raised when the day is opened: the area to detail, or null for all of them.</summary>
    public event Action<HistoryArea?> StatisticsRequested;

    /// <summary>Raised when the user folds or unfolds the tables of sensors.</summary>
    public event EventHandler ReadingsCollapsedChanged;

    /// <summary>Raised when the user does not want to be told again about the link of the graphics card.</summary>
    public event EventHandler NarrowLinkDismissed;

    /// <summary>Tells when the graphics card has fewer PCI Express lanes than it should.</summary>
    public bool WarnNarrowLink { get; set; } = true;

    public bool ReadingsCollapsed
    {
        get => _readings.Collapsed;
        set => _readings.Collapsed = value;
    }

    /// <summary>How far down the page is.</summary>
    public int ScrollPosition
    {
        get => _host.Position;
        set => _host.Position = value;
    }

    /// <summary>Shows the overview (null) or the page of a component.</summary>
    public void Open(ComponentKind? kind)
    {
        _kind = kind;
        Rebuild();
    }

    /// <summary>Called after every sensor update.</summary>
    public void UpdateTelemetry()
    {
        if (!Visible || _computer() == null)
            return;

        if (UpdateCards() || !_readings.RefreshValues(Devices()))
        {
            Rebuild();
            return;
        }

        if (_kind == ComponentKind.Memory && !_details.IsEmpty)
            ShowModules();

        if (_kind == null && ShowHealth())
            Relayout();

        LoadToday();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
            Rebuild();
    }

    /// <summary>
    /// Window closed to the tray: nothing of the day stays in memory. Moving between pages keeps it, so the overview comes
    /// back complete instead of growing a moment later.
    /// </summary>
    public void ReleaseData()
    {
        _today = null;
        _sentence = default;
        _todayTime = default;
    }

    // ---- Content ----

    private void Rebuild()
    {
        if (!Visible || _computer() == null)
            return;

        _page.SuspendLayout();
        _grid.SuspendLayout();
        UpdateCards();

        foreach (BentoCardBase card in _cards.Values)
        {
            // Every drive has a page of its own.
            card.Clickable = _kind is null or ComponentKind.Storage;
            card.LinkText = _kind == null ? L("Ver tudo") : L("Ver saúde e valores SMART");
            card.Visible = _shown.Contains(card.Hardware);
        }

        _linkCard.Visible = _kind == ComponentKind.Gpu && _narrowLink != null;
        if (_linkCard.Visible)
            _linkCard.Set(_narrowLink.Value);

        ShowDetails();
        ShowAction();
        _readings.SetDevices(Devices(), _kind is { } kind && !kind.HasCards());
        ShowToday();
        _grid.Visible = _kind?.HasCards() != false;

        SortPage();
        _grid.ResumeLayout(true);
        _page.ResumeLayout(true);
        _host.PerformLayout();
        LoadToday();
    }

    private void SortPage()
    {
        _grid.SetOrder([.. _shown.Select(hw => _cards[hw]), _details, _dayCard]);
        _page.SetOrder(_health, _linkCard, _grid, _action, _readings);
    }

    private void Relayout()
    {
        SortPage();
        _grid.PerformLayout();
        _page.PerformLayout();
    }

    /// <summary>Reads the sensors into the cards on the page; true when a device showed up or went away.</summary>
    private bool UpdateCards()
    {
        IList<IHardware> all = _computer().Hardware;
        _next.Clear();
        IHardware memory = SensorLookup.PhysicalMemory(all);
        IHardware gpu = SensorLookup.PrimaryGpu(all);
        IHardware network = NetworkBentoCard.MainAdapter(all);
        _narrowLink = NarrowLink(gpu);
        foreach (IHardware hw in all)
        {
            ComponentKind kind = ComponentKinds.Of(hw.HardwareType);
            if (_kind != null && kind != _kind)
                continue;

            // The overview has one graphics card and one connection; their page has all the ones in use.
            bool shown = kind switch
            {
                ComponentKind.Memory => hw == memory,
                ComponentKind.Gpu => hw == gpu || _kind != null,
                ComponentKind.Network => hw == network || (_kind != null && NetworkBentoCard.Traffic(hw) > 0f),
                _ => kind.HasCards()
            };
            if (shown)
                _next.Add(hw);
        }

        _next.Sort((a, b) => Rank(a).CompareTo(Rank(b)));

        int Rank(IHardware hw) => ((int)ComponentKinds.Of(hw.HardwareType) * 1000) + (hw == gpu || hw == network ? 0 : 1 + all.IndexOf(hw));

        foreach (IHardware hw in _next)
        {
            if (!_cards.TryGetValue(hw, out BentoCardBase card))
                _cards[hw] = card = AddCard(ComponentKinds.Of(hw.HardwareType));

            if (card is GpuBentoCard gpuCard)
                gpuCard.NarrowLink = hw == gpu ? _narrowLink : null;

            card.UpdateSensors(hw, all);
        }

        if (_next.SequenceEqual(_shown))
            return false;

        (_shown, _next) = (_next, _shown);
        foreach (IHardware gone in _cards.Keys.Where(hw => !all.Contains(hw)).ToList())
        {
            _cards[gone].Dispose();
            _cards.Remove(gone);
        }

        return true;
    }

    // In a laptop the card cannot be moved and few lanes are how it was made.
    private PcieLink? NarrowLink(IHardware gpu)
    {
        if (!WarnNarrowLink || gpu is not GenericGpu { PcieLink: { IsNarrow: true } link })
            return null;

        return System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery) ? link : null;
    }

    private BentoCardBase AddCard(ComponentKind kind)
    {
        BentoCardBase card = kind switch
        {
            ComponentKind.Cpu => new CpuBentoCard(),
            ComponentKind.Gpu => new GpuBentoCard(),
            ComponentKind.Memory => new MemoryBentoCard(),
            ComponentKind.Motherboard => new SystemBentoCard(),
            ComponentKind.Storage => new StorageBentoCard(),
            _ => new NetworkBentoCard()
        };
        card.ApplyTheme(Theme.Current);
        card.Click += (_, _) =>
        {
            if (_kind == null)
                ComponentRequested?.Invoke(kind);
            else
                DriveRequested?.Invoke(card.Hardware.Identifier);
        };
        _grid.Controls.Add(card);
        return card;
    }

    // The devices with tables on the page: every one of the component, but only the connections in use. None on the overview.
    private List<IHardware> Devices()
    {
        _devices.Clear();
        foreach (IHardware hw in _computer().Hardware)
        {
            if (ComponentKinds.Of(hw.HardwareType) == _kind && (_kind != ComponentKind.Network || _shown.Contains(hw)))
                _devices.Add(hw);
        }

        return _devices;
    }

    // ---- What can be done about the component ----

    private void ShowAction()
    {
        _action.Visible = _kind is ComponentKind.Cpu or ComponentKind.Gpu or ComponentKind.Motherboard;
        if (!_action.Visible)
            return;

        if (_kind == ComponentKind.Motherboard)
        {
            _action.Set(FluentIcons.ForSensorType(SensorType.Fan), L("Controlar as ventoinhas"), L("Mais silêncio ou mais ar, conforme a temperatura"));
            return;
        }

        string profile = _profile(_kind.Value);
        _action.Set(FluentIcons.ForSensorType(SensorType.Control), _kind == ComponentKind.Cpu ? L("Ajustar o processador") : L("Ajustar a placa gráfica"),
            L("Mais silencioso ou mais rápido, com um teste antes de ficar") + (profile != null ? L($"  ·  Perfil atual: {profile}") : string.Empty));
    }

    // ---- Facts about the component ----

    private void ShowDetails()
    {
        _details.Visible = false;
        if (_kind == ComponentKind.Memory)
        {
            ShowModules();
            _details.Visible = !_details.IsEmpty;
        }
        else if (_kind == ComponentKind.Network && _shown.Count > 0)
        {
            IHardware adapter = _shown[0];
            int idle = _computer().Hardware.Count(hw => hw.HardwareType == HardwareType.Network) - _shown.Count;
            HistoryActions.OnPool(() => DetailsCard.Connection(adapter.Identifier), this, task =>
            {
                if (_kind != ComponentKind.Network || !task.IsCompletedSuccessfully)
                    return;

                if (idle > 0)
                    task.Result.Add((L("Outras ligações, sem tráfego"), idle.ToString()));
                _details.SetRows(L($"Ligação em uso: {adapter.Name}"), task.Result);
                _details.Visible = !_details.IsEmpty;
                Relayout();
            });
        }
    }

    private void ShowModules() => _details.SetRows(L("Módulos instalados"), DetailsCard.Modules(_computer().Hardware));

    // ---- The day so far (from the telemetry history) ----

    // Read again on the sensor cycle, never on a timer of its own.
    private void LoadToday()
    {
        if (DateTime.UtcNow - _todayTime < TodayInterval)
            return;

        _todayTime = DateTime.UtcNow;
        if (_history() is not { Enabled: true } history)
        {
            SetToday(null);
            return;
        }

        HistoryActions.Load(history, HistoryPeriod.Today, this, task =>
        {
            if (FindForm() is { Visible: true })
                SetToday(task.IsCompletedSuccessfully && !task.Result.IsEmpty ? task.Result : null);
        });
    }

    private void SetToday(HistoryAnalysis today)
    {
        _today = today;
        ShowToday();
        Relayout();
    }

    // The sentence at the top of the overview: the day so far, the drive in the worst condition or the link of the graphics
    // card. True when it comes or goes.
    private bool ShowHealth()
    {
        _worstDrive = null;
        _worstDrives = 0;
        foreach (IHardware hw in _shown)
        {
            if (_kind != null || _cards[hw] is not StorageBentoCard { Health.Level: >= DiskHealthLevel.Caution } card)
                continue;

            _worstDrives++;
            if (_worstDrive == null || card.Health.Level > _worstDrive.Health.Level)
                _worstDrive = card;
        }

        bool shown = _kind == null && (_today != null || _worstDrive != null || _narrowLink != null);
        (HistoryAnalysis, DiskHealthReport, int, PcieLink?) sentence = (_today, _worstDrive?.Health, _worstDrives, _narrowLink);
        if (shown && sentence != _sentence)
        {
            _sentence = sentence;
            _health.SetToday(_today, _worstDrive?.Health, _worstDrives, _narrowLink);
        }

        bool changed = shown != _healthShown;
        _health.Visible = _healthShown = shown;
        return changed;
    }

    // To what the sentence is about: the graphics card, one drive, all of them or the day.
    private void OpenHealth()
    {
        if (_health.ShowsLink)
            ComponentRequested?.Invoke(ComponentKind.Gpu);
        else if (!_health.ShowsDrive)
            StatisticsRequested?.Invoke(null);
        else if (_worstDrives > 1)
            ComponentRequested?.Invoke(ComponentKind.Storage);
        else
            DriveRequested?.Invoke(_worstDrive.Hardware.Identifier);
    }

    private void ShowToday()
    {
        ShowHealth();

        foreach (BentoCardBase card in _cards.Values)
        {
            card.Note = _kind != null ? string.Empty : card switch
            {
                CpuBentoCard => DayNote(HistoryChannel.CpuTemp),
                GpuBentoCard => DayNote(HistoryChannel.GpuTemp),
                MemoryBentoCard => DayNote(HistoryChannel.RamPercent),
                _ => string.Empty
            };
        }

        HistoryArea? area = _kind?.Area();
        _dayCard.Visible = _today != null && area != null;
        if (_dayCard.Visible)
        {
            _dayCard.Area = area.Value;
            string name = HistoryAreas.Title(area.Value).ToLowerFirst();

            // The history follows a single drive, so with more than one it says which.
            if (_kind == ComponentKind.Storage && _shown.Count > 1 && SensorLookup.HistoryDrive(_shown) is { } drive)
                name = drive.Name;
            _dayCard.Text = L($"Hoje: {name}");
            _dayCard.SetData(_today);
        }
    }

    private string DayNote(HistoryChannel channel) => _today?.Channels[(int)channel] is { HasData: true } day
        ? L($"Hoje: média {ChartData.Format(channel, day.Avg)}, máximo {ChartData.Format(channel, day.Max)}")
        : string.Empty;

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        _host.ApplyTheme(theme);
    }
}
