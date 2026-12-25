// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// Housekeeping of the history folder: moves the files of older versions into month folders, packs finished days into
/// one compressed file each, applies the retention and removes the month folders left empty. Runs on the first write of
/// a session and once per day, always from a write (never while the history is off).
/// </summary>
public sealed partial class HistoryStore
{
    // Days from yesterday on stay loose: a minute or the end of an incident can still be written to them after midnight.
    private const int LooseDays = 2;

    /// <summary>Organises the folder and applies the retention of <paramref name="months" /> months (UTC).</summary>
    public void Maintain(int months, DateTime nowUtc)
    {
        ApplyRetention(months, nowUtc);
        MoveFlatFiles();

        HashSet<DateTime> finished = new();
        foreach ((string path, DateTime day) in DayFiles())
        {
            if (day <= nowUtc.Date.AddDays(-LooseDays) && Array.IndexOf(DataExtensions, Path.GetExtension(path).ToLowerInvariant()) >= 0)
                finished.Add(day);
        }

        foreach (DateTime day in finished)
            Pack(day);
    }

    /// <summary>First day a retention of <paramref name="months" /> months keeps.</summary>
    public static DateTime OldestKept(int months, DateTime nowUtc) => nowUtc.Date.AddMonths(-months);

    /// <summary>Deletes the day files older than <paramref name="months" /> months (UTC); 0 or less deletes nothing.</summary>
    public void ApplyRetention(int months, DateTime nowUtc)
    {
        if (months > 0)
        {
            DateTime oldest = OldestKept(months, nowUtc);
            foreach ((string path, DateTime day) in DayFiles())
            {
                if (day < oldest)
                    TryDelete(path);
            }
        }

        RemoveEmptyMonths();
    }

    /// <summary>Deletes every history file (only the date-named files this class writes) and the month folders.</summary>
    public void DeleteAll()
    {
        foreach ((string path, DateTime _) in DayFiles())
            TryDelete(path);

        RemoveEmptyMonths();
    }

    // Versions up to 0.13 kept every day directly in the history folder. A file that cannot be moved now stays where it
    // is and keeps being used from there (see LoosePath), so nothing is lost or split.
    private void MoveFlatFiles()
    {
        foreach ((string path, DateTime day) in DayFiles())
        {
            if (!string.Equals(Path.GetDirectoryName(path), Directory, StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                System.IO.Directory.CreateDirectory(MonthDirectory(day));
                string target = Path.Combine(MonthDirectory(day), Path.GetFileName(path));
                if (!File.Exists(target))
                    File.Move(path, target);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    // The archive is written to a temporary file, read back and compared before it takes its name; only then are the
    // loose files deleted. A crash at any point leaves either the loose files or a complete archive.
    private void Pack(DateTime day)
    {
        string archive = ArchivePath(day);
        string temporary = Path.ChangeExtension(archive, TemporaryExtension);
        try
        {
            if (!File.Exists(archive))
            {
                System.IO.Directory.CreateDirectory(MonthDirectory(day));
                using (FileStream stream = new(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                using (ZipArchive zip = new(stream, ZipArchiveMode.Create))
                {
                    foreach (string extension in DataExtensions)
                    {
                        string path = LoosePath(day, extension);
                        if (!File.Exists(path))
                            continue;

                        using Stream entry = zip.CreateEntry(Path.GetFileName(path), CompressionLevel.Optimal).Open();
                        entry.Write(ReadShared(path));
                    }
                }

                foreach (string extension in DataExtensions)
                {
                    string path = LoosePath(day, extension);
                    if (File.Exists(path) && !ReadShared(path).AsSpan().SequenceEqual(ReadEntry(temporary, day, extension)))
                    {
                        TryDelete(temporary);
                        return;
                    }
                }

                File.Move(temporary, archive);
            }

            foreach (string extension in DataExtensions)
                TryDelete(LoosePath(day, extension));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            // Tried again on another day; the loose files are still there.
            TryDelete(temporary);
        }
    }

    /// <summary>
    /// Makes sure the loose files of a day can be appended to. A packed day only receives writes when the clock was set
    /// back; it is unpacked first, and packed again by the next maintenance.
    /// </summary>
    internal void PrepareWrite(DateTime day)
    {
        System.IO.Directory.CreateDirectory(MonthDirectory(day));
        string archive = ArchivePath(day);
        if (!File.Exists(archive))
            return;

        try
        {
            foreach (string extension in DataExtensions)
            {
                if (ReadEntry(archive, day, extension) is { } data)
                    File.WriteAllBytes(LoosePath(day, extension), data);
            }
        }
        catch (InvalidDataException e)
        {
            // Callers treat an unreadable disk as "this batch is lost"; a damaged archive is the same case.
            throw new IOException(L($"Arquivo do histórico danificado: {archive}"), e);
        }

        File.Delete(archive);
    }

    private static byte[] ReadEntry(string archive, DateTime day, string extension)
    {
        using MemoryStream stream = new(ReadShared(archive), false);
        using ZipArchive zip = new(stream, ZipArchiveMode.Read);
        ZipArchiveEntry entry = zip.GetEntry(DayName(day) + extension);
        if (entry == null)
            return null;

        byte[] data = new byte[entry.Length];
        using Stream content = entry.Open();
        content.ReadExactly(data);
        return data;
    }

    private void RemoveEmptyMonths()
    {
        foreach (string month in MonthDirectories())
        {
            try
            {
                if (System.IO.Directory.GetFileSystemEntries(month).Length == 0)
                    System.IO.Directory.Delete(month);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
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
