using LibreHardwareMonitor.Hardware;

namespace LibreHardwareMonitor.PawnIo;

public class AmdFamily10
{
    private readonly PawnIo _pawnIo = PawnIo.LoadModuleFromResource(typeof(AmdFamily0F).Assembly, $"{nameof(LibreHardwareMonitor)}.Resources.PawnIo.AMDFamily10.bin");

    public void MeasureTscMultiplier(out long ctrPerTick, out long cofVid)
    {
        long[] result = _pawnIo.Execute("ioctl_measure_tsc_multiplier", [], 2);
        ctrPerTick = result[0];
        cofVid = result[1];
    }

    public bool HaveCstateResidencyInfo()
    {
        try
        {
            ReadCstateResidency();
            return true;
        }
        catch
        {
            // ignored
        }

        return false;
    }

    public byte[] ReadCstateResidency()
    {
        long[] result = _pawnIo.Execute("ioctl_read_cstate_residency", [], 2);
        return [(byte)result[0], (byte)result[1]];
    }

    public uint ReadMiscCtl(int cpu, uint offset)
    {
        return (uint)_pawnIo.ExecuteSingle("ioctl_read_miscctl", [cpu, offset]);
    }

    public uint ReadSmu(uint offset)
    {
        return (uint)_pawnIo.ExecuteSingle("ioctl_read_smu", [offset]);
    }

    public bool ReadMsr(uint index, out uint eax, out uint edx)
    {
        long value = _pawnIo.ExecuteSingle("ioctl_read_msr", [index]);
        eax = (uint)value;
        edx = (uint)(value >> 32);
        return true;
    }

    public bool ReadMsr(uint index, out uint eax, out uint edx, GroupAffinity affinity)
    {
        GroupAffinity previousAffinity = ThreadAffinity.Set(affinity);
        bool result = ReadMsr(index, out eax, out edx);
        ThreadAffinity.Set(previousAffinity);
        return result;
    }

    public void Close() => _pawnIo.Close();
}
