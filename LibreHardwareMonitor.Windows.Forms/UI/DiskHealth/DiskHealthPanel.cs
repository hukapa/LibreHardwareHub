// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using StorageDeviceLhm = LibreHardwareMonitor.Hardware.Storage.StorageDevice;

namespace LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;

/// <summary>
/// Page of one drive: its key figures, the reasons behind the verdict and every S.M.A.R.T. value, explained. Read-only: it
/// interprets the data the background poller already collects, so it costs nothing while hidden and never issues commands to
/// the drive itself. Built on first use.
/// </summary>
public sealed class DiskHealthPanel : Panel, IThemedControl
{
    private const int ColumnLogical = 400;
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);

    private readonly Func<IEnumerable<IHardware>> _hardware;
    private readonly DiskHealthCard _summary = new();
    private readonly ToolbarRow _toolbar = new();
    private readonly GroupHeader _title = new() { Tag = PageMetrics.Fill };
    private readonly FluentButton _copy;
    private readonly DiskSmartCard[] _groups;
    private readonly WrapGrid _grid;
    private readonly GroupHeader _footnote;
    private readonly StackPanel _page;
    private readonly ScrollHost _host;
    private Identifier _drive;
    private DiskHealthReport _report;
    private DateTime _lastRefresh;

    public DiskHealthPanel(Func<IEnumerable<IHardware>> hardware)
    {
        _hardware = hardware;
        DoubleBuffered = true;

        _copy = PageMetrics.FitButton(new FluentButton { Text = L("Copiar diagnóstico"), Tag = PageMetrics.AlignRight });
        _copy.Click += (_, _) => Copy();
        _toolbar.Controls.Add(_title);
        _toolbar.Controls.Add(_copy);

        // In the order of SmartGroup.
        _groups = new[] { new DiskSmartCard(L("Saúde"), judged: true), new DiskSmartCard(L("Uso e desgaste"), judged: false), new DiskSmartCard(L("Outros contadores"), judged: false) };
        _grid = new WrapGrid { MinColumnWidth = ColumnLogical, BalanceRows = true };
        _grid.Controls.AddRange(_groups);
        _footnote = new GroupHeader();

        _page = new StackPanel { Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, LogicalToDeviceUnits(8)) };
        _page.Controls.AddRange(new Control[] { _summary, _toolbar, _grid, _footnote });
        _host = new ScrollHost(_page) { Dock = DockStyle.Fill };
        Controls.Add(_host);
        ApplyTheme(Theme.Current);
    }

    /// <summary>Shows a drive from the top of the page.</summary>
    public void Open(Identifier drive)
    {
        _drive = drive;
        _report = null;
        _host.Position = 0;
        foreach (DiskSmartCard group in _groups)
            group.CloseDetail();

        Evaluate();
    }

    /// <summary>Called after every sensor update.</summary>
    public void UpdateTelemetry()
    {
        if (Visible && DateTime.UtcNow - _lastRefresh >= RefreshInterval)
            Evaluate();
    }

    private void Evaluate()
    {
        _lastRefresh = DateTime.UtcNow;
        StorageDeviceLhm device = Device();
        if (device == null)
            Show(DiskHealthReport.Disconnected(_report), false);
        else if (DiskHealthEvaluator.TryEvaluate(device, out DiskHealthReport report))
            Show(report, true);
        else if (_report == null)
            Show(DiskHealthReport.Unreadable(device.Name), true);
    }

    private StorageDeviceLhm Device() => _hardware().OfType<StorageDeviceLhm>().FirstOrDefault(d => d.Identifier == _drive);

    private void Show(DiskHealthReport report, bool connected)
    {
        _report = report;
        _summary.SetReport(report);

        bool known = report.Smart != null;
        _grid.Visible = _footnote.Visible = known;
        _toolbar.Visible = connected;
        _title.Text = known ? L("Valores SMART") : L("Sem valores SMART");
        _title.Detail = known ? L("clique num valor para saber o que significa") : L("o diagnóstico diz o que o disco respondeu a cada pedido");
        _copy.Text = known ? L("Copiar valores") : L("Copiar diagnóstico");
        if (!known)
        {
            _page.SetOrder(_summary, _toolbar, _grid, _footnote);
            return;
        }

        _footnote.Detail = report.Smart.Note;
        for (int i = 0; i < _groups.Length; i++)
        {
            // Whatever is wrong is listed first and with the health, wherever it would normally be.
            List<DiskSmartRow> rows = report.Smart.Rows
                .Where(r => (int)(r.Flag != null ? SmartGroup.Health : r.Topic.Group) == i)
                .OrderBy(r => r.Flag switch { DiskFindingSeverity.Bad => 0, DiskFindingSeverity.Caution => 1, _ => 2 })
                .ToList();
            _groups[i].SetRows(rows);
            _groups[i].Visible = rows.Count > 0;
        }

        // Windows moves a control to the end when it first becomes visible.
        _page.SetOrder(_summary, _toolbar, _grid, _footnote);
        _grid.SetOrder(_groups);
        PageMetrics.RelayoutPage(_groups[0]);
    }

    // The whole technical table, for a forum or for the support of the brand; without one, what the drive answered.
    private void Copy()
    {
        string text = _report.Smart?.ToText(_report) ?? Device()?.GetReport();
        if (text == null)
            return;

        try
        {
            Clipboard.SetText(text);
            _copy.Text = L("Copiado");
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Clipboard held by another application; the user can try again.
        }
    }

    public void ApplyTheme(Theme theme)
    {
        BackColor = theme.BackgroundColor;
        _host.ApplyTheme(theme);
    }
}
