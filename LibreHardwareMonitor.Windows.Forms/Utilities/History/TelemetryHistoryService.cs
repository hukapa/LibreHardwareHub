// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Overlay.Fps;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// The "black box": a passive consumer called at the end of every sensor update (no timer, no thread, no sensor read of
/// its own), so it follows the update interval of the moment, including the slower one of the tray. It keeps the last
/// minutes in memory, folds the samples into one record per minute and writes the records in batches of
/// <see cref="FlushMinutes" /> minutes, on sleep, on log off and on exit. While disabled it holds no buffer and never
/// touches the disk.
/// </summary>
public sealed partial class TelemetryHistoryService : IDisposable
{
    public const string EnabledKey = "history.enabled";
    public const string RetentionKey = "history.retentionMonths";
    public const string ProcessNamesKey = "history.includeProcessNames";
    public const string MeasureGamesKey = "history.measureGames";
    // 0 keeps everything: old data is only deleted when the user chooses a limit.
    public const int KeepForever = 0;
    public const int FlushMinutes = 5;

    public static readonly int[] RetentionChoices = { KeepForever, 1, 3, 6, 12 };

    // A longer pause between two samples (sleep, a stalled update) is not credited to the "time above" counters.
    private const double MaxSampleGapSeconds = 15;

    private readonly object _sync = new();
    private readonly PersistentSettings _settings;
    private readonly HistoryStore _store;

    private volatile bool _enabled;
    private int _retentionMonths;
    private bool _includeProcessNames;
    private volatile bool _measureGames;
    private volatile bool _gameInFront;
    private bool _disposed;

    // Allocated on the first sample while enabled; released when the history is turned off.
    private TelemetrySampler _sampler;
    private GameDetector _games;
    private HistoryBucketBuilder _builder;
    private SampleRing _ring;
    private float[] _sample;
    private byte[] _pending;
    private int _pendingCount;
    private DateTime _pendingDay;
    private readonly List<string> _names = new();
    private readonly Dictionary<string, ushort> _nameIndex = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _newNames = new();
    private DateTime _namesDay;
    private DateTime _maintainedDay;
    private HistoryFlags _nextFlags = HistoryFlags.Start;
    private long _lastTick;

    public TelemetryHistoryService(PersistentSettings settings, string directory)
    {
        _settings = settings;
        _store = new HistoryStore(directory);
        _enabled = settings.GetValue(EnabledKey, true);
        _retentionMonths = NormalizeRetention(settings.GetValue(RetentionKey, KeepForever));
        _includeProcessNames = settings.GetValue(ProcessNamesKey, true);
        _measureGames = settings.GetValue(MeasureGamesKey, true);
    }

    public string Directory => _store.Directory;

    public HistoryStore Store => _store;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            _settings.SetValue(EnabledKey, value);
            lock (_sync)
            {
                if (_enabled == value)
                    return;

                _enabled = value;
                if (value)
                    _nextFlags = HistoryFlags.Start;
                else
                    Release();
            }
        }
    }

    /// <summary>Data older than this many months is deleted; <see cref="KeepForever" /> deletes nothing.</summary>
    public int RetentionMonths
    {
        get => _retentionMonths;
        set
        {
            _retentionMonths = NormalizeRetention(value);
            _settings.SetValue(RetentionKey, _retentionMonths);
            lock (_sync)
                _store.ApplyRetention(_retentionMonths, DateTime.UtcNow);
        }
    }

    /// <summary>Recorded days that choosing <paramref name="months" /> would delete now (asked before applying it).</summary>
    public int DaysOlderThan(int months)
    {
        if (months == KeepForever)
            return 0;

        DateTime oldest = HistoryStore.OldestKept(months, DateTime.UtcNow);
        return RecordedDays().Count(day => day < oldest);
    }

    /// <summary>When false no executable name is ever recorded (neither the app in front nor the processes of an incident).</summary>
    public bool IncludeProcessNames
    {
        get => _includeProcessNames;
        set
        {
            _includeProcessNames = value;
            _settings.SetValue(ProcessNamesKey, value);
        }
    }

    /// <summary>When false the frame rate is only recorded while the HUD measures it.</summary>
    public bool MeasureGames
    {
        get => _measureGames;
        set
        {
            _measureGames = value;
            _settings.SetValue(MeasureGamesKey, value);
        }
    }

    /// <summary>A full-screen game is being played and its frame rate is wanted; as of the last <see cref="Record" />.</summary>
    public bool GameInFront => _gameInFront && _measureGames;

    /// <summary>Bytes recorded for one day of history running <paramref name="hoursPerDay" /> hours.</summary>
    public static long EstimateBytesPerDay(int hoursPerDay) => (long)HistoryFormat.RecordSize * 60 * hoursPerDay;

    /// <summary>Days that have something recorded (the calendar of the statistics page offers only these).</summary>
    public HashSet<DateTime> RecordedDays()
    {
        lock (_sync)
            return _store.RecordedDays();
    }

    public long SizeOnDisk()
    {
        lock (_sync)
            return _store.SizeOnDisk();
    }

    /// <summary>Called on the update thread after the sensors were read. Returns at once while the history is off.</summary>
    public void Record(IComputer computer, FpsSnapshot fps)
    {
        if (!_enabled)
            return;

        lock (_sync)
        {
            if (!_enabled || _disposed)
                return;

            EnsureBuffers();
            SampleContext context = default;
            _sampler.Sample(computer, fps, _sample, ref context);

            DateTime utc = DateTime.UtcNow;
            long tick = Environment.TickCount64;
            double seconds = _lastTick == 0 ? 0 : Math.Min((tick - _lastTick) / 1000.0, MaxSampleGapSeconds);
            _lastTick = tick;

            long minute = new DateTimeOffset(utc).ToUnixTimeSeconds() / 60 * 60;
            if (_builder.MinuteUnix != minute)
            {
                if (_builder.Samples > 0)
                    FinishMinute();

                _builder.Begin(minute, _nextFlags);
                _nextFlags = HistoryFlags.None;
            }

            _builder.Add(_sample, seconds, context);
            _ring.Add(utc, _sample);
            OnSample(utc, seconds, context);
            _gameInFront = _measureGames && _games.Update(context.ForegroundPid, context.Fullscreen, _sample[(int)HistoryChannel.GpuLoad], seconds);

            if (_pendingCount >= FlushMinutes)
                WritePending();
        }
    }

    /// <summary>Hardware added or removed: the sensors are resolved again on the next sample.</summary>
    public void InvalidateSensors()
    {
        lock (_sync)
            _sampler?.Invalidate();
    }

    /// <summary>The computer goes to sleep: the current minute is closed with a marker and everything is written.</summary>
    public void OnSuspend()
    {
        lock (_sync)
        {
            if (!_enabled || _builder == null)
                return;

            if (_builder.Samples > 0)
            {
                _builder.AddFlags(HistoryFlags.Suspend);
                FinishMinute();
            }

            _builder.Begin(-1, HistoryFlags.None);
            WritePending();
            _nextFlags |= HistoryFlags.Resume;
            _lastTick = 0;
            ResetRules();
        }
    }

    public void OnResume()
    {
        lock (_sync)
        {
            _nextFlags |= HistoryFlags.Resume;
            _lastTick = 0;
        }
    }

    /// <summary>Writes the minute in progress and the pending minutes (exit, log off).</summary>
    public void Flush()
    {
        lock (_sync)
        {
            if (!_enabled || _builder == null)
                return;

            if (_builder.Samples > 0)
                FinishMinute();

            _builder.Begin(-1, HistoryFlags.None);
            WritePending();
        }
    }

    /// <summary>Deletes every history file and forgets what is in memory.</summary>
    public void DeleteAll()
    {
        lock (_sync)
        {
            bool enabled = _enabled;
            Release();
            _store.DeleteAll();
            if (enabled)
                _nextFlags = HistoryFlags.Start;
        }
    }

    /// <summary>
    /// Minutes between two instants: those on disk plus those still waiting for the next batch, so a page opened right
    /// after startup already shows the last minutes.
    /// </summary>
    public List<HistoryBucket> Read(DateTime fromUtc, DateTime toUtc, out HistoryLimits limits)
    {
        lock (_sync)
        {
            List<HistoryBucket> buckets = _store.Read(fromUtc, toUtc, out limits);
            if (_pending == null || _pendingCount == 0)
                return buckets;

            long from = new DateTimeOffset(fromUtc, TimeSpan.Zero).ToUnixTimeSeconds();
            long to = new DateTimeOffset(toUtc, TimeSpan.Zero).ToUnixTimeSeconds();
            string[] names = _namesDay == _pendingDay ? _names.ToArray() : null;
            for (int i = 0; i < _pendingCount; i++)
            {
                HistoryBucket bucket = HistoryFormat.ReadRecord(_pending.AsSpan(i * HistoryFormat.RecordSize, HistoryFormat.RecordSize), names);
                if (bucket.MinuteUnix >= from && bucket.MinuteUnix <= to)
                    buckets.Add(bucket);
            }

            if (_sampler != null)
                limits = _sampler.Limits;

            return buckets;
        }
    }

    /// <summary>Min, average and max of the last minutes of raw samples (3 per channel); returns the sample count.</summary>
    public int SummarizeRecent(float[] stats)
    {
        lock (_sync)
            return _ring?.Summarize(DateTime.UtcNow, stats) ?? 0;
    }

    public void Dispose()
    {
        Flush();
        lock (_sync)
        {
            // Incidents still open are closed at the exit time, so they keep a duration.
            if (_enabled && !_disposed)
                ResetRules();

            _disposed = true;
            Release();
        }
    }

    private void EnsureBuffers()
    {
        if (_builder != null)
            return;

        _sampler = new TelemetrySampler();
        _games = new GameDetector(ResolveProcessName);
        _builder = new HistoryBucketBuilder();
        _ring = new SampleRing();
        _sample = new float[HistoryChannels.Count];
        _pending = new byte[(FlushMinutes + 1) * HistoryFormat.RecordSize];
        _pendingCount = 0;
        _lastTick = 0;
    }

    // Drops everything held in memory, written or not (turning the history off must not write anything).
    private void Release()
    {
        _sampler = null;
        _games = null;
        _gameInFront = false;
        _builder = null;
        _ring = null;
        _sample = null;
        _pending = null;
        _pendingCount = 0;
        _names.Clear();
        _nameIndex.Clear();
        _newNames.Clear();
        _namesDay = default;
        ReleaseRules();
    }

    private void FinishMinute()
    {
        DateTime day = HistoryStore.DayOf(_builder.MinuteUnix);
        if (_pendingCount > 0 && day != _pendingDay)
            WritePending();

        if (_pendingCount * HistoryFormat.RecordSize >= _pending.Length)
            WritePending();

        ushort foreground = ForegroundIndex(day, _builder.DominantForegroundPid());
        _builder.Encode(_pending.AsSpan(_pendingCount * HistoryFormat.RecordSize, HistoryFormat.RecordSize), foreground);
        _pendingDay = day;
        _pendingCount++;
    }

    private void WritePending()
    {
        if (_pendingCount == 0)
            return;

        try
        {
            // First write of the session or of the day: older files are organised before anything is added.
            if (_maintainedDay != _pendingDay)
            {
                _store.Maintain(_retentionMonths, DateTime.UtcNow);
                _maintainedDay = _pendingDay;
            }

            _store.Append(_pendingDay, _sampler.Limits, _pending.AsSpan(0, _pendingCount * HistoryFormat.RecordSize), _newNames);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A full or read-only disk loses this batch only; the names are read back from disk on the next write.
            _namesDay = default;
        }

        _newNames.Clear();
        _pendingCount = 0;
    }

    private ushort ForegroundIndex(DateTime day, int pid)
    {
        if (!_includeProcessNames || pid <= 0)
            return HistoryFormat.NoForeground;

        string name = ResolveProcessName(pid);
        if (string.IsNullOrEmpty(name))
            return HistoryFormat.NoForeground;

        if (_namesDay != day)
        {
            _names.Clear();
            _nameIndex.Clear();
            _newNames.Clear();
            _names.AddRange(_store.ReadNames(day));
            for (int i = 0; i < _names.Count && i < HistoryFormat.NoForeground; i++)
                _nameIndex[_names[i]] = (ushort)i;

            _namesDay = day;
        }

        if (_nameIndex.TryGetValue(name, out ushort index))
            return index;

        if (_names.Count >= HistoryFormat.NoForeground)
            return HistoryFormat.NoForeground;

        index = (ushort)_names.Count;
        _names.Add(name);
        _nameIndex[name] = index;
        _newNames.Add(name);
        return index;
    }

    private static int NormalizeRetention(int months) => Array.IndexOf(RetentionChoices, months) >= 0 ? months : KeepForever;

    // ---- Extension points filled in by the incident detection (see TelemetryHistoryService.Incidents.cs) ----

    private partial void OnSample(DateTime utc, double seconds, in SampleContext context);

    private partial void ResetRules();

    private partial void ReleaseRules();

    private partial string ResolveProcessName(int pid);
}
