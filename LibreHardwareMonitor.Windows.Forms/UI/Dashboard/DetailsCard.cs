// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;
using LibreHardwareMonitor.Windows.Forms.UI.Controls;
using LibreHardwareMonitor.Windows.Forms.UI.Statistics;
using LibreHardwareMonitor.Windows.Forms.UI.Themes;

namespace LibreHardwareMonitor.Windows.Forms.UI.Dashboard;

/// <summary>Plain list of facts about a component that are not readings: the installed memory modules, the connection in use.</summary>
public sealed class DetailsCard : ClickableCard, IWrapGridItem
{
    private const int PadLogical = 18;
    private const int TitleLogical = 56;
    private const int RowLogical = 28;

    private List<(string Label, string Value)> _rows = new();

    public DetailsCard()
    {
        Clickable = false;
    }

    public bool FullRow => false;

    public bool IsEmpty => _rows.Count == 0;

    public int HeightForWidth(int width) => LogicalToDeviceUnits(TitleLogical + (_rows.Count * RowLogical) + PadLogical);

    public void SetRows(string title, List<(string Label, string Value)> rows)
    {
        Text = title;
        _rows = rows;
        Invalidate();
    }

    protected override void PaintContent(Graphics g, Theme theme)
    {
        int pad = LogicalToDeviceUnits(PadLogical);
        int row = LogicalToDeviceUnits(RowLogical);
        int y = LogicalToDeviceUnits(TitleLogical);
        TextRenderer.DrawText(g, Text, FluentStyle.UiFontSemibold, new Rectangle(pad, 0, Width - (pad * 2), y), theme.ForegroundColor, TextLeft);
        for (int i = 0; i < _rows.Count; i++)
            DrawDetail(g, theme, new Rectangle(pad, y + (i * row), Width - (pad * 2), row), _rows[i].Label, _rows[i].Value, theme.ForegroundColor);
    }

    /// <summary>One line per memory module: its size and, when it has a sensor, its temperature.</summary>
    public static List<(string Label, string Value)> Modules(IList<IHardware> hardware)
    {
        List<(string, string)> rows = new();
        foreach (IHardware module in hardware)
        {
            if (module.HardwareType != HardwareType.Memory)
                continue;

            string size = UnitManager.BytesToGigaBytes(SensorLookup.Find(module, SensorType.Data, "Capacity")?.Value)?.ToString("0.# GB");
            string temperature = SensorLookup.Find(module, SensorType.Temperature, "DIMM")?.Value?.ToString("0 °C");
            if (size != null || temperature != null)
                rows.Add((module.Name, size != null && temperature != null ? $"{size}  ·  {temperature}" : size ?? temperature));
        }

        return rows;
    }

    /// <summary>What Windows knows about a connection. It asks the system, so it is meant for the thread pool.</summary>
    public static List<(string Label, string Value)> Connection(Identifier adapter)
    {
        List<(string, string)> rows = new();
        try
        {
            NetworkInterface connection = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => new Identifier("nic", n.Id).Equals(adapter));
            if (connection == null)
                return rows;

            IPInterfaceProperties ip = connection.GetIPProperties();
            Add(L("Tipo"), connection.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Ethernet");
            Add(L("Adaptador"), connection.Description);
            Add(L("Velocidade da ligação"), connection.Speed <= 0 ? null : connection.Speed >= 1_000_000_000 ? $"{connection.Speed / 1e9:0.#} Gbps" : $"{connection.Speed / 1e6:0} Mbps");
            Add(L("Endereço IP"), Addresses(ip.UnicastAddresses.Select(a => a.Address)));
            Add("Router", Addresses(ip.GatewayAddresses.Select(a => a.Address)));
            Add(L("Servidores DNS"), Addresses(ip.DnsAddresses));
        }
        catch (NetworkInformationException)
        {
            // The adapter went away meanwhile; whatever was read is still right.
        }

        return rows;

        void Add(string label, string value)
        {
            if (!string.IsNullOrEmpty(value))
                rows.Add((label, value));
        }

        static string Addresses(IEnumerable<System.Net.IPAddress> list) =>
            string.Join(", ", list.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Take(2));
    }
}
