// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using System.Globalization;

namespace LibreHardwareMonitor.Windows.Forms.Utilities.History;

/// <summary>What the user is told about the disk space of the history: how it is kept and how large it can get.</summary>
public static class HistoryStorageText
{
    // Days still being written (today and yesterday) are not compressed.
    private const int LooseDays = 2;

    // A packed day takes a little over half of its size; 60 % leaves room for the names and the incidents.
    private const int PackedPercent = 60;

    private static readonly CultureInfo Pt = CultureInfo.GetCultureInfo("pt-PT");

    public const string HowItWorks =
        "Como funciona: a cada minuto é guardado um resumo. Hoje e ontem ficam como estão; cada dia mais antigo é comprimido " +
        "num ficheiro .zip, para ocupar cerca de metade, numa pasta por mês. Só é apagado o que passar do prazo que escolher nas Definições. Não precisa de fazer nada.";

    /// <summary>Upper bound for <paramref name="days" /> days of data with the application open day and night.</summary>
    public static long MaxBytes(int days)
    {
        long day = TelemetryHistoryService.EstimateBytesPerDay(24);
        return (Math.Min(days, LooseDays) * day) + (Math.Max(0, days - LooseDays) * day * PackedPercent / 100);
    }

    public static string Size(long bytes) => bytes < 1024 * 1024
        ? string.Format(Pt, "{0:F0} KB", bytes / 1024.0)
        : string.Format(Pt, "{0:F1} MB", bytes / (1024.0 * 1024.0));

    /// <summary>How large the history can get with the chosen retention.</summary>
    public static string Limit(int months) => months == TelemetryHistoryService.KeepForever
        ? $"Nada é apagado: cresce no máximo cerca de {Size(MaxBytes(365))} por ano, mesmo com a aplicação sempre aberta"
        : $"Guardando {Months(months)} nunca deve passar de cerca de {Size(MaxBytes(months * 31))}, mesmo com a aplicação sempre aberta";

    public static string Months(int months) => months == 1 ? "1 mês" : $"{months} meses";

    public static string Summary(long sizeOnDisk, int recordedDays, int retentionMonths)
    {
        string now = recordedDays == 0 ? "Ainda não há dias guardados"
            : $"Agora ocupa {Size(sizeOnDisk)}, com {(recordedDays == 1 ? "1 dia guardado" : $"{recordedDays} dias guardados")}";
        return $"{now}. {Limit(retentionMonths)}.";
    }
}
