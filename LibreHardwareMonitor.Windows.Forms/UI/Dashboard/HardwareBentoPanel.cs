// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>
/// Visual page of the hardware. The overview shows how the day went and one card of fixed size per component; the page of a
/// component shows the cards of its devices and its day, or a table per kind of sensor for whoever asks for everything.
/// </summary>
public sealed class HardwareBentoPanel : Panel, IThemedControl
{
    private const int CardColumnLogical = 340;
    private const int TableColumnLogical = 440;

    // A device with few sensors gets a single table instead of one per kind of sensor.
    private const int SingleTableSensors = 10;
    private static readonly TimeSpan TodayInterval = TimeSpan.FromMinutes(5);

    // Order of the tables of a device; anything else goes last.
    private static readonly SensorType[] GroupOrder =
    {
        SensorType.Temperature, SensorType.Load, SensorType.Clock, SensorType.Frequency, SensorType.Power, SensorType.Energy, SensorType.Fan, SensorType.Flow,
        SensorType.Control, SensorType.Voltage, SensorType.Current, SensorType.Throughput, SensorType.Data, SensorType.Level
    };

    private readonly Func<IComputer> _computer;
    private readonly Func<TelemetryHistoryService> _history;
    private readonly Dictionary<IHardware, BentoCardBase> _cards = new();
    private readonly List<SensorGroupCard> _groups = new();
    private readonly List<ISensor> _sensors = new();

    // Devices with a card on the page, in the order they are shown, and the same list being built for the next update.
    private List<IHardware> _shown = new();
    private List<IHardware> _next = new();

    private readonly HealthHeader _health;
    private readonly StatisticsCard _dayCard;
    private readonly DetailsCard _details;
    private readonly WrapGrid _grid;
    private readonly StackPanel _page;
    private readonly ScrollHost _host;

    private ComponentKind? _kind;
    private bool _tables;
    private HistoryAnalysis _today;
    private DateTime _todayTime;
    private int _readableSensors;

    public HardwareBentoPanel(Func<IComputer> computer, Func<TelemetryHistoryService> history)
    {
        _computer = computer;
        _history = history;
        DoubleBuffered = true;
        Dock = DockStyle.Fill;

        _health = new HealthHeader { Visible = false, Cursor = Cursors.Hand };
        _health.Click += (_, _) => StatisticsRequested?.Invoke(null);
        _details = new DetailsCard { Visible = false };
        _dayCard = new StatisticsCard(HistoryArea.Cpu) { Visible = false };
        _dayCard.Click += (_, _) => StatisticsRequested?.Invoke(_dayCard.Area);

        _grid = new WrapGrid { Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(8)) };
        _grid.Controls.Add(_details);
        _grid.Controls.Add(_dayCard);

        _page = new StackPanel { Dock = DockStyle.Top };
        _page.Controls.AddRange(new Control[] { _health, _grid });
        _host = new ScrollHost(_page) { Dock = DockStyle.Fill };
        Controls.Add(_host);
    }

    /// <summary>Raised when a card of the overview is opened.</summary>
    public event Action<ComponentKind> ComponentRequested;

    /// <summary>Raised when the user leaves the page of a component with the keyboard.</summary>
    public event EventHandler BackRequested;

    /// <summary>Raised when the day is opened: the area to detail, or null for all of them.</summary>
    public event Action<HistoryArea?> StatisticsRequested;

    /// <summary>Shows the overview (null) or the page of a component: its cards or, with <paramref name="tables" />, every sensor.</summary>
    public void Open(ComponentKind? kind, bool tables)
    {
        _kind = kind;
        _tables = kind is ComponentKind component && (tables || !component.HasCards());
        Rebuild();
        _host.ScrollIntoView(0, 0);
    }

    /// <summary>Called after every sensor update.</summary>
    public void UpdateTelemetry()
    {
        if (!Visible || _computer() == null)
            return;

        if (UpdateCards() || CountReadable() != _readableSensors)
        {
            Rebuild();
            return;
        }

        foreach (SensorGroupCard group in _groups)
            group.Invalidate();

        if (_kind == ComponentKind.Memory && !_details.IsEmpty)
            ShowModules();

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
        _todayTime = default;
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_kind != null && keyData is Keys.Escape or (Keys.Alt | Keys.Left))
        {
            BackRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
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
            card.Clickable = _kind == null;
            card.Visible = _shown.Contains(card.Hardware);
        }

        for (int i = 0; i < _shown.Count; i++)
            _grid.Controls.SetChildIndex(_cards[_shown[i]], i);

        _grid.MinColumnWidth = _tables ? TableColumnLogical : CardColumnLogical;
        _grid.BalanceRows = !_tables;
        RebuildGroups();
        ShowDetails();
        ShowToday();

        _grid.ResumeLayout(true);
        _page.ResumeLayout(true);
        _host.PerformLayout();
        LoadToday();
    }

    private void Relayout()
    {
        _grid.PerformLayout();
        _page.PerformLayout();
    }

    /// <summary>Reads the sensors into the cards on the page; true when a device showed up or went away.</summary>
    private bool UpdateCards()
    {
        IList<IHardware> all = _computer().Hardware;
        _next.Clear();
        if (!_tables)
        {
            IHardware memory = SensorLookup.PhysicalMemory(all);
            IHardware gpu = SensorLookup.PrimaryGpu(all);
            IHardware network = NetworkBentoCard.MainAdapter(all);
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
        }

        foreach (IHardware hw in _next)
        {
            if (!_cards.TryGetValue(hw, out BentoCardBase card))
                _cards[hw] = card = AddCard(ComponentKinds.Of(hw.HardwareType));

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
        card.Click += (_, _) => ComponentRequested?.Invoke(kind);
        _grid.Controls.Add(card);
        return card;
    }

    private IEnumerable<IHardware> TableDevices() =>
        _tables ? _computer().Hardware.Where(hw => ComponentKinds.Of(hw.HardwareType) == _kind) : Enumerable.Empty<IHardware>();

    private int CountReadable() => TableDevices().Sum(hw => ReadableSensors(hw).Count);

    private List<ISensor> ReadableSensors(IHardware device)
    {
        _sensors.Clear();
        SensorLookup.Collect(device, _sensors);
        _sensors.RemoveAll(static s => !s.Value.HasValue);
        return _sensors;
    }

    // One table per kind of sensor that has a reading. Sensors may show up a few cycles after the device.
    private void RebuildGroups()
    {
        foreach (SensorGroupCard group in _groups)
            group.Dispose();

        _groups.Clear();
        _readableSensors = 0;
        List<IHardware> devices = TableDevices().ToList();
        foreach (IHardware device in devices)
        {
            List<ISensor> sensors = ReadableSensors(device);
            _readableSensors += sensors.Count;
            if (sensors.Count is > 0 and <= SingleTableSensors)
            {
                AddGroup(DeviceName(device), string.Empty, sensors.ToList());
                continue;
            }

            foreach (IGrouping<string, ISensor> kind in sensors.OrderBy(s => (uint)Array.IndexOf(GroupOrder, s.SensorType)).GroupBy(s => SensorLookup.GroupName(s.SensorType)))
                AddGroup(kind.Key, devices.Count > 1 ? device.Name : string.Empty, kind.ToList());
        }

        // The two devices Windows keeps for the memory come with English names.
        static string DeviceName(IHardware device) => device.HardwareType != HardwareType.Memory ? device.Name
            : SensorLookup.IsVirtualMemory(device) ? L("Memória virtual") : device.Name.StartsWith("Total", StringComparison.Ordinal) ? L("Memória RAM") : device.Name;

        void AddGroup(string title, string device, List<ISensor> sensors)
        {
            SensorGroupCard group = new(title, device, sensors);
            _groups.Add(group);
            _grid.Controls.Add(group);
        }
    }

    // ---- Facts about the component ----

    private void ShowDetails()
    {
        _details.Visible = false;
        if (_tables)
            return;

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

    private void ShowToday()
    {
        _health.Visible = _today != null && _kind == null;
        if (_health.Visible)
            _health.SetToday(_today);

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

        HistoryArea? area = _tables ? null : _kind?.Area();
        _dayCard.Visible = _today != null && area != null;
        if (_dayCard.Visible)
        {
            _dayCard.Area = area.Value;
            _dayCard.Text = L($"Hoje: {HistoryAreas.Title(area.Value).ToLowerFirst()}");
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
