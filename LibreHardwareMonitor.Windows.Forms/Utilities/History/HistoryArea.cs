// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>What the statistics are organised by: one card and one detail page each.</summary>
public enum HistoryArea
{
    Cpu,
    Gpu,
    Memory,
    Disk,
    Fans,
    Games
}

/// <summary>Titles and channels of the areas; the first channel is the one an area is summed up by.</summary>
public static class HistoryAreas
{
    public static HistoryArea[] All { get; } = Enum.GetValues<HistoryArea>();

    public static string Title(HistoryArea area) => area switch
    {
        HistoryArea.Cpu => L("Processador"),
        HistoryArea.Gpu => L("Placa gráfica"),
        HistoryArea.Memory => L("Memória"),
        HistoryArea.Disk => L("Disco"),
        HistoryArea.Fans => L("Ventoinhas"),
        _ => L("Jogos")
    };

    public static HistoryChannel[] Channels(HistoryArea area) => area switch
    {
        HistoryArea.Cpu => new[] { HistoryChannel.CpuTemp, HistoryChannel.CpuLoad, HistoryChannel.CpuPower, HistoryChannel.CpuClock },
        HistoryArea.Gpu => new[] { HistoryChannel.GpuTemp, HistoryChannel.GpuHotSpot, HistoryChannel.GpuLoad, HistoryChannel.GpuPower, HistoryChannel.GpuClock, HistoryChannel.VramUsedMb },
        HistoryArea.Memory => new[] { HistoryChannel.CommitPercent, HistoryChannel.RamPercent },
        HistoryArea.Disk => new[] { HistoryChannel.DiskActivity, HistoryChannel.DiskTemp },
        HistoryArea.Fans => new[] { HistoryChannel.FanAvgRpm, HistoryChannel.FanMinRpm },
        _ => new[] { HistoryChannel.Fps, HistoryChannel.OnePercentLow }
    };

    /// <summary>Name of a channel inside its area, where repeating "CPU" or "Disco" adds nothing.</summary>
    public static string ShortName(HistoryChannel channel) => channel switch
    {
        HistoryChannel.CpuTemp or HistoryChannel.GpuTemp or HistoryChannel.DiskTemp => L("Temperatura"),
        HistoryChannel.CpuLoad or HistoryChannel.GpuLoad => L("Carga"),
        HistoryChannel.CpuPower or HistoryChannel.GpuPower => L("Consumo"),
        HistoryChannel.CpuClock or HistoryChannel.GpuClock => L("Frequência"),
        HistoryChannel.GpuHotSpot => "Hot Spot",
        HistoryChannel.VramUsedMb => "VRAM",
        HistoryChannel.CommitPercent => L("Memória comprometida"),
        HistoryChannel.RamPercent => L("RAM em uso"),
        HistoryChannel.DiskActivity => L("Atividade"),
        HistoryChannel.FanAvgRpm => L("Média das ventoinhas"),
        HistoryChannel.FanMinRpm => L("Ventoinha mais lenta"),
        HistoryChannel.OnePercentLow => "1% Low",
        _ => HistoryChannels.Name(channel)
    };

    /// <summary>One sentence on what a channel means, for people who do not live in monitoring tools.</summary>
    public static string Explain(HistoryChannel channel) => channel switch
    {
        HistoryChannel.CpuTemp => L("Temperatura do processador. Até 80 °C sob carga é normal; acima de 85-90 °C pode perder velocidade."),
        HistoryChannel.CpuLoad => L("Percentagem do processador em uso, somando todos os núcleos."),
        HistoryChannel.CpuPower => L("Energia que o processador está a gastar. Mais consumo significa mais calor."),
        HistoryChannel.CpuClock => L("Frequência do núcleo mais rápido em cada momento."),
        HistoryChannel.GpuTemp => L("Temperatura do núcleo da placa gráfica. Até cerca de 80 °C em jogo é normal."),
        HistoryChannel.GpuHotSpot => L("Ponto mais quente da placa gráfica. É normal estar 10 a 25 °C acima do núcleo."),
        HistoryChannel.GpuLoad => L("Percentagem da placa gráfica em uso. Perto de 100 % em jogo é o esperado."),
        HistoryChannel.GpuPower => L("Energia que a placa gráfica está a gastar."),
        HistoryChannel.GpuClock => L("Frequência do núcleo da placa gráfica."),
        HistoryChannel.VramUsedMb => L("Memória da placa gráfica ocupada por jogos e aplicações."),
        HistoryChannel.RamPercent => L("Memória física ocupada."),
        HistoryChannel.CommitPercent => L("Memória prometida às aplicações (RAM mais ficheiro de paginação). Acima de 90 % há risco de bloqueios."),
        HistoryChannel.DiskTemp => L("Temperatura do disco. Leituras de 0 °C (disco a acordar) são ignoradas."),
        HistoryChannel.DiskActivity => L("Tempo em que o disco esteve ocupado. Picos curtos são normais."),
        HistoryChannel.FanMinRpm => L("Rotação da ventoinha mais lenta entre as ligadas à motherboard."),
        HistoryChannel.FanAvgRpm => L("Rotação média das ventoinhas ligadas à motherboard."),
        HistoryChannel.Fps => L("Imagens por segundo. Medidas sozinhas nos jogos em ecrã inteiro; nos jogos em janela, só com o Overlay HUD ligado."),
        _ => L("FPS nos piores momentos. Quanto mais perto dos FPS médios, mais fluido é o jogo.")
    };
}
