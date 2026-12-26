// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Collections.Generic;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI;
using LibreHardwareMonitor.Windows.Forms.UI.FanControl;
using LibreHardwareMonitor.Windows.Forms.UI.Overlay.Fps;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>
/// Reads one value per <see cref="HistoryChannel" /> from sensors resolved through <see cref="SensorLookup" /> (the same
/// choice the cards and the overlay make). Sensors are resolved again only when the hardware changes or every few
/// dozen samples (they can appear after their hardware); a sample itself only reads values.
/// </summary>
public sealed class TelemetrySampler
{
    private const int RebindSamples = 60;
    private const float DefaultCpuHot = 85f;
    private const float DefaultGpuHot = 83f;

    private readonly List<ISensor> _cpuClocks = new();
    private readonly List<ISensor> _fans = new();
    private readonly Dictionary<ISensor, FanSpinConfirmation> _fanSpin = new();

    private ISensor _cpuTemp, _cpuDistanceToTjMax, _cpuLoad, _cpuPower;
    private ISensor _gpuTemp, _gpuHotSpot, _gpuLoad, _gpuPower, _gpuClock, _vramUsed;
    private ISensor _diskTemp, _diskActivity;
    private int _age = RebindSamples;

    /// <summary>CPU temperature treated as "near the limit": TjMax minus 10 °C when the CPU reports it, otherwise 85 °C.</summary>
    public float CpuHotLimit { get; private set; } = DefaultCpuHot;

    public float GpuHotLimit => DefaultGpuHot;

    public HistoryLimits Limits => new(CpuHotLimit, GpuHotLimit);

    /// <summary>Forces the sensors to be resolved again on the next sample (hardware added or removed).</summary>
    public void Invalidate()
    {
        _age = RebindSamples;
        _fanSpin.Clear();
    }

    /// <summary>Fills <paramref name="values" /> (one per channel, NaN when missing) and the system context.</summary>
    public void Sample(IComputer computer, FpsSnapshot fps, float[] values, ref SampleContext context)
    {
        if (++_age >= RebindSamples)
        {
            Bind(computer);
            _age = 0;
        }

        values[(int)HistoryChannel.CpuTemp] = Read(_cpuTemp);
        values[(int)HistoryChannel.CpuLoad] = Read(_cpuLoad);
        values[(int)HistoryChannel.CpuPower] = Read(_cpuPower);
        values[(int)HistoryChannel.CpuClock] = Peak(_cpuClocks);
        values[(int)HistoryChannel.GpuTemp] = Read(_gpuTemp);
        values[(int)HistoryChannel.GpuHotSpot] = Read(_gpuHotSpot);
        values[(int)HistoryChannel.GpuLoad] = Read(_gpuLoad);
        values[(int)HistoryChannel.GpuPower] = Read(_gpuPower);
        values[(int)HistoryChannel.GpuClock] = Read(_gpuClock);
        values[(int)HistoryChannel.VramUsedMb] = UnitManager.BytesToGigaBytes(_vramUsed?.Value) is float gb ? gb * 1024f : float.NaN;
        values[(int)HistoryChannel.DiskTemp] = Read(_diskTemp);
        values[(int)HistoryChannel.DiskActivity] = Read(_diskActivity);

        SystemProbe.Memory(out float ram, out float commit, out ulong _);
        values[(int)HistoryChannel.RamPercent] = ram;
        values[(int)HistoryChannel.CommitPercent] = commit;

        ReadFans(out float fanMin, out float fanAvg);
        values[(int)HistoryChannel.FanMinRpm] = fanMin;
        values[(int)HistoryChannel.FanAvgRpm] = fanAvg;

        values[(int)HistoryChannel.Fps] = fps.HasData ? fps.Fps : float.NaN;
        values[(int)HistoryChannel.OnePercentLow] = fps.HasData ? fps.OnePercentLow : float.NaN;

        for (int i = 0; i < HistoryChannels.Count; i++)
        {
            if (!HistoryChannels.IsPlausible((HistoryChannel)i, values[i]))
                values[i] = float.NaN;
        }

        // TjMax = temperature + distance; read while both are live, so a CPU without the sensor keeps 85 °C.
        if (_cpuTemp?.Value is float t && _cpuDistanceToTjMax?.Value is float distance && distance > 0)
            CpuHotLimit = Math.Clamp(t + distance - 10f, 75f, 95f);

        context.IdleSeconds = SystemProbe.IdleSeconds();
        context.Power = SystemProbe.PowerSource();
        context.ForegroundPid = SystemProbe.Foreground(out context.Fullscreen);
    }

    private void Bind(IComputer computer)
    {
        IList<IHardware> hardware = computer?.Hardware;

        IHardware cpu = SensorLookup.First(hardware, HardwareType.Cpu);
        _cpuTemp = SensorLookup.CpuTemperature(cpu);
        _cpuDistanceToTjMax = SensorLookup.Find(cpu, SensorType.Temperature, "Distance to TjMax");
        _cpuLoad = SensorLookup.Find(cpu, SensorType.Load, "Total");
        _cpuPower = SensorLookup.FindOrFirst(cpu, SensorType.Power, "Package");
        _cpuClocks.Clear();
        if (cpu != null)
        {
            foreach (ISensor s in cpu.Sensors)
            {
                if (s.SensorType == SensorType.Clock && !SensorLookup.IsBusClock(s))
                    _cpuClocks.Add(s);
            }
        }

        IHardware gpu = SensorLookup.PrimaryGpu(hardware);
        _gpuTemp = SensorLookup.GpuCoreTemperature(gpu);
        _gpuHotSpot = SensorLookup.GpuHotSpotTemperature(gpu);
        _gpuLoad = SensorLookup.GpuCoreLoad(gpu);
        _gpuPower = SensorLookup.FindOrFirst(gpu, SensorType.Power, "Package", "GPU");
        _gpuClock = SensorLookup.GpuCoreClock(gpu);
        _vramUsed = SensorLookup.Find(gpu, SensorType.Data, "Memory Used");

        // The first drive that reports its activity (the system drive is normally the first one detected).
        _diskTemp = _diskActivity = null;
        if (hardware != null)
        {
            foreach (IHardware hw in hardware)
            {
                if (hw.HardwareType != HardwareType.Storage)
                    continue;

                ISensor activity = SensorLookup.Find(hw, SensorType.Load, "Total Activity");
                if (activity == null)
                    continue;

                _diskActivity = activity;
                _diskTemp = SensorLookup.FindOrFirst(hw, SensorType.Temperature);
                break;
            }
        }

        // Board and cooler fans only: GPU fans stop by design at idle, which is not a failure.
        _fans.Clear();
        if (hardware != null)
        {
            foreach (IHardware hw in hardware)
            {
                if (hw.HardwareType is HardwareType.Motherboard or HardwareType.SuperIO or HardwareType.Cooler or HardwareType.EmbeddedController)
                    SensorLookup.Collect(hw, _fans, SensorType.Fan);
            }
        }
    }

    // Minimum over the fans seen spinning since the hardware last changed (a fan that never kept turning is not connected),
    // and the average over the same fans. A fan that stops after having turned shows up as a minimum of 0.
    private void ReadFans(out float min, out float avg)
    {
        min = float.NaN;
        avg = float.NaN;
        double sum = 0;
        int count = 0;
        long now = Environment.TickCount64;
        for (int i = 0; i < _fans.Count; i++)
        {
            ISensor fan = _fans[i];
            if (fan.Value is not float rpm)
                continue;

            if (!_fanSpin.TryGetValue(fan, out FanSpinConfirmation spin))
                _fanSpin[fan] = spin = new FanSpinConfirmation();
            if (!spin.Observe(rpm, now))
                continue;

            if (count == 0 || rpm < min)
                min = rpm;
            sum += rpm;
            count++;
        }

        if (count > 0)
            avg = (float)(sum / count);
    }

    private static float Read(ISensor sensor) => sensor?.Value is float v && !float.IsInfinity(v) ? v : float.NaN;

    private static float Peak(List<ISensor> sensors)
    {
        float peak = float.NaN;
        foreach (ISensor s in sensors)
        {
            if (s.Value is float v && (float.IsNaN(peak) || v > peak))
                peak = v;
        }

        return peak;
    }
}
