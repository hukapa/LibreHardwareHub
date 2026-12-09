// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>A process named in an incident, with the figure it was ranked by.</summary>
public readonly record struct IncidentProcess(string Name, float Value, string Unit);

/// <summary>One incident detected live: what happened, when, how bad, and which programs were busiest at the time.</summary>
public sealed class HistoryIncident
{
    public string RuleId { get; init; }
    public RuleSeverity Severity { get; init; }
    public DateTime StartUtc { get; init; }

    /// <summary>Null while the incident is open (or when the application closed before it ended).</summary>
    public DateTime? EndUtc { get; set; }

    public float Peak { get; set; }
    public string Unit { get; init; }
    public string Message { get; set; }
    public string Foreground { get; set; }
    public List<IncidentProcess> Processes { get; init; } = new();

    public TelemetryRule Rule => TelemetryRuleCatalog.Find(RuleId);

    public string Title => Rule?.Title ?? RuleId;
}

/// <summary>
/// Incidents of one UTC day as JSON lines in <c>AAAA-MM-DD.jsonl</c>: a "start" line when an incident is confirmed and an
/// "end" line with its final peak and duration. Lines are small and rare, written as they happen; a line cut by a
/// crash is skipped when reading.
/// </summary>
public static class IncidentLog
{
    public static void AppendStart(HistoryStore store, HistoryIncident incident)
    {
        Append(store, incident.StartUtc, writer =>
        {
            writer.WriteString("t", "start");
            writer.WriteString("id", incident.RuleId);
            writer.WriteString("start", incident.StartUtc.ToString("O", CultureInfo.InvariantCulture));
            writer.WriteString("sev", incident.Severity.ToString());
            WriteNumber(writer, "peak", incident.Peak);
            writer.WriteString("unit", incident.Unit);
            writer.WriteString("msg", incident.Message);
            if (incident.Foreground != null)
                writer.WriteString("fg", incident.Foreground);

            if (incident.Processes.Count > 0)
            {
                writer.WriteStartArray("procs");
                foreach (IncidentProcess p in incident.Processes)
                {
                    writer.WriteStartObject();
                    writer.WriteString("n", p.Name);
                    WriteNumber(writer, "v", p.Value);
                    writer.WriteString("u", p.Unit);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }
        });
    }

    public static void AppendEnd(HistoryStore store, HistoryIncident incident)
    {
        Append(store, incident.StartUtc, writer =>
        {
            writer.WriteString("t", "end");
            writer.WriteString("id", incident.RuleId);
            writer.WriteString("start", incident.StartUtc.ToString("O", CultureInfo.InvariantCulture));
            writer.WriteString("end", (incident.EndUtc ?? DateTime.UtcNow).ToString("O", CultureInfo.InvariantCulture));
            WriteNumber(writer, "peak", incident.Peak);
            writer.WriteString("msg", incident.Message);
        });
    }

    /// <summary>Incidents that started between two instants, oldest first; an end line completes its start line.</summary>
    public static List<HistoryIncident> Read(HistoryStore store, DateTime fromUtc, DateTime toUtc)
    {
        List<HistoryIncident> incidents = new();
        Dictionary<string, HistoryIncident> byKey = new();
        for (DateTime day = fromUtc.Date; day <= toUtc.Date; day = day.AddDays(1))
        {
            string path = store.IncidentsPath(day);
            if (!File.Exists(path))
                continue;

            string text;
            try
            {
                text = Encoding.UTF8.GetString(HistoryStore.ReadShared(path));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (string line in text.Split('\n'))
                ReadLine(line, fromUtc, toUtc, incidents, byKey);
        }

        return incidents;
    }

    private static void ReadLine(string line, DateTime fromUtc, DateTime toUtc, List<HistoryIncident> incidents, Dictionary<string, HistoryIncident> byKey)
    {
        if (line.Length < 2)
            return;

        try
        {
            using JsonDocument doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            string id = root.GetProperty("id").GetString();
            DateTime start = DateTime.Parse(root.GetProperty("start").GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            string key = id + "|" + start.Ticks.ToString(CultureInfo.InvariantCulture);

            if (root.GetProperty("t").GetString() == "end")
            {
                if (byKey.TryGetValue(key, out HistoryIncident open))
                {
                    open.EndUtc = DateTime.Parse(root.GetProperty("end").GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
                    open.Peak = ReadNumber(root, "peak");
                    if (root.TryGetProperty("msg", out JsonElement endMsg))
                        open.Message = endMsg.GetString();
                }

                return;
            }

            if (start < fromUtc || start > toUtc)
                return;

            HistoryIncident incident = new()
            {
                RuleId = id,
                StartUtc = start,
                Severity = Enum.TryParse(root.GetProperty("sev").GetString(), out RuleSeverity sev) ? sev : RuleSeverity.Attention,
                Peak = ReadNumber(root, "peak"),
                Unit = root.TryGetProperty("unit", out JsonElement unit) ? unit.GetString() : string.Empty,
                Message = root.TryGetProperty("msg", out JsonElement msg) ? msg.GetString() : id,
                Foreground = root.TryGetProperty("fg", out JsonElement fg) ? fg.GetString() : null
            };

            if (root.TryGetProperty("procs", out JsonElement procs))
            {
                foreach (JsonElement p in procs.EnumerateArray())
                    incident.Processes.Add(new IncidentProcess(p.GetProperty("n").GetString(), ReadNumber(p, "v"), p.GetProperty("u").GetString()));
            }

            incidents.Add(incident);
            byKey[key] = incident;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        {
            // A line cut by a crash, or written by a newer version: skipped.
        }
    }

    private static void Append(HistoryStore store, DateTime startUtc, Action<Utf8JsonWriter> body)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter writer = new(buffer, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            writer.WriteStartObject();
            body(writer);
            writer.WriteEndObject();
        }

        buffer.WriteByte((byte)'\n');
        Directory.CreateDirectory(store.Directory);
        using FileStream stream = new(store.IncidentsPath(startUtc.Date), FileMode.Append, FileAccess.Write, FileShare.Read);
        buffer.WriteTo(stream);
    }

    private static void WriteNumber(Utf8JsonWriter writer, string name, float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value))
            writer.WriteNull(name);
        else
            writer.WriteNumber(name, Math.Round(value, 1));
    }

    private static float ReadNumber(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : float.NaN;
}
