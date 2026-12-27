using Chronicles;
using Recompiled;
using RecompOne.Runtime.Context;
using RecompOne.Runtime.Hle;
using RecompOne.Runtime.Memory;

static class EnemyEntryChecks
{
    public static void Run()
    {
        const uint actor = 0x8005A848, reject = uint.MaxValue;
        var m = new PSMemory();
        m.WriteU32(0x80059308, 2048);
        m.WriteU32(0x8005930C, 256);
        m.WriteU32(actor + 0x6C, 100 * 256);
        int count = 0;
        void Check(int camera, int x, int delta, uint expected)
        {
            m.WriteU16(0x80059248, (ushort)camera);
            m.WriteU32(actor + 0x68, unchecked((uint)((camera + x) * 256)));
            var c = new CpuContext { A0 = actor, A1 = unchecked((uint)delta), SP = 0x801ff000,
                RA = delta == 0 ? 0x80018F3Cu : 0x80021F40u };
            if (delta == 0) CastlevaniaChronicles_main.func_80027244(c, m);
            else CastlevaniaChronicles_main.func_80026F98(c, m);
            if (c.V0 != expected) throw new Exception($"Entry {camera} x={x} d={delta} wide={Widescreen.Enabled} got {c.V0} expected {expected}");
            count++;
        }
        for (byte stage = 0; stage < 8; stage++)
        {
            m.WriteU8(0x800592C4, stage);
            foreach (bool wide in new[] {false, true})
            {
                Widescreen.Enabled = wide;
                Display.WideAspect = 0;
                m.WriteU8(0x80059286, 8);
                int left = wide ? -75 : -32, right = wide ? 331 : 288;
                Check(512, left, 0, 0);
                Check(512, left - 1, 0, reject);
                Check(512, right, 0, 0);
                Check(512, right + 1, 0, reject);
                Check(0, wide ? 374 : 288, 0, 0);
                Check(1792, wide ? -118 : -32, 0, 0);
                Check(0, -1, 0, reject);
                Display.WideAspect = 16f / 9f;
                m.WriteU8(0x80059286, 15);
                foreach (int step in new[] {1, 2, 4, 8})
                for (int i = -1; i <= step + 1; i++)
                {
                    bool hit = i >= 0 && i <= step;
                    Check(512, right - i, step, hit ? 1u : reject);
                    Check(512, left + i, -step, hit ? 0u : reject);
                }
                if (wide)
                {
                    Check(20, 354, 1, reject);
                    Check(44, 330, 4, 1);
                    Check(44, 329, 4, reject);
                    Check(1748, -74, -4, 0);
                    Check(1748, -73, -4, reject);
                }
            }
        }
        Check(510, 843 - 510, 2, reject);
        Check(509, 843 - 509, -1, reject);
        Check(513, 843 - 513, 4, 1);
        Check(514, 437 - 514, -2, reject);
        Check(515, 437 - 515, 1, reject);
        Check(511, 437 - 511, -4, 0);

        m.WriteU32(0x80059308, 256);
        m.WriteU32(0x8005930C, 2048);
        foreach (bool wide in new[] {false, true})
        {
            Widescreen.Enabled = wide;
            m.WriteU32(actor + 0x6C, 288 * 256);
            Check(0, 100, 1, 1);
            m.WriteU32(actor + 0x6C, 331 * 256);
            Check(0, 100, 1, reject);
        }
        Console.WriteLine($"Passed {count} actor entry checks");
    }
}
