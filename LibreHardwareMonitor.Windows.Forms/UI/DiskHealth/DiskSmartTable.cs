// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using DiskInfoToolkit.Smart;

namespace LibreHardwareMonitor.Windows.Forms.UI.DiskHealth;

/// <summary>One S.M.A.R.T. value.</summary>
/// <param name="Topic">Its name and meaning in plain words.</param>
/// <param name="Value">The number in its usual unit.</param>
/// <param name="Flag">Null when there is nothing to say about it.</param>
/// <param name="Good">True when the value can be said to be fine; most only count something.</param>
/// <param name="Cells">The columns of the technical table, for whoever copies it.</param>
/// <param name="Technical">The original name and numbers, on one line.</param>
public sealed record DiskSmartRow(SmartTopic Topic, string Value, DiskFindingSeverity? Flag, bool Good, string[] Cells, string Technical);

/// <summary>The drive's S.M.A.R.T. values: ATA attributes or the decoded NVMe health log.</summary>
public sealed class DiskSmartTable
{
    public string[] Headers { get; init; } = Array.Empty<string>();

    public IReadOnlyList<DiskSmartRow> Rows { get; init; } = Array.Empty<DiskSmartRow>();

    /// <summary>One line explaining how to read the technical numbers.</summary>
    public string Note { get; init; }

    /// <summary>Plain text with aligned columns, for the clipboard.</summary>
    public string ToText(DiskHealthReport report)
    {
        StringBuilder sb = new();
        sb.AppendLine(report.Name);
        sb.AppendLine(report.Description);
        sb.AppendLine();

        int[] widths = new int[Headers.Length];
        for (int c = 0; c < Headers.Length; c++)
            widths[c] = Math.Max(Headers[c].Length, Rows.Count == 0 ? 0 : Rows.Max(r => r.Cells[c].Length));

        void Line(string[] cells, string state)
        {
            for (int c = 0; c < cells.Length; c++)
                sb.Append(cells[c].PadRight(widths[c])).Append("  ");
            sb.AppendLine(state);
        }

        Line(Headers, L("Estado"));
        foreach (DiskSmartRow row in Rows)
        {
            Line(row.Cells, row.Flag switch
            {
                DiskFindingSeverity.Bad => L("Mau"),
                DiskFindingSeverity.Caution => L("Atenção"),
                DiskFindingSeverity.Info => "Info",
                _ => "OK"
            });
        }

        if (!string.IsNullOrEmpty(Note))
            sb.AppendLine().AppendLine(Note);

        return sb.ToString().TrimEnd() + Environment.NewLine;
    }
}

/// <summary>What the library already worked out for the brand of the drive; it is right where the raw numbers may not be.</summary>
internal readonly record struct DiskTotals(ulong? Hours, ulong? Written, ulong? Read, int? Life);

/// <summary>Builds <see cref="DiskSmartTable" /> from the data already read by the poller.</summary>
internal static class DiskSmartTableBuilder
{
    // Counters the verdict and the HDD health score are computed from.
    private static readonly HashSet<byte> KeyAttributes = new() { 0x05, 0x0A, 0xBB, 0xC5, 0xC6, 0xC7 };

    public static DiskSmartTable FromAta(SmartAttributeEntry[] attributes, Func<SmartAttributeEntry, string> name, DiskTotals totals)
    {
        if (attributes.Length == 0)
            return null;

        List<DiskSmartRow> rows = new();
        foreach (SmartAttributeEntry a in attributes.OrderBy(a => a.ID))
        {
            ulong raw = a.RawValue & 0xFFFFFFFFFFFF;
            ulong low = a.RawValue & 0xFFFFFFFF;
            string original = name(a);
            SmartTopic topic = DiskSmartGuide.Of(a.ID, a.AttributeKey, original);

            // Some brands have two counters for the same thing (what the PC and what the drive itself wrote, for example).
            if (rows.Exists(r => r.Topic.Name == topic.Name))
                topic = topic with { Name = $"{topic.Name} ({a.ID:X2})" };

            DiskFindingSeverity? flag = null;
            if (a.ThresholdValue > 0 && a.CurrentValue > 0 && a.CurrentValue <= a.ThresholdValue)
                flag = DiskFindingSeverity.Bad;
            else if (KeyAttributes.Contains(a.ID) && low > 0)
                flag = a.ID == 0xC7 ? DiskFindingSeverity.Info : DiskFindingSeverity.Caution;
            else if (topic.Unit == SmartUnit.Life && totals.Life <= 10)
                flag = DiskFindingSeverity.Caution;

            bool good = flag == null && topic.Group == SmartGroup.Health && (low == 0 || topic.Unit == SmartUnit.Life);
            string value = Format(topic.Unit, raw, low, a.ID == 0x09 ? totals : totals with { Hours = null });
            string id = a.ID.ToString("X2"), current = a.CurrentValue.ToString(), worst = a.WorstValue.ToString(), limit = a.ThresholdValue.ToString(), hex = raw.ToString("X12");
            rows.Add(new DiskSmartRow(topic, value, flag, good, new[] { id, original, current, worst, limit, hex, value },
                L($"{original} ({id})  ·  Atual {current}  ·  Pior {worst}  ·  Limite {limit}  ·  Bruto {hex}")));
        }

        return new DiskSmartTable
        {
            Headers = new[] { "ID", L("Atributo"), L("Atual"), L("Pior"), L("Limite"), L("Bruto (hex)"), L("Valor") },
            Rows = rows,
            Note = L("Atual, Pior e Limite são notas dadas pelo fabricante (maior é melhor): há falha quando Atual desce até ao Limite. Com Limite 0, o fabricante não definiu nenhum.")
        };
    }

    // Some brands keep more counters in the upper bytes, so only the totals use the whole number.
    private static string Format(SmartUnit unit, ulong raw48, ulong low32, DiskTotals totals) => unit switch
    {
        SmartUnit.Celsius => $"{raw48 & 0xFF} °C",
        SmartUnit.Hours => Hours(totals.Hours ?? low32),
        SmartUnit.Written when totals.Written is ulong written => DiskHealthFormat.Data(written),
        SmartUnit.Read when totals.Read is ulong read => DiskHealthFormat.Data(read),
        SmartUnit.Life when totals.Life is int life => $"{life} %",
        SmartUnit.Count or SmartUnit.Life => low32.ToString("N0"),
        _ => raw48.ToString("N0")
    };

    private static string Hours(ulong hours) => hours < 48 ? $"{hours} h" : $"{hours:N0} h ({DiskHealthFormat.Hours(hours)})";

    public static DiskSmartTable FromNvme(byte[] log)
    {
        if (log == null || log.Length < 176)
            return null;

        List<DiskSmartRow> rows = new();
        void AddTopic(SmartTopic topic, string value, DiskFindingSeverity? flag = null) =>
            rows.Add(new DiskSmartRow(topic, value, flag, flag == null && topic.Group == SmartGroup.Health, new[] { topic.Name, value }, null));
        void Add(string key, string value, DiskFindingSeverity? flag = null) => AddTopic(DiskSmartGuide.Get(key), value, flag);
        string Number(int offset) => BitConverter.ToUInt64(log, offset).ToString("N0");

        byte warning = log[0];
        Add("CriticalWarning", warning == 0 ? L("Nenhum") : WarningBits(warning),
            warning == 0 ? null : (warning & 0x0D) != 0 ? DiskFindingSeverity.Bad : DiskFindingSeverity.Caution);

        byte spare = log[3];
        byte spareThreshold = log[4];
        Add("RemainingLife", $"{100 - Math.Min(100, (int)log[5])} %", log[5] >= 90 ? DiskFindingSeverity.Caution : null);
        Add("AvailableSpare", $"{spare} %", spareThreshold > 0 && spare <= spareThreshold ? DiskFindingSeverity.Bad : null);
        ulong mediaErrors = BitConverter.ToUInt64(log, 160);
        Add("MediaErrors", mediaErrors.ToString("N0"), mediaErrors > 0 ? DiskFindingSeverity.Caution : null);

        ushort kelvin = BitConverter.ToUInt16(log, 1);
        Add("Temperature", kelvin > 0 ? $"{kelvin - 273} °C" : "-");
        Add("PowerOnHours", Hours(BitConverter.ToUInt64(log, 128)));
        Add("PowerCycleCount", Number(112));
        Add("HostDataWritten", DataUnits(BitConverter.ToUInt64(log, 48)));
        Add("HostDataRead", DataUnits(BitConverter.ToUInt64(log, 32)));
        Add("PercentageUsed", $"{log[5]} %");
        Add("UnexpectedPowerLoss", Number(144));

        Add("SpareThreshold", $"{spareThreshold} %");
        Add("ReadCommands", Number(64));
        Add("WriteCommands", Number(80));
        Add("ControllerBusyTime", $"{Number(96)} min");
        if (log.Length >= 192)
            Add("ErrorLogEntries", Number(176));

        if (log.Length >= 200)
        {
            Add("WarningTemperatureTime", $"{BitConverter.ToUInt32(log, 192):N0} min");
            Add("CriticalTemperatureTime", $"{BitConverter.ToUInt32(log, 196):N0} min");
        }

        if (log.Length >= 216)
        {
            for (int i = 0; i < 8; i++)
            {
                ushort sensor = BitConverter.ToUInt16(log, 200 + (i * 2));
                if (sensor > 0)
                    AddTopic(DiskSmartGuide.Get("Temperature") with { Name = L($"Sensor de temperatura {i + 1}"), Group = SmartGroup.Other }, $"{sensor - 273} °C");
            }
        }

        return new DiskSmartTable
        {
            Headers = new[] { L("Campo"), L("Valor") },
            Rows = rows,
            Note = L("Registo de saúde NVMe (log 0x02) tal como o disco o reporta.")
        };
    }

    // One unit of the log is 1000 blocks of 512 bytes.
    private static string DataUnits(ulong units) => DiskHealthFormat.Data(units * 512000UL);

    private static string WarningBits(byte warning)
    {
        List<string> parts = new();
        if ((warning & 0x01) != 0) parts.Add(L("reserva"));
        if ((warning & 0x02) != 0) parts.Add(L("temperatura"));
        if ((warning & 0x04) != 0) parts.Add(L("fiabilidade"));
        if ((warning & 0x08) != 0) parts.Add(L("só leitura"));
        if ((warning & 0x10) != 0) parts.Add(L("memória volátil"));
        return parts.Count == 0 ? L("outro") : string.Join(", ", parts);
    }
}
