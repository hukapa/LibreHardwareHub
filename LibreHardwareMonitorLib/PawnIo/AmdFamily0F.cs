using LibreHardwareMonitor.Hardware;

namespace LibreHardwareMonitor.PawnIo;

public class AmdFamily0F
{
    private readonly PawnIo _pawnIO = PawnIo.LoadModuleFromResource(typeof(AmdFamily0F).Assembly, $"{nameof(LibreHardwareMonitor)}.Resources.PawnIo.AMDFamily0F.bin");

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

    public uint GetThermtrip(int cpuIndex, uint coreIndex)
    {
        return (uint)_pawnIO.ExecuteSingle("ioctl_get_thermtrip", [cpuIndex, coreIndex]);
    }

    public void Close() => _pawnIO.Close();
}
