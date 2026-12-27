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
/// Health of the drives, on their page. Read-only: it interprets the S.M.A.R.T. data the background poller already
/// collects, so it costs nothing while hidden and never issues commands to the drives itself.
/// </summary>
public sealed class DiskHealthPanel : StackPanel
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(5);

    private readonly Func<IEnumerable<IHardware>> _hardware;
    private readonly ToolbarRow _toolbar;
    private readonly GroupHeader _header;
    private readonly FluentBadge _overallBadge;
    private readonly StackPanel _cards;
    private readonly FluentSectionCard _emptyCard;
    private readonly Label _emptyLabel;
    private readonly Label _footnote;
    private readonly Dictionary<string, DiskHealthCard> _cardsById = new();
    private DateTime _lastRefresh = DateTime.MinValue;

    public DiskHealthPanel(Func<IEnumerable<IHardware>> hardware)
    {
        _hardware = hardware;

        _toolbar = new ToolbarRow();
        _header = new GroupHeader { Tag = PageMetrics.Fill, Text = L("Saúde dos discos") };
        _overallBadge = new FluentBadge { Height = LogicalToDeviceUnits(24), Tag = PageMetrics.AlignRight, Visible = false };
        _toolbar.Controls.Add(_header);
        _toolbar.Controls.Add(_overallBadge);

        _cards = new StackPanel { Dock = DockStyle.Top };

        _emptyCard = new FluentSectionCard { Title = L("Sem discos para mostrar"), AutoHeight = true, Visible = false };
        _emptyLabel = new Label { Dock = DockStyle.Top, AutoSize = false, Height = (FluentStyle.UiFont.Height * 2) + 8, Font = FluentStyle.UiFont };
        _emptyCard.Controls.Add(_emptyLabel);

        _footnote = new Label
        {
            AutoSize = false,
            Height = FluentStyle.UiFontSmall.Height + 4,
            Font = FluentStyle.UiFontSmall,
            AutoEllipsis = true,
            Text = L("Leitura dos dados SMART que o próprio disco guarda. Não faz testes nem escreve no disco, e não acorda discos em repouso.")
        };

        Controls.AddRange(new Control[] { _toolbar, _emptyCard, _cards, _footnote });
        ApplyTheme(Theme.Current);
    }

    /// <summary>Re-evaluates the drives; throttled unless <paramref name="force" /> is set (page just opened).</summary>
    public void UpdateTelemetry(bool force = false)
    {
        if (!Visible && !force)
            return;

        DateTime now = DateTime.UtcNow;
        if (!force && now - _lastRefresh < RefreshInterval)
            return;

        _lastRefresh = now;

        List<(string Id, DiskHealthReport Report)> reports = new();
        TimeSpan uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
        foreach (StorageDeviceLhm device in (_hardware?.Invoke() ?? Enumerable.Empty<IHardware>()).OfType<StorageDeviceLhm>())
        {
            try
            {
                reports.Add((device.Identifier.ToString(), DiskHealthEvaluator.Evaluate(device.Storage, device.BytesWrittenSinceBoot, uptime)));
            }
            catch (Exception)
            {
                // A drive that disappears or changes mid-read is simply shown again on the next refresh.
            }
        }

        // Same order as Disk Management: Disco 0, 1, 2…
        reports.Sort((a, b) => (a.Report.DiskNumber ?? uint.MaxValue).CompareTo(b.Report.DiskNumber ?? uint.MaxValue));
        ApplyReports(reports);
    }

    private void ApplyReports(List<(string Id, DiskHealthReport Report)> reports)
    {
        SuspendLayout();
        _cards.SuspendLayout();

        HashSet<string> seen = new();
        for (int i = 0; i < reports.Count; i++)
        {
            (string id, DiskHealthReport report) = reports[i];
            seen.Add(id);
            if (!_cardsById.TryGetValue(id, out DiskHealthCard card))
            {
                card = new DiskHealthCard();
                card.ApplyTheme(Theme.Current);
                _cardsById[id] = card;
                _cards.Controls.Add(card);
            }

            _cards.Controls.SetChildIndex(card, i);
            card.SetReport(report);
        }

        foreach (string stale in _cardsById.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            _cards.Controls.Remove(_cardsById[stale]);
            _cardsById[stale].Dispose();
            _cardsById.Remove(stale);
        }

        UpdateSummary(reports.Select(r => r.Report).ToList());

        _cards.ResumeLayout(true);
        ResumeLayout(true);
    }

    private void UpdateSummary(List<DiskHealthReport> reports)
    {
        bool empty = reports.Count == 0;
        _emptyCard.Visible = empty;
        _cards.Visible = !empty;

        if (empty)
        {
            _overallBadge.Visible = false;
            _header.Detail = L("Nenhum disco encontrado");
            _emptyLabel.Text = L("Confirme que a leitura de discos está ativa (Ficheiro > Hardware > Armazenamento) e que a aplicação corre como administrador.");
            return;
        }

        int bad = reports.Count(r => r.Level == DiskHealthLevel.Bad);
        int caution = reports.Count(r => r.Level == DiskHealthLevel.Caution);
        int unknown = reports.Count(r => r.Level == DiskHealthLevel.Unknown);

        // With a single drive the badge of its card already says it, except when there is something to do.
        _overallBadge.Visible = reports.Count > 1 || bad > 0;
        string count = reports.Count == 1 ? L("1 disco") : L($"{reports.Count} discos");

        if (bad > 0)
        {
            _header.Detail = L($"{count} · {Plural(bad, L("precisa"), L("precisam"))} de atenção imediata");
            _overallBadge.SetBadge(L("Faça cópia de segurança"), BadgeStyle.Danger);
        }
        else if (caution > 0)
        {
            _header.Detail = L($"{count} · {caution} a vigiar");
            _overallBadge.SetBadge(L("A vigiar"), BadgeStyle.Warning);
        }
        else if (unknown == reports.Count)
        {
            _header.Detail = L($"{count} · sem dados SMART disponíveis");
            _overallBadge.SetBadge(L("Sem dados"), BadgeStyle.Neutral);
        }
        else
        {
            _header.Detail = unknown > 0
                ? L($"{count} · os restantes estão em bom estado ({unknown} sem dados SMART)")
                : L($"{count} · todos em bom estado");
            _overallBadge.SetBadge(L("Tudo bem"), BadgeStyle.Success);
        }
    }

    private static string Plural(int n, string one, string many) => n == 1 ? $"1 {one}" : $"{n} {many}";

    public override void ApplyTheme(Theme theme)
    {
        base.ApplyTheme(theme);
        _emptyLabel.ForeColor = theme.MutedForegroundColor;
        _emptyLabel.BackColor = theme.SurfaceColor;
        _footnote.ForeColor = theme.MutedForegroundColor;
        _footnote.BackColor = theme.BackgroundColor;
    }
}
