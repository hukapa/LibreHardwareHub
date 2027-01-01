// This Source Code Form is subject to the terms of the Mozilla Public License, v. 2.0.
// If a copy of the MPL was not distributed with this file, You can obtain one at http://mozilla.org/MPL/2.0/.
// Copyright (C) LibreHardwareMonitor and Contributors.
// All Rights Reserved.

using System;
using Windows.Win32;
using Windows.Win32.Devices.DeviceAndDriverInstallation;
using Windows.Win32.Devices.Properties;
using Windows.Win32.Foundation;

namespace LibreHardwareMonitor.Hardware.Gpu;

/// <summary>PCI Express lanes a graphics card is using and the ones it supports, as Windows found them when the PC started.</summary>
/// <param name="Width">Lanes in use; 0 when unknown.</param>
/// <param name="MaxWidth">Lanes the card supports; 0 when unknown.</param>
public readonly record struct PcieLink(uint Width, uint MaxWidth)
{
    /// <summary>
    /// True when the card got four lanes or less and supports more: the slot is the wrong one or the contact is bad.
    /// Eight of sixteen is how many boards share the lanes and makes no difference in practice.
    /// </summary>
    public bool IsNarrow => Width is > 0 and <= 4 && MaxWidth >= 8;

    /// <summary>Reads the link of a card from its PCI instance identifier; the default value when it is not known.</summary>
    internal static PcieLink Read(string instanceId)
    {
        PcieLink link = default;
        if (Software.OperatingSystem.IsUnix || instanceId?.StartsWith(@"PCI\VEN_", StringComparison.OrdinalIgnoreCase) != true)
            return link;

        // Some cards have a switch of their own, and the link of the chip to it is always complete. The one to the slot is the
        // last of the same manufacturer on the way to the processor.
        string vendor = instanceId[..Math.Min(instanceId.Length, 12)];
        while (instanceId?.StartsWith(vendor, StringComparison.OrdinalIgnoreCase) == true && Locate(instanceId) is { } device)
        {
            PcieLink found = new(GetNumber(device, PInvoke.DEVPKEY_PciDevice_CurrentLinkWidth), GetNumber(device, PInvoke.DEVPKEY_PciDevice_MaxLinkWidth));
            if (found.Width > 0)
                link = found;

            instanceId = GetParent(device);
        }

        return link;
    }

    private static unsafe uint? Locate(string instanceId)
    {
        fixed (char* id = instanceId)
            return PInvoke.CM_Locate_DevNode(out uint device, (PWSTR)id, CM_LOCATE_DEVNODE_FLAGS.CM_LOCATE_DEVNODE_NORMAL) == CONFIGRET.CR_SUCCESS ? device : null;
    }

    private static unsafe uint GetNumber(uint device, DEVPROPKEY key)
    {
        uint value = 0;
        uint size = sizeof(uint);
        DEVPROPTYPE type;
        return PInvoke.CM_Get_DevNode_Property(device, &key, &type, (byte*)&value, &size, 0) == CONFIGRET.CR_SUCCESS && type == DEVPROPTYPE.DEVPROP_TYPE_UINT32 ? value : 0;
    }

    private static unsafe string GetParent(uint device)
    {
        const int maxLength = 201; // MAX_DEVICE_ID_LEN and the terminator.
        char* text = stackalloc char[maxLength];
        uint size = maxLength * sizeof(char);
        DEVPROPKEY key = PInvoke.DEVPKEY_Device_Parent;
        DEVPROPTYPE type;
        return PInvoke.CM_Get_DevNode_Property(device, &key, &type, (byte*)text, &size, 0) == CONFIGRET.CR_SUCCESS ? new string(text) : null;
    }
}
