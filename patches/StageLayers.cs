using RecompOne.Runtime.Context;
using RecompOne.Runtime.Memory;
using Main = Recompiled.CastlevaniaChronicles_main;

namespace Chronicles;

public static class StageLayers
{
    public static void DrawActor(CpuContext c, IMemory m, Action<CpuContext,IMemory> draw)
    {
        uint actor = c.A1;
        int x = (int)m.ReadU32(actor + 0x58) / 256 - (short)m.ReadU16(0x80059248);
        if (x is > -16 and < 288 || !Widescreen.CanExtend(m))
        {
            draw(c,m);
            return;
        }
        uint sp = c.SP;
        c.SP -= 0xD0;
        try
        {
            c.A1 = c.SP + 0x18;
            for (uint i=0; i<0xB4; i+=4) m.WriteU32(c.A1+i, m.ReadU32(actor+i));
            draw(c,m);
        }
        finally { c.SP = sp; c.A1 = actor; }
    }

    public static void Translucent(CpuContext c, IMemory m)
    {
        using var scope = WorldViewport.Begin(m);
        TileMargins.BeforeTranslucent(c,m);
        Main.func_8004E694(c,m);
        TileMargins.After(c,m);
    }

    public static void Background(CpuContext c, IMemory m)
    {
        using var scope = WorldViewport.Begin(m);
        Widescreen.BeforeBackground(c,m);
        try { Main.GsSortBg(c,m); }
        finally { Widescreen.AfterBackground(c,m); }
    }
}
