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

/// <summary>A program named in an incident, with the figure it was ranked by, added up over its <paramref name="Count" /> processes.</summary>
public readonly record struct IncidentProcess(string Name, float Value, string Unit, int Count = 1);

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

    /// <summary>What the machine was doing when the incident was confirmed; empty in incidents of older versions.</summary>
    public Dictionary<HistoryChannel, float> Context { get; init; } = new();

    /// <summary>Duration in seconds; 0 while it is open or when its end was never recorded.</summary>
    public double Seconds => EndUtc is DateTime end ? Math.Max(0, (end - StartUtc).TotalSeconds) : 0;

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

            WriteProcesses(writer, incident.Processes);
            if (incident.Context.Count > 0)
            {
                writer.WriteStartObject("ctx");
                foreach ((HistoryChannel channel, float value) in incident.Context)
                    WriteNumber(writer, channel.ToString(), value);
                writer.WriteEndObject();
            }
        });
    }

    /// <param name="withProcesses">The programs were only found at the end (the start line has none).</param>
    public static void AppendEnd(HistoryStore store, HistoryIncident incident, bool withProcesses = false)
    {
        Append(store, incident.StartUtc, writer =>
        {
            writer.WriteString("t", "end");
            writer.WriteString("id", incident.RuleId);
            writer.WriteString("start", incident.StartUtc.ToString("O", CultureInfo.InvariantCulture));
            writer.WriteString("end", (incident.EndUtc ?? DateTime.UtcNow).ToString("O", CultureInfo.InvariantCulture));
            WriteNumber(writer, "peak", incident.Peak);
            writer.WriteString("msg", incident.Message);
            if (withProcesses)
                WriteProcesses(writer, incident.Processes);
        });
    }

    /// <summary>Incidents that started between two instants, oldest first; an end line completes its start line.</summary>
    public static List<HistoryIncident> Read(HistoryStore store, DateTime fromUtc, DateTime toUtc)
    {
        List<HistoryIncident> incidents = new();
        Dictionary<string, HistoryIncident> byKey = new();
        for (DateTime day = fromUtc.Date; day <= toUtc.Date; day = day.AddDays(1))
        {
            foreach (string line in store.ReadIncidentLines(day).Split('\n'))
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
                    if (open.Processes.Count == 0)
                        ReadProcesses(root, open.Processes);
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

            ReadProcesses(root, incident.Processes);
            if (root.TryGetProperty("ctx", out JsonElement context))
            {
                foreach (JsonProperty property in context.EnumerateObject())
                {
                    if (Enum.TryParse(property.Name, out HistoryChannel channel) && property.Value.ValueKind == JsonValueKind.Number)
                        incident.Context[channel] = property.Value.GetSingle();
                }
            }

            incidents.Add(incident);
            byKey[key] = incident;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or FormatException or InvalidOperationException)
        {
            // A line cut by a crash, or written by a newer version: skipped.
        }
    }

    private static void WriteProcesses(Utf8JsonWriter writer, List<IncidentProcess> processes)
    {
        if (processes.Count == 0)
            return;

        writer.WriteStartArray("procs");
        foreach (IncidentProcess p in processes)
        {
            writer.WriteStartObject();
            writer.WriteString("n", p.Name);
            WriteNumber(writer, "v", p.Value);
            writer.WriteString("u", p.Unit);
            if (p.Count > 1)
                writer.WriteNumber("c", p.Count);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    // Older versions wrote one entry per process, so the same program could fill the three places: added up here.
    private static void ReadProcesses(JsonElement root, List<IncidentProcess> result)
    {
        if (!root.TryGetProperty("procs", out JsonElement procs))
            return;

        foreach (JsonElement p in procs.EnumerateArray())
        {
            IncidentProcess read = new(p.GetProperty("n").GetString(), ReadNumber(p, "v"), p.GetProperty("u").GetString(),
                p.TryGetProperty("c", out JsonElement count) ? count.GetInt32() : 1);
            int same = result.FindIndex(x => x.Name == read.Name && x.Unit == read.Unit);
            if (same < 0)
                result.Add(read);
            else
                result[same] = read with { Value = result[same].Value + read.Value, Count = result[same].Count + read.Count };
        }

        result.Sort((a, b) => b.Value.CompareTo(a.Value));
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
        store.AppendIncidentLine(startUtc.Date, buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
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
