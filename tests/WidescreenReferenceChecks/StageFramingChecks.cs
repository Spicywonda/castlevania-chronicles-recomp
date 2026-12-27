using Chronicles;
using Recompiled;
using RecompOne.Runtime.Context;
using RecompOne.Runtime.Hle;
using RecompOne.Runtime.Memory;

static class StageFramingChecks
{
    public static void Run()
    {
        const uint bg=0x80010000, table=0x80011000, map=0x80012000, tiles=0x80013000,
            ot=0x80015008, packet=0x80016000;
        var m=new PSMemory();
        Widescreen.Enabled=true;
        Display.WideAspect=16f/9f;
        m.WriteU8(0x80059286,15);
        m.WriteU32(bg+16,0x808080); m.WriteU32(bg+20,map);
        m.WriteU16(map+2,32); m.WriteU32(map+8,tiles);
        m.WriteU32(table+4,ot-8);
        for(uint i=0;i<32*12;i++){
            m.WriteU16(tiles+i*8,(ushort)(1+i));
            m.WriteU16(tiles+i*8+4,(ushort)(i%4));
            m.WriteU16(tiles+i*8+6,4);
        }
        int cases=0;
        var covered=new bool[342];
        for(byte stage=0;stage<8;stage++)
        foreach(int origin in new[]{0,512})
        foreach(int camera in new[]{0,1,20,42,43,44,63,64,127,256,724,725,726,750,767,768})
        foreach(int mode in new[]{31,32,0})
        {
            m.WriteU8(0x800592C4,stage);
            m.WriteU32(0x80059300,(uint)origin);
            m.WriteU32(0x80059308,(uint)origin+1024);
            m.WriteU16(0x80059248,(ushort)(origin+camera));
            m.WriteU16(bg+12,(ushort)camera);
            m.WriteU16(bg+14,(ushort)(mode==0?96:0));
            m.WriteU16(map+4,(ushort)(mode==0?4:12));
            m.WriteU32(ot,0xffffff); m.WriteU32(0x80097ca8,packet);
            var c=new CpuContext{A0=bg,A1=table,A2=2,A3=28,RA=0x80101670,SP=0x801ff000};
            using(WorldViewport.Begin(m))
            using(WorldViewport.Begin(m))
            {
                if(mode==0) StageLayers.Translucent(c,m);
                else if(mode==31) CastlevaniaChronicles_main.func_8004E480(c,m);
                else CastlevaniaChronicles_main.func_8004E8B8(c,m);
            }
            Array.Clear(covered);
            int nodes=0;
            for(uint p=m.ReadU32(ot)&0xffffff;p!=0xffffff;p=m.ReadU32(p)&0xffffff)
            {
                if(++nodes>150) throw new Exception("Bad OT chain");
                int x=Math.Min((short)m.ReadU16(p+8),(short)m.ReadU16(p+16));
                int y=Math.Min((short)m.ReadU16(p+10),(short)m.ReadU16(p+26));
                int world=x+Math.Clamp(camera,43,725);
                if(world<0 || world>=1024 || (world&31)!=0)
                    throw new Exception($"Wrapped or shifted twice: {stage}/{camera}/{mode}/{x}");
                if(mode==0 && (m.ReadU8(p+7)!=0x2e ||
                    m.ReadU16(p+12)!=1+world/32+32*((3+y/32)%4)))
                    throw new Exception($"Wrong translucent row: {camera}/{x}/{y}");
                if(y==0) for(int j=Math.Max(x,-43);j<Math.Min(x+32,299);j++) covered[j+43]=true;
            }
            if(covered.Contains(false)) throw new Exception($"Gap: {stage}/{origin}/{camera}/{mode}");
            if(m.ReadU16(0x80059248)!=origin+camera) throw new Exception("Camera changed");
            cases++;
        }
        Console.WriteLine($"PASS {cases} stage-edge renders cover all 342 columns with original camera and correct translucent wrap");
    }
}
