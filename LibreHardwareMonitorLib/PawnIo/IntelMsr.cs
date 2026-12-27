using LibreHardwareMonitor.Hardware;

namespace LibreHardwareMonitor.PawnIo;

public class IntelMsr
{
    private readonly PawnIo _pawnIO = PawnIo.LoadModuleFromResource(typeof(IntelMsr).Assembly, $"{nameof(LibreHardwareMonitor)}.Resources.PawnIo.IntelMSR.bin");

    public bool ReadMsr(uint index, out ulong value)
    {
        value = (ulong)_pawnIO.ExecuteSingle("ioctl_read_msr", [index]);
        return true;
    }

    public bool ReadMsr(uint index, out uint eax, out uint edx)
    {
        long value = _pawnIO.ExecuteSingle("ioctl_read_msr", [index]);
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

    public bool WriteMsr(uint index, ulong value)
    {
        _pawnIO.ExecuteVoid("ioctl_write_msr", [index, (long)value]);
        return true;
    }

    public bool WriteMsr(uint index, uint eax, uint edx)
    {
        ulong value = ((ulong)edx << 32) | eax;
        return WriteMsr(index, value);
    }

    public bool WriteMsr(uint index, ulong value, GroupAffinity affinity)
    {
        GroupAffinity previousAffinity = ThreadAffinity.Set(affinity);
        bool result = WriteMsr(index, value);
        ThreadAffinity.Set(previousAffinity);
        return result;
    }

    public bool IsLoaded => _pawnIO.IsLoaded;

    public void Close() => _pawnIO.Close();
}
