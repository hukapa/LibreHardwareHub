// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using LibreHardwareMonitor.Hardware;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Network card: speed and traffic of the adapter in use.</summary>
public sealed class NetworkBentoCard : BentoCardBase
{
    public NetworkBentoCard() : base(L("Rede"), HardwareType.Network)
    {
    }

    /// <summary>
    /// The adapter that moved the most data (any of them before there is traffic). Adding them all up would count the same
    /// traffic twice (virtual adapters).
    /// </summary>
    public static IHardware MainAdapter(IList<IHardware> hardware)
    {
        IHardware main = null;
        float most = -1f;
        foreach (IHardware hw in hardware)
        {
            if (hw.HardwareType != HardwareType.Network)
                continue;

            float total = Traffic(hw);
            if (total > most)
                (main, most) = (hw, total);
        }

        return main;
    }

    /// <summary>Bytes an adapter moved since the PC was turned on.</summary>
    public static float Traffic(IHardware adapter) => Bytes(adapter, "Data Downloaded").GetValueOrDefault() + Bytes(adapter, "Data Uploaded").GetValueOrDefault();

    public override void UpdateSensors(IHardware adapter, IList<IHardware> all)
    {
        BeginUpdate(adapter);

        SetFigures(Speed(L("A receber"), "Download"), Speed(L("A enviar"), "Upload"));
        AddRow(L("Recebido desde que o PC ligou"), Data("Data Downloaded"));
        AddRow(L("Enviado desde que o PC ligou"), Data("Data Uploaded"));
        AddRow(L("Máximo a receber"), Peak("Download"));
        AddRow(L("Máximo a enviar"), Peak("Upload"));

        string Data(string name) => Bytes(adapter, name) is float bytes ? UnitManager.BytesToString(bytes) : null;

        // Highest speed since the application started.
        string Peak(string name) => SensorLookup.Find(adapter, SensorType.Throughput, name)?.Max is float max ? SensorLookup.FormatThroughput(max) : null;

        Figure Speed(string label, string name)
        {
            string[] text = SensorLookup.FormatThroughput(SensorLookup.Find(adapter, SensorType.Throughput, name)?.Value ?? 0f).Split(' ');
            return new Figure(label, text[0], text[1]);
        }
    }

    private static float? Bytes(IHardware adapter, string name) => SensorLookup.Find(adapter, SensorType.Data, name)?.Value;
}
