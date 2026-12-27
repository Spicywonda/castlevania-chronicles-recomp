using RecompOne.Runtime.Context;
using RecompOne.Runtime.Memory;

namespace Chronicles;

public static class EnemyEntry
{
    private const int Extra = 43;

    public static void Initial(CpuContext c, IMemory m)
    {
        if (c.RA != 0x80018F3C || !Widescreen.Enabled || m.ReadU8(0x800592C4) >= 8) return;
        int x = (int)c.A3 + WorldViewport.ShiftAt(m, (short)m.ReadU16(0x80059248));
        c.A3 = unchecked((uint)(x - Math.Clamp(x - 128, -Extra, Extra)));
    }

    public static void Scroll(CpuContext c, IMemory m)
    {
        if (c.RA != 0x80021F40 || !Widescreen.CanExtend(m) || m.ReadU8(0x80059286) != 15) return;
        int camera = (short)m.ReadU16(0x80059248);
        int delta = (int)c.A1;
        int shift = WorldViewport.ShiftAt(m, camera);
        int previousShift = WorldViewport.ShiftAt(m, camera - delta);
        int travel = delta - shift + previousShift;
        if (travel == 0)
        {
            c.T0 = 128;
            c.A1 = 0;
            return;
        }
        c.T0 = unchecked((uint)((int)c.T0 + shift + (travel < 0 ? Extra : -Extra)));
        c.A1 = unchecked((uint)travel);
    }
}
