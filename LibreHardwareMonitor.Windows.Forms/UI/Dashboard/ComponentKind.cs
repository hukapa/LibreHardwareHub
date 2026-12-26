// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.Utilities.History;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>
/// The parts of a PC as people name them, in the order they are listed. Each one has a single entry in the navigation pane
/// and a single page, however many devices Windows reports for it (memory modules, network adapters, drives).
/// </summary>
public enum ComponentKind
{
    Cpu,
    Gpu,
    Memory,
    Motherboard,
    Storage,
    Network,
    Battery,
    Other
}

internal static class ComponentKinds
{
    public static ComponentKind Of(HardwareType type) => type switch
    {
        HardwareType.Cpu => ComponentKind.Cpu,
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => ComponentKind.Gpu,
        HardwareType.Memory => ComponentKind.Memory,
        HardwareType.Motherboard or HardwareType.SuperIO => ComponentKind.Motherboard,
        HardwareType.Storage => ComponentKind.Storage,
        HardwareType.Network => ComponentKind.Network,
        HardwareType.Battery => ComponentKind.Battery,
        _ => ComponentKind.Other
    };

    public static string Title(this ComponentKind kind) => kind switch
    {
        ComponentKind.Cpu => L("Processador"),
        ComponentKind.Gpu => L("Placa gráfica"),
        ComponentKind.Memory => L("Memória RAM"),
        ComponentKind.Motherboard => L("Placa-mãe"),
        ComponentKind.Storage => L("Discos"),
        ComponentKind.Network => L("Rede"),
        ComponentKind.Battery => L("Bateria"),
        _ => L("Outros dispositivos")
    };

    /// <summary>True when the component has cards of its own; the others only have tables of sensors.</summary>
    public static bool HasCards(this ComponentKind kind) => kind < ComponentKind.Battery;

    /// <summary>The part of the history that tells how the day of the component went; null when none does.</summary>
    public static HistoryArea? Area(this ComponentKind kind) => kind switch
    {
        ComponentKind.Cpu => HistoryArea.Cpu,
        ComponentKind.Gpu => HistoryArea.Gpu,
        ComponentKind.Memory => HistoryArea.Memory,
        ComponentKind.Motherboard => HistoryArea.Fans,
        ComponentKind.Storage => HistoryArea.Disk,
        _ => null
    };
}
