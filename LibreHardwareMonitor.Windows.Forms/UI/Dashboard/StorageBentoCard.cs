// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;
using StorageDeviceLhm = LibreHardwareMonitor.Hardware.Storage.StorageDevice;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Drive card: used space, temperature, SMART verdict, remaining life and read/write rates.</summary>
public sealed class StorageBentoCard : BentoCardBase
{
    private static readonly TimeSpan HealthInterval = TimeSpan.FromSeconds(5);
    private DiskHealthReport _health;
    private DateTime _healthTime;

    public StorageBentoCard() : base(L("Disco"), HardwareType.Storage)
    {
    }

    public void UpdateSensors(IHardware storage)
    {
        // Cards are reused by position; a different drive must not inherit the cached verdict.
        if (!ReferenceEquals(Hardware, storage))
            _health = null;

        if (!BeginUpdate(storage))
            return;

        UpdateHealth(storage);
        float? temperature = SensorLookup.FindOrFirst(storage, SensorType.Temperature)?.Value;
        SetFigures(Percent(L("Espaço ocupado"), SensorLookup.Find(storage, SensorType.Load, "Used Space")?.Value, 85f, 95f), Temperature(temperature, 55f, 70f));

        float? freeGb = UnitManager.BytesToGigaBytes(SensorLookup.Find(storage, SensorType.Data, "Free")?.Value);
        float? totalGb = UnitManager.BytesToGigaBytes(SensorLookup.Find(storage, SensorType.Data, "Total")?.Value);
        AddRow(L("Espaço livre"), freeGb is float free && totalGb is float total ? L($"{free:F0} de {total:F0} GB") : null);

        float? life = _health?.LifePercent ?? SensorLookup.Find(storage, SensorType.Level, "Remaining", "Life", "Health")?.Value;
        AddRow(_health is { IsHdd: true } ? L("Saúde (estimada)") : L("Vida restante"), life?.ToString("0 '%'"));
        AddRow(L("Leitura e escrita"), Rates(storage));

        if (_health == null)
            SetBadge(temperature, 55f, 70f);
        else
            ShowVerdict();
    }

    private static string Rates(IHardware storage) =>
        SensorLookup.Find(storage, SensorType.Throughput, "Read")?.Value is float read && SensorLookup.Find(storage, SensorType.Throughput, "Write")?.Value is float write
            ? $"{SensorLookup.FormatThroughput(read)}  ·  {SensorLookup.FormatThroughput(write)}"
            : null;

    // Same verdict as the "Saúde dos discos" page; evaluated again at most every few seconds.
    private void UpdateHealth(IHardware storage)
    {
        DateTime now = DateTime.UtcNow;
        if (storage is not StorageDeviceLhm device || (_health != null && now - _healthTime < HealthInterval))
            return;

        try
        {
            _health = DiskHealthEvaluator.Evaluate(device.Storage, device.BytesWrittenSinceBoot, TimeSpan.FromMilliseconds(Environment.TickCount64));
            _healthTime = now;
        }
        catch (Exception)
        {
            // Keep the previous verdict if the drive changes mid-read.
        }
    }

    // The badge and, on the last line, the most serious reason behind it (the full list is on the "Saúde dos discos" page).
    private void ShowVerdict()
    {
        Theme theme = Theme.Current;
        switch (_health.Level)
        {
            case DiskHealthLevel.Good:
                SetBadge(L("Bom"), theme.StateCoolColor);
                break;
            case DiskHealthLevel.Caution:
                SetBadge(L("Atenção"), theme.StateWarmColor);
                break;
            case DiskHealthLevel.Bad:
                SetBadge(L("Mau"), theme.StateHotColor);
                break;
            default:
                SetBadge(L("Sem dados SMART"), theme.MutedForegroundColor);
                return;
        }

        DiskFinding? top = null;
        foreach (DiskFinding f in _health.Findings)
        {
            if (f.Severity != DiskFindingSeverity.Info && (top == null || f.Severity > top.Value.Severity))
                top = f;
        }

        if (top is DiskFinding finding)
            AddRow(L("A rever"), finding.Text, finding.Severity == DiskFindingSeverity.Bad ? theme.StateHotColor : theme.StateWarmColor);
        else
            AddRow(L("Estado"), L("sem problemas detetados"));
    }
}
