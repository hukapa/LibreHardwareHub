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
/// device shows its card, its day and a table per kind of sensor with the current value, the minimum and the maximum.
/// </summary>
public sealed class HardwareBentoPanel : Panel, IThemedControl
{
    private const int OverviewColumnLogical = 340;
    private const int DeviceColumnLogical = 440;
    private static readonly TimeSpan TodayInterval = TimeSpan.FromMinutes(5);

    // Order of the tables on a device page; anything else goes last.
    private static readonly SensorType[] GroupOrder =
    {
        SensorType.Temperature, SensorType.Load, SensorType.Clock, SensorType.Frequency, SensorType.Power, SensorType.Energy, SensorType.Fan, SensorType.Flow,
        SensorType.Control, SensorType.Voltage, SensorType.Current, SensorType.Throughput, SensorType.Data, SensorType.Level
    };

    private readonly Func<TelemetryHistoryService> _history;
    private readonly CpuBentoCard _cpuCard;
    private readonly GpuBentoCard _gpuCard;
    private readonly MemoryBentoCard _memoryCard;
    private readonly SystemBentoCard _systemCard;
    private readonly NetworkBentoCard _networkCard;
    private readonly List<StorageBentoCard> _storageCards = new();
    private readonly List<SensorGroupCard> _groups = new();
    private readonly List<ISensor> _sensors = new();

    private readonly ToolbarRow _navigation;
    private readonly FluentButton _back;
    private readonly GroupHeader _deviceTitle;
    private readonly HealthHeader _health;
    private readonly StatisticsCard _dayCard;
    private readonly WrapGrid _grid;
    private readonly StackPanel _page;
    private readonly ScrollHost _host;

    private IHardware _scope;
    private Computer _computer;
    private HistoryAnalysis _today;
    private DateTime _todayTime;
    private int _readableSensors;
    private int _cardsWithDevice;
    private string _filter = string.Empty;

    public HardwareBentoPanel(Func<TelemetryHistoryService> history)
    {
        _history = history;
        DoubleBuffered = true;
        Dock = DockStyle.Fill;

        _back = PageMetrics.FitButton(new FluentButton { Text = L("Voltar") });
        _back.Click += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
        _deviceTitle = new GroupHeader { Tag = PageMetrics.Fill, Detail = L("mínimos e máximos desde que a aplicação abriu") };
        _navigation = new ToolbarRow { Visible = false };
        _navigation.Controls.Add(_back);
        _navigation.Controls.Add(_deviceTitle);

        _health = new HealthHeader { Visible = false, Cursor = Cursors.Hand };
        _health.Click += (_, _) => StatisticsRequested?.Invoke(null);
        _dayCard = new StatisticsCard(HistoryArea.Cpu) { Visible = false };
        _dayCard.Click += (_, _) => StatisticsRequested?.Invoke(_dayCard.Area);

        _grid = new WrapGrid { Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(16)) };
        _cpuCard = AddCard(new CpuBentoCard());
        _gpuCard = AddCard(new GpuBentoCard());
        _memoryCard = AddCard(new MemoryBentoCard());
        _systemCard = AddCard(new SystemBentoCard());
        _networkCard = AddCard(new NetworkBentoCard());
        _grid.Controls.Add(_dayCard);

        _page = new StackPanel { Dock = DockStyle.Top };
        _page.Controls.AddRange(new Control[] { _navigation, _health, _grid });
        _host = new ScrollHost(_page) { Dock = DockStyle.Fill };
        Controls.Add(_host);
    }

    /// <summary>Raised when a card of the overview is opened.</summary>
    public event EventHandler<IHardware> HardwareSelected;

    /// <summary>Raised when the user leaves the page of a device.</summary>
    public event EventHandler BackRequested;

    /// <summary>Raised when the day is opened: the area to detail, or null for all of them.</summary>
    public event Action<HistoryArea?> StatisticsRequested;

    private T AddCard<T>(T card) where T : BentoCardBase
    {
        card.Click += (_, _) =>
        {
            if (card.Hardware == null)
                return;

            HardwareSelected?.Invoke(this, card.Hardware);
            _back.Focus();
        };
        _grid.Controls.Add(card);
        return card;
    }

    /// <summary>Shows the overview (null) or the page of one device.</summary>
    public void SetScope(HardwareNode scope)
    {
        _scope = scope?.Hardware;
        Rebuild();
        _host.ScrollIntoView(0, 0);
    }

    /// <summary>Filters the cards of the overview, or the sensors of a device page.</summary>
    public void ApplyFilter(string query)
    {
        _filter = query?.Trim() ?? string.Empty;
        Rebuild();
    }

    /// <summary>Called after every sensor update.</summary>
    public void UpdateTelemetry(Computer computer)
    {
        _computer = computer ?? _computer;
        if (!Visible || _computer == null)
            return;

        if (UpdateCards() || CountReadable() != _readableSensors)
        {
            Rebuild();
        }
        else
        {
            foreach (SensorGroupCard group in _groups)
                group.Invalidate();
        }

        // The day is read again on this same cycle, never on a timer of its own.
        if (DateTime.UtcNow - _todayTime >= TodayInterval)
            LoadToday();
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible)
        {
            Rebuild();
        }
        else
        {
            _today = null;
            _todayTime = default;
        }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_scope != null && keyData is Keys.Escape or (Keys.Alt | Keys.Left))
        {
            BackRequested?.Invoke(this, EventArgs.Empty);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---- Content ----

    private void Rebuild()
    {
        if (!Visible || _computer == null)
            return;

        _page.SuspendLayout();
        _grid.SuspendLayout();
        UpdateCards();

        BentoCardBase device = _scope == null ? null : CardOf(_scope);
        ShowCard(_cpuCard, "cpu processador intel amd ryzen core");
        ShowCard(_gpuCard, "gpu placa grafica nvidia geforce rtx gtx radeon video vram");
        ShowCard(_memoryCard, "ram memoria memory dimm ddr4 ddr5 swap");
        ShowCard(_systemCard, "motherboard placa mae fan ventilacao superio vcore");
        ShowCard(_networkCard, "rede network ethernet wifi internet download upload");
        foreach (StorageBentoCard card in _storageCards)
            ShowCard(card, "disco storage ssd nvme hdd smart");

        _navigation.Visible = _scope != null;
        _deviceTitle.Text = _scope?.Name ?? string.Empty;
        _grid.MinColumnWidth = _scope == null ? OverviewColumnLogical : DeviceColumnLogical;
        _grid.BalanceRows = _scope == null;
        RebuildGroups();
        ShowToday();

        _grid.ResumeLayout(true);
        _page.ResumeLayout(true);
        _host.PerformLayout();

        void ShowCard(BentoCardBase card, string keywords)
        {
            card.Clickable = _scope == null;
            card.Visible = card.Hardware != null && (_scope == null ? Matches(card.Title) || Matches(card.Model) || Matches(keywords) : card == device);
        }
    }

    private bool Matches(string text) => _filter.Length == 0 || text.Contains(_filter, StringComparison.OrdinalIgnoreCase);

    private BentoCardBase CardOf(IHardware hardware) => hardware.HardwareType switch
    {
        HardwareType.Cpu => _cpuCard,
        HardwareType.Motherboard => _systemCard,
        HardwareType.Network => _networkCard,
        HardwareType.Memory => hardware == _memoryCard.Hardware ? _memoryCard : null,
        HardwareType.Storage => _storageCards.Find(c => c.Hardware == hardware),
        _ => SensorLookup.IsGpu(hardware.HardwareType) ? _gpuCard : null
    };

    /// <summary>Reads the sensors into the cards; true when a component showed up or went away.</summary>
    private bool UpdateCards()
    {
        IList<IHardware> hardware = _computer.Hardware;
        _cpuCard.UpdateSensors(_scope is { HardwareType: HardwareType.Cpu } ? _scope : SensorLookup.First(hardware, HardwareType.Cpu));
        _gpuCard.UpdateSensors(_scope != null && SensorLookup.IsGpu(_scope.HardwareType) ? _scope : SensorLookup.PrimaryGpu(hardware));
        _memoryCard.UpdateSensors(hardware);
        _systemCard.UpdateSensors(SensorLookup.First(hardware, HardwareType.Motherboard));
        _networkCard.UpdateSensors(_scope is { HardwareType: HardwareType.Network } ? _scope : NetworkBentoCard.MainAdapter(hardware));

        int drives = 0;
        foreach (IHardware hw in hardware)
        {
            if (hw.HardwareType != HardwareType.Storage)
                continue;

            if (drives == _storageCards.Count)
            {
                StorageBentoCard card = AddCard(new StorageBentoCard());
                card.ApplyTheme(Theme.Current);
                _storageCards.Add(card);
                _grid.Controls.SetChildIndex(_networkCard, _grid.Controls.Count - 1);
                _grid.Controls.SetChildIndex(_dayCard, _grid.Controls.Count - 1);
            }

            _storageCards[drives++].UpdateSensors(hw);
        }

        for (int i = drives; i < _storageCards.Count; i++)
            _storageCards[i].UpdateSensors(null);

        int withDevice = 0;
        foreach (Control c in _grid.Controls)
        {
            if (c is BentoCardBase { Hardware: not null })
                withDevice++;
        }

        bool changed = withDevice != _cardsWithDevice;
        _cardsWithDevice = withDevice;
        return changed;
    }

    private int CountReadable()
    {
        _sensors.Clear();
        SensorLookup.Collect(_scope, _sensors);
        _sensors.RemoveAll(s => !s.Value.HasValue);
        return _sensors.Count;
    }

    // One table per kind of sensor that has a reading. Sensors may show up a few cycles after the device.
    private void RebuildGroups()
    {
        foreach (SensorGroupCard group in _groups)
        {
            _grid.Controls.Remove(group);
            group.Dispose();
        }

        _groups.Clear();
        _readableSensors = CountReadable();
        foreach (IGrouping<string, ISensor> kind in _sensors.Where(s => Matches(s.Name)).OrderBy(s => (uint)Array.IndexOf(GroupOrder, s.SensorType)).GroupBy(s => SensorLookup.GroupName(s.SensorType)))
        {
            SensorGroupCard group = new(kind.Key, kind.ToList());
            _groups.Add(group);
            _grid.Controls.Add(group);
        }
    }

    // ---- The day so far (from the telemetry history) ----

    private void LoadToday()
    {
        _todayTime = DateTime.UtcNow;
        if (_history() is not { Enabled: true } history)
        {
            SetToday(null);
            return;
        }

        HistoryActions.Load(history, HistoryPeriod.Today, this, task =>
        {
            if (Visible)
                SetToday(task.IsCompletedSuccessfully && !task.Result.IsEmpty ? task.Result : null);
        });
    }

    private void SetToday(HistoryAnalysis today)
    {
        _today = today;
        ShowToday();
        _grid.PerformLayout();
        _page.PerformLayout();
    }

    private void ShowToday()
    {
        _health.Visible = _today != null && _scope == null && _filter.Length == 0;
        if (_health.Visible)
            _health.SetToday(_today);

        _cpuCard.Note = DayNote(HistoryChannel.CpuTemp);
        _gpuCard.Note = DayNote(HistoryChannel.GpuTemp);
        _memoryCard.Note = DayNote(HistoryChannel.RamPercent);

        HistoryArea? area = _scope == null ? null : AreaOf(_scope);
        _dayCard.Visible = _today != null && area != null && _filter.Length == 0;
        if (_dayCard.Visible)
        {
            _dayCard.Area = area.Value;
            _dayCard.Text = L($"Hoje: {HistoryAreas.Title(area.Value).ToLowerFirst()}");
            _dayCard.SetData(_today);
        }
    }

    private string DayNote(HistoryChannel channel)
    {
        if (_scope != null || _today?.Channels[(int)channel] is not { HasData: true } day)
            return string.Empty;

        return L($"Hoje: média {ChartData.Format(channel, day.Avg)}, máximo {ChartData.Format(channel, day.Max)}");
    }

    private HistoryArea? AreaOf(IHardware hardware) => hardware.HardwareType switch
    {
        HardwareType.Cpu => HistoryArea.Cpu,
        HardwareType.Motherboard => HistoryArea.Fans,
        HardwareType.Storage => HistoryArea.Disk,
        HardwareType.Memory => hardware == _memoryCard.Hardware ? HistoryArea.Memory : null,
        _ => SensorLookup.IsGpu(hardware.HardwareType) ? HistoryArea.Gpu : null
    };

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        _host.ApplyTheme(theme);
    }
}
