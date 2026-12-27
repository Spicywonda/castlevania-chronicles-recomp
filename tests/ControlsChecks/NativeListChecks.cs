using Chronicles;
using Pad = RecompOne.Runtime.Hardware.Controller;
using ImGuiNET;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Context;
using RecompOne.Runtime.Memory;
using Page = Chronicles.DesktopMenus.Page;

static class NativeListChecks
{
    public static void Run()
    {
        var m=new PSMemory();
        var cpu=new CpuContext { SP=0x801ff000, GP=0x80080000 };
        const uint slot=0x8006E46A, cursor=0x80059287;
        m.WriteU8(0x80059286,10);
        DesktopMenus.Frame(m);
        InputManager.OutputHovered=true;
        InputManager.OutputPosition=new(94,12);
        InputManager.OutputSize=new(640,480);
        int count=0;
        void Assert(bool ok,string message) { count++; if (!ok) throw new Exception(message); }
        void Point(float x,float y,bool down)
        {
            var io=ImGui.GetIO();
            io.AddMousePosEvent(94+2*x,12+2*y);
            io.AddMouseButtonEvent(0,down);
            ImGui.NewFrame();
            DesktopMenus.Pointer();
            ImGui.Render();
        }
        void Step(Page page)
        {
            cpu.V0=0;
            DesktopMenus.BeginList(cpu,m,page,0x5614);
            DesktopMenus.ConfirmList(cpu,m,0x5614);
        }
        for(int mask=0;mask<8;mask++)
        {
            for(int i=0;i<3;i++) m.WriteU8(slot+16u*(uint)i,(byte)((mask>>i)&1));
            foreach(var page in new[]{Page.SaveList,Page.TimeAttack,Page.EmptySlot,Page.DeleteSlot})
            {
                Step(page);
                Point(0,0,false);
                for(int i=0;i<(page==Page.SaveList ? 7 : 3);i++)
                {
                    bool enabled=i switch { 3=>mask!=7,4=>mask!=0,>=5=>true,
                        _=>((mask&(1<<i))!=0) != (page==Page.EmptySlot) };
                    int y=(page==Page.TimeAttack ? 75 : 59)+24*i;
                    m.WriteU8(cursor,255);
                    Point(72,y,false);
                    Step(page);
                    Assert(m.ReadU8(cursor)==(enabled ? i : 255),$"Hover {page} slot {i} mask {mask}");
                    Point(72,y,true);
                    Step(page);
                    Assert((cpu.V0!=0)==(enabled && page!=Page.DeleteSlot),$"Click {page} slot {i} mask {mask}");
                    Point(72,y,false);
                    Step(page);
                    Assert(cpu.V0==0,"Repeated click");
                }
            }
        }
        Step(Page.SaveList);
        Point(74,81,false);
        Point(74,81,true);
        DesktopMenus.BeginList(cpu,m,Page.SaveList,0x5614);
        m.WriteU8(cursor,2);
        DesktopMenus.ConfirmList(cpu,m,0x5614);
        Assert(cpu.V0==0,"Confirmed a different slot after moving the cursor");
        Point(74,81,false);
        Step(Page.SaveList);
        Point(74,81,true);
        Step(Page.EmptySlot);
        Assert(cpu.V0==0,"Old click crossed into a new page");
        Point(74,81,false);
        cpu.S3=4;
        Step(Page.LoadDialog);
        Point(151,182,true);
        Step(Page.LoadDialog);
        Assert(cpu.S4==1 && cpu.V0==1,"Card dialog selection");
        Point(151,182,false);
        m.WriteU8(0x8006E461,28);
        Step(Page.Artwork);
        Point(272,165,true);
        Step(Page.Artwork);
        Assert(m.ReadU8(0x8011E258)==6 && m.ReadU8(0x8011E259)==3 && cpu.V0==1,"Gallery selection");
        Point(272,165,false);
        const uint phase=0x8010F9AA;
        void ListFrame()
        {
            cpu.A0=phase;
            Recompiled.CastlevaniaChronicles_boot.func_80105568(cpu,m);
        }
        m.WriteU32(0x801002FC+5*4,0x801058A4);
        m.WriteU32(0x801002FC+3*4,0x801057E4);
        ListFrame();
        Point(75,178,false);
        Point(75,178,true);
        ListFrame();
        Assert(m.ReadU8(cursor)==5 && m.ReadU8(0x8006E45A)==1,"Original trigger flip command");
        ListFrame();
        Assert(m.ReadU8(0x8006E45A)==1,"Repeated original command");
        Point(75,178,false);
        m.WriteU8(slot+16,0);
        ListFrame();
        Point(75,130,true);
        ListFrame();
        Assert(m.ReadU8(cursor)==1 && m.ReadU8(phase)==1,"Original name entry selected wrong slot");
        Point(75,130,false);
        void NameFrame()
        {
            cpu.A0=phase;
            cpu.A1=phase;
            Recompiled.CastlevaniaChronicles_boot.func_80105A80(cpu,m);
        }
        const uint index=0x8010F9A8, name=slot+16;
        m.WriteU8(index,0);
        Pad.State=0xffff;
        NameFrame();
        Point(0,0,false);
        Assert(DesktopMenus.Filter(0)==0xffff,"Name leaked game bindings");
        foreach(char c in "a!b ") ImGui.GetIO().AddInputCharacter(c);
        Point(0,0,false);
        NameFrame(); NameFrame(); NameFrame();
        Assert(m.ReadU8(index)==3 && m.ReadU8(name)==65 && m.ReadU8(name+1)==66 && m.ReadU8(name+2)==91,"Typed name");
        void PressName(int button)
        {
            Pad.State=(ushort)~button;
            Point(0,0,false);
            NameFrame();
            Point(0,0,false);
            NameFrame();
            Pad.State=0xffff;
            Point(0,0,false);
            NameFrame();
        }
        PressName(Pad.Circle);
        Assert(m.ReadU8(index)==2,"Held delete");
        PressName(Pad.Down);
        PressName(Pad.Cross);
        Assert(m.ReadU8(index)==3 && m.ReadU8(name+2)=='J',"Pad grid");
        PressName(Pad.Start);
        Assert(m.ReadU8(index)==0 && m.ReadU8(name+7)==91 && m.ReadU8(phase)==0,"Finish with padding");
        Step(Page.SaveList);
        Point(0,0,false);
        NameFrame();
        byte nextSlot=m.ReadU8(slot+32);
        foreach(char c in "abcdefghijk") ImGui.GetIO().AddInputCharacter(c);
        Point(0,0,false);
        for(int i=0;i<8;i++) NameFrame();
        Assert(m.ReadU8(index)==0 && m.ReadU8(name)=='A' && m.ReadU8(name+7)=='H' && m.ReadU8(slot+32)==nextSlot,"Eight character boundary");
        Step(Page.SaveList);
        Point(0,0,false);
        NameFrame();
        Point(0,0,false);
        NameFrame();
        Assert(m.ReadU8(index)==0,"Overflow leaked into another name");
        void KeyPress(ImGuiKey key)
        {
            ImGui.GetIO().AddKeyEvent(key,true);
            Point(0,0,false);
            NameFrame();
            ImGui.GetIO().AddKeyEvent(key,false);
            Point(0,0,false);
        }
        foreach(char c in "xy") ImGui.GetIO().AddInputCharacter(c);
        Point(0,0,false);
        NameFrame(); NameFrame();
        KeyPress(ImGuiKey.Backspace);
        Assert(m.ReadU8(index)==1 && m.ReadU8(name+1)==91,"Backspace");
        KeyPress(ImGuiKey.Enter);
        Assert(m.ReadU8(index)==0 && m.ReadU8(name)=='X' && m.ReadU8(name+7)==91,"Keyboard finish");
        for(byte mode=0;mode<2;mode++)
        for(byte i=0;i<3;i++)
        {
            m.WriteU8(0x80059243,mode);
            m.WriteU8(0x80059286,10);
            uint baseSlot=slot+mode*48u+i*16u;
            m.WriteU8(baseSlot,65);
            m.WriteU8(baseSlot+10,1);
            m.WriteU32(0x801002FC+i*4u,0x80105660);
            m.WriteU8(cursor,(byte)((i+1)%3));
            m.WriteU8(0x80059284,255);
            ListFrame();
            Point(102,61+i*24,true);
            ListFrame();
            Assert(m.ReadU8(0x80059284)==mode*3+i && m.ReadU8(0x80059286)==15,
                $"Native player index mismatch for mode {mode} slot {i}");
            Point(102,61+i*24,false);
        }
        Console.WriteLine($"PASS {count} native mouse checks with all eight slot occupancy patterns");
    }
}
