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
/// The history folder: one folder per month (<c>AAAA-MM</c>) and, per UTC day, a binary file of minutes
/// (<c>AAAA-MM-DD.bin</c>), the executable names it refers to (<c>.names</c>, one per line) and the incidents
/// (<c>.jsonl</c>). Finished days are packed into a single <c>AAAA-MM-DD.zip</c> with those files. Only files named after
/// a date are ever touched. The folder is created by the first write, so a disabled history leaves nothing on disk.
/// </summary>
public sealed partial class HistoryStore
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string MonthFormat = "yyyy-MM";
    private const string BinExtension = ".bin";
    private const string NamesExtension = ".names";
    private const string IncidentsExtension = ".jsonl";
    private const string ArchiveExtension = ".zip";
    private const string TemporaryExtension = ".tmp";
    private static readonly string[] DataExtensions = { BinExtension, NamesExtension, IncidentsExtension };
    private static readonly string[] AllExtensions = { BinExtension, NamesExtension, IncidentsExtension, ArchiveExtension, TemporaryExtension };

    public HistoryStore(string directory)
    {
        Directory = Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));
    }

    public string Directory { get; }

    public static DateTime DayOf(long minuteUnix) => DateTimeOffset.FromUnixTimeSeconds(minuteUnix).UtcDateTime.Date;

    private static string DayName(DateTime dayUtc) => dayUtc.ToString(DateFormat, CultureInfo.InvariantCulture);

    private string MonthDirectory(DateTime dayUtc) => Path.Combine(Directory, dayUtc.ToString(MonthFormat, CultureInfo.InvariantCulture));

    private string ArchivePath(DateTime dayUtc) => Path.Combine(MonthDirectory(dayUtc), DayName(dayUtc) + ArchiveExtension);

    // The month folder, unless the file still sits directly in the history folder (written by an older version).
    private string LoosePath(DateTime dayUtc, string extension)
    {
        string path = Path.Combine(MonthDirectory(dayUtc), DayName(dayUtc) + extension);
        string flat = Path.Combine(Directory, DayName(dayUtc) + extension);
        return !File.Exists(path) && File.Exists(flat) ? flat : path;
    }

    /// <summary>Content of one file of a day, packed or loose; null when it does not exist or cannot be read.</summary>
    private byte[] ReadDayFile(DateTime dayUtc, string extension)
    {
        try
        {
            // A complete archive is only ever left next to loose files by a crash, and then it holds the same data.
            if (File.Exists(ArchivePath(dayUtc)))
                return ReadEntry(ArchivePath(dayUtc), dayUtc, extension);

            string path = LoosePath(dayUtc, extension);
            return File.Exists(path) ? ReadShared(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>The incident lines of a day; empty when there are none.</summary>
    public string ReadIncidentLines(DateTime dayUtc) =>
        ReadDayFile(dayUtc, IncidentsExtension) is { } data ? Encoding.UTF8.GetString(data) : string.Empty;

    /// <summary>Adds one incident line (already ending in a line break) to a day.</summary>
    public void AppendIncidentLine(DateTime dayUtc, ReadOnlySpan<byte> line)
    {
        PrepareWrite(dayUtc);
        using FileStream stream = new(LoosePath(dayUtc, IncidentsExtension), FileMode.Append, FileAccess.Write, FileShare.Read);
        stream.Write(line);
    }

    /// <summary>
    /// Appends complete records to the file of <paramref name="dayUtc" />, writing new executable names first so a record
    /// never points at a name that is not on disk. A tail left incomplete by a crash is cut before appending.
    /// </summary>
    public void Append(DateTime dayUtc, HistoryLimits limits, ReadOnlySpan<byte> records, IReadOnlyList<string> newNames)
    {
        PrepareWrite(dayUtc);

        if (newNames.Count > 0)
            AppendNames(LoosePath(dayUtc, NamesExtension), newNames);

        using FileStream stream = new(LoosePath(dayUtc, BinExtension), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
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
        if (ReadDayFile(dayUtc, NamesExtension) is not { } data)
            return names;

        using StreamReader reader = new(new MemoryStream(data, false), Encoding.UTF8);
        while (reader.ReadLine() is { } line)
            names.Add(line);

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
            if (ReadDayFile(day, BinExtension) is not { } data || !HistoryFormat.TryReadHeader(data, out HistoryLimits dayLimits))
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

        return buckets;
    }

    /// <summary>Days that have recorded minutes, loose or packed.</summary>
    public HashSet<DateTime> RecordedDays()
    {
        HashSet<DateTime> days = new();
        foreach ((string path, DateTime day) in DayFiles())
        {
            string extension = Path.GetExtension(path);
            if (extension.Equals(BinExtension, StringComparison.OrdinalIgnoreCase) || extension.Equals(ArchiveExtension, StringComparison.OrdinalIgnoreCase))
                days.Add(day);
        }

        return days;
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

    // Every file of a day, in the month folders and directly in the history folder.
    private List<(string Path, DateTime Day)> DayFiles()
    {
        List<(string, DateTime)> found = new();
        if (!System.IO.Directory.Exists(Directory))
            return found;

        List<string> folders = MonthDirectories();
        folders.Add(Directory);
        foreach (string folder in folders)
        {
            string[] files;
            try
            {
                files = System.IO.Directory.GetFiles(folder);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (string path in files)
            {
                if (Array.IndexOf(AllExtensions, Path.GetExtension(path).ToLowerInvariant()) >= 0 &&
                    DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime day))
                    found.Add((path, day));
            }
        }

        return found;
    }

    private List<string> MonthDirectories()
    {
        List<string> months = new();
        try
        {
            if (System.IO.Directory.Exists(Directory))
            {
                foreach (string path in System.IO.Directory.GetDirectories(Directory))
                {
                    if (DateTime.TryParseExact(Path.GetFileName(path), MonthFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime _))
                        months.Add(path);
                }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }

        return months;
    }

    // The recorder may hold the file of today open for an append.
    internal static byte[] ReadShared(string path)
    {
        using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        byte[] data = new byte[stream.Length];
        stream.ReadExactly(data);
        return data;
    }
}
