// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// The history folder: per UTC day a binary file of minutes (<c>AAAA-MM-DD.bin</c>), the executable names it refers to
/// (<c>.names</c>, one per line) and the incidents (<c>.jsonl</c>). Only files named after a date are ever touched. The
/// folder is created by the first write, so a disabled history leaves nothing on disk.
/// </summary>
public sealed class HistoryStore
{
    private const string DateFormat = "yyyy-MM-dd";
    private static readonly string[] Extensions = { ".bin", ".names", ".jsonl" };

    public HistoryStore(string directory)
    {
        Directory = directory;
    }

    public string Directory { get; }

    public static DateTime DayOf(long minuteUnix) => DateTimeOffset.FromUnixTimeSeconds(minuteUnix).UtcDateTime.Date;

    public string BinPath(DateTime dayUtc) => Path.Combine(Directory, dayUtc.ToString(DateFormat, CultureInfo.InvariantCulture) + ".bin");

    public string NamesPath(DateTime dayUtc) => Path.Combine(Directory, dayUtc.ToString(DateFormat, CultureInfo.InvariantCulture) + ".names");

    public string IncidentsPath(DateTime dayUtc) => Path.Combine(Directory, dayUtc.ToString(DateFormat, CultureInfo.InvariantCulture) + ".jsonl");

    /// <summary>
    /// Appends complete records to the file of <paramref name="dayUtc" />, writing new executable names first so a record
    /// never points at a name that is not on disk. A tail left incomplete by a crash is cut before appending.
    /// </summary>
    public void Append(DateTime dayUtc, HistoryLimits limits, ReadOnlySpan<byte> records, IReadOnlyList<string> newNames)
    {
        System.IO.Directory.CreateDirectory(Directory);

        if (newNames.Count > 0)
            AppendNames(NamesPath(dayUtc), newNames);

        using FileStream stream = new(BinPath(dayUtc), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        if (stream.Length < HistoryFormat.HeaderSize)
        {
            Span<byte> header = stackalloc byte[HistoryFormat.HeaderSize];
            HistoryFormat.WriteHeader(header, new DateTimeOffset(dayUtc, TimeSpan.Zero).ToUnixTimeSeconds(), limits);
            stream.SetLength(0);
            stream.Write(header);
        }
        else
        {
            long complete = HistoryFormat.HeaderSize + (HistoryFormat.CompleteRecords(stream.Length) * HistoryFormat.RecordSize);
            if (complete != stream.Length)
                stream.SetLength(complete);
        }

        stream.Seek(0, SeekOrigin.End);
        stream.Write(records);
    }

    // A line cut by a crash still counts as a line when the names are read back, so it is closed before appending:
    // otherwise the next name would be glued to it and every later index would shift by one.
    private static void AppendNames(string path, IReadOnlyList<string> names)
    {
        using FileStream stream = new(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
        if (stream.Length > 0)
        {
            stream.Seek(-1, SeekOrigin.End);
            if (stream.ReadByte() != '\n')
                stream.WriteByte((byte)'\n');
        }

        stream.Seek(0, SeekOrigin.End);
        StringBuilder text = new();
        foreach (string name in names)
            text.Append(name).Append('\n');

        stream.Write(Encoding.UTF8.GetBytes(text.ToString()));
    }

    /// <summary>Names already recorded for a day (the index of a name is its line number).</summary>
    public List<string> ReadNames(DateTime dayUtc)
    {
        List<string> names = new();
        string path = NamesPath(dayUtc);
        try
        {
            if (File.Exists(path))
                names.AddRange(File.ReadAllLines(path, Encoding.UTF8));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        return names;
    }

    /// <summary>Minutes between two instants, oldest first, with the thermal limits of the most recent file read.</summary>
    public List<HistoryBucket> Read(DateTime fromUtc, DateTime toUtc, out HistoryLimits limits)
    {
        limits = HistoryLimits.Default;
        List<HistoryBucket> buckets = new();
        long from = new DateTimeOffset(fromUtc, TimeSpan.Zero).ToUnixTimeSeconds();
        long to = new DateTimeOffset(toUtc, TimeSpan.Zero).ToUnixTimeSeconds();

        for (DateTime day = fromUtc.Date; day <= toUtc.Date; day = day.AddDays(1))
        {
            string path = BinPath(day);
            if (!File.Exists(path))
                continue;

            try
            {
                byte[] data = ReadShared(path);
                if (!HistoryFormat.TryReadHeader(data, out HistoryLimits dayLimits))
                    continue;

                limits = dayLimits;
                string[] names = ReadNames(day).ToArray();
                long count = HistoryFormat.CompleteRecords(data.Length);
                for (long i = 0; i < count; i++)
                {
                    ReadOnlySpan<byte> record = data.AsSpan(HistoryFormat.HeaderSize + (int)(i * HistoryFormat.RecordSize), HistoryFormat.RecordSize);
                    HistoryBucket bucket = HistoryFormat.ReadRecord(record, names);
                    if (bucket.MinuteUnix >= from && bucket.MinuteUnix <= to)
                        buckets.Add(bucket);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }

        return buckets;
    }

    /// <summary>Deletes the day files older than <paramref name="days" /> days (UTC).</summary>
    public void ApplyRetention(int days, DateTime nowUtc)
    {
        DateTime oldest = nowUtc.Date.AddDays(-Math.Max(1, days) + 1);
        foreach ((string path, DateTime day) in DayFiles())
        {
            if (day < oldest)
                TryDelete(path);
        }
    }

    /// <summary>Deletes every history file (only the date-named files this class writes).</summary>
    public void DeleteAll()
    {
        foreach ((string path, DateTime _) in DayFiles())
            TryDelete(path);
    }

    /// <summary>Bytes the history occupies on disk.</summary>
    public long SizeOnDisk()
    {
        long total = 0;
        foreach ((string path, DateTime _) in DayFiles())
        {
            try
            {
                total += new FileInfo(path).Length;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }

        return total;
    }

    private IEnumerable<(string Path, DateTime Day)> DayFiles()
    {
        if (!System.IO.Directory.Exists(Directory))
            yield break;

        string[] files;
        try
        {
            files = System.IO.Directory.GetFiles(Directory);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        foreach (string path in files)
        {
            string extension = Path.GetExtension(path);
            if (Array.IndexOf(Extensions, extension.ToLowerInvariant()) < 0)
                continue;

            if (DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day))
                yield return (path, day);
        }
    }

    // The recorder may hold the file of today open for an append.
    internal static byte[] ReadShared(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        byte[] data = new byte[stream.Length];
        stream.ReadExactly(data);
        return data;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
