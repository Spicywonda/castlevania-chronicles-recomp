using Chronicles;
using ImGuiNET;
using RecompOne.Runtime.Host;
using RecompOne.Runtime.Memory;
using System.Reflection;
using Silk.NET.Input;
using Pad = RecompOne.Runtime.Hardware.Controller;
using Page = Chronicles.DesktopMenus.Page;

public class FakeDevice : DispatchProxy
{
    public static object Button;
    protected override object Invoke(MethodInfo method, object[] args) =>
        method.Name is "IsKeyPressed" or "IsButtonPressed" && Equals(Button,args[0]);
}

static class DesktopChecks
{
    public static void Run(PSMemory m)
    {
        const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
        var kb=typeof(InputManager).GetField("_keyboard",flags);
        var mouse=typeof(InputManager).GetField("_mouse",flags);
        kb.SetValue(null,DispatchProxy.Create<IKeyboard,FakeDevice>());
        mouse.SetValue(null,DispatchProxy.Create<IMouse,FakeDevice>());
        void Check(object input,int expected)
        {
            FakeDevice.Button=input;
            if (DesktopMenus.Filter(0xffff)!=(ushort)~expected) throw new Exception($"Menu input {input} expected {expected}");
        }
        void Move(float x,float y)
        {
            ImGui.GetIO().AddMousePosEvent(80+x*2,30+y*2);
            ImGui.NewFrame();
            DesktopMenus.Pointer();
            ImGui.Render();
        }
        m.WriteU8(0x80059286,1);
        DesktopMenus.Frame(m);
        InputManager.OutputSize=new(640,480);
        InputManager.OutputPosition=new(80,30);
        InputManager.OutputHovered=true;
        DesktopMenus.Title(m);
        Move(100,150);
        Move(110,182);
        DesktopMenus.Title(m);
        if (m.ReadU8(0x80059287)!=2) throw new Exception("Title hover ignored output offset");
        Check(MouseButton.Left,Pad.Cross);
        Check(MouseButton.Right,Pad.Circle);
        Check(MouseButton.Middle,Pad.Start);
        Check(Key.Enter,Pad.Cross);
        Check(Key.Space,Pad.Cross);
        Check(Key.Escape,Pad.Circle);
        Check(Key.Backspace,Pad.Circle);
        Check(Key.Left,Pad.Left);
        Check(Key.Right,Pad.Right);
        Check(Key.Up,Pad.Up);
        Check(Key.Down,Pad.Down);
        Move(100,195);
        Check(MouseButton.Left,0);
        DesktopMenus.OptionsFocus(false);
        Move(80,52);
        Move(100,99);
        if (DesktopMenus.OptionsFocus(false)!=6) throw new Exception("Recomp option hover");
        for(int i=0;i<6;i++)
            if (DesktopMenus.Hit(Page.Recomp,50,i==5?121:56+12*i)!=i)
                throw new Exception("Pause hit test");
        if(DesktopMenus.Hit(Page.Options,100,115)!=-1 || DesktopMenus.Hit(Page.Cheats,10,56)!=-1)
            throw new Exception("Blank space accepted");
        m.WriteU8(0x80059286,15);
        DesktopMenus.Frame(m);
        if(DesktopMenus.Filter(0xabcd)!=0xabcd) throw new Exception("Changed gameplay binding");
        var keys=RecompOne.Runtime.Config.ConfigManager.Game.Keys;
        string oldCross=keys.Cross;
        keys.Cross="Mouse:Left";
        FakeDevice.Button=null;
        bool originalAspect=Widescreen.Enabled;
        FakeDevice.Button=Key.Enter;
        ushort start=unchecked((ushort)~Pad.Start);
        var previousFilter=InputManager.DesktopMenu;
        InputManager.DesktopMenu=DesktopMenus.Filter;
        var poll=typeof(InputManager).GetMethod("KeyState",flags);
        ushort ReadKeys() => (ushort)poll.Invoke(null,new object[]{kb.GetValue(null),keys});
        if (ReadKeys()!=start) throw new Exception("Gameplay Start lost");
        GameOptions.BeginPause();
        GameOptions.PauseInput(0x800);
        for(int frame=0;frame<12;frame++)
        {
            int buttons=~ReadKeys();
            uint pad=(uint)(((buttons&255)<<8)|((buttons>>8)&255));
            GameOptions.PauseInput(pad);
            if (pad!=0x800 || Widescreen.Enabled!=originalAspect)
                throw new Exception("Held Start became Confirm on Aspect Ratio");
        }
        FakeDevice.Button=null;
        GameOptions.PauseInput(0);
        Move(156,56);
        GameOptions.PauseInput(0);
        FakeDevice.Button=MouseButton.Left;
        ushort jump=unchecked((ushort)~Pad.Cross);
        if (ReadKeys()!=0xffff) throw new Exception("Premature pause confirm");
        var io=ImGui.GetIO();
        io.AddMousePosEvent(220,306);
        io.AddMouseButtonEvent(0,true);
        ImGui.NewFrame(); DesktopMenus.Pointer(); ImGui.Render();
        if (GameOptions.PauseInput(0)!=0x800 || GameOptions.Row!=5)
            throw new Exception("Resume click activated the wrong row");
        GameOptions.EndPause();
        if (Widescreen.Enabled!=originalAspect) throw new Exception("Resume changed aspect ratio");
        if (DesktopMenus.Filter(jump)!=0xffff || DesktopMenus.Filter((ushort)(jump & ~Pad.Left))!=unchecked((ushort)~Pad.Left))
            throw new Exception("Resume leaked jump or swallowed movement");
        FakeDevice.Button=null;
        DesktopMenus.Filter(0xffff);
        io.AddMouseButtonEvent(0,false);
        Move(156,56);
        FakeDevice.Button=MouseButton.Left;
        if (DesktopMenus.Filter(jump)!=jump) throw new Exception("Next click lost");
        FakeDevice.Button=null;
        void ClickAspect(bool wide)
        {
            io.AddMousePosEvent(wide ? 660 : 548,160);
            io.AddMouseButtonEvent(0,true);
            ImGui.NewFrame(); DesktopMenus.Pointer(); ImGui.Render();
            GameOptions.PauseInput(0);
            io.AddMouseButtonEvent(0,false);
            ImGui.NewFrame(); DesktopMenus.Pointer(); ImGui.Render();
            GameOptions.PauseInput(0);
            if (GameOptions.Row!=0 || Widescreen.Enabled!=wide)
                throw new Exception("Explicit mouse aspect choice toggled the wrong way");
        }
        GameOptions.BeginPause();
        GameOptions.PauseInput(0);
        ClickAspect(true); ClickAspect(true); ClickAspect(false); ClickAspect(false);
        io.AddMouseWheelEvent(1,0);
        ImGui.NewFrame(); DesktopMenus.Pointer(); ImGui.Render();
        if (DesktopMenus.Filter(0xffff)!=0xffff) throw new Exception("Trackpad drift activated aspect");
        keys.Cross="Mouse:Middle";
        FakeDevice.Button=MouseButton.Middle;
        Check(MouseButton.Middle,Pad.Start);
        GameOptions.EndPause();
        if (DesktopMenus.Filter(jump)!=0xffff) throw new Exception("Middle resume leaked a jump");
        FakeDevice.Button=null;
        DesktopMenus.Filter(0xffff);
        InputManager.DesktopMenu=previousFilter;
        keys.Cross=oldCross;
        Widescreen.Enabled=originalAspect;
        Console.WriteLine("PASS Held Enter, direct 4:3 and 16:9 selection, trackpad drift and middle click");
        Console.WriteLine("PASS Resume targets clicked row and suppresses held mouse jump until release");
        kb.SetValue(null,null);
        mouse.SetValue(null,null);
        Console.WriteLine("PASS Menu commands, original cursor, scaled hover, blank space and gameplay isolation");
    }
}
