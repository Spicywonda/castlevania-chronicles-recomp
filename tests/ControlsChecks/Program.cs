using Chronicles;
using ImGuiNET;
using RecompOne.Runtime.Memory;
using RecompOne.Runtime.Context;
using RecompOne.Runtime.Config;
using RecompOne.Runtime.Host.Window;
var originalDirectory=Environment.CurrentDirectory;
var scratch=Path.Combine(Path.GetTempPath(),"chronicles-controls-"+Guid.NewGuid());
Directory.CreateDirectory(scratch);
try {
    Environment.CurrentDirectory=scratch;
    ConfigManager.Load();
    ConfigManager.Game.Keys.Cross="Space";
    ConfigManager.Game.Keys.Square="J";
    ConfigManager.Game.Pad.Cross=[2,100];
    ConfigManager.Game.PadAnalog.Square=[3];
    ConfigManager.Game.Keys2.Cross="K";
    ConfigManager.SaveGame();
    ConfigManager.Game.Keys.Cross="Z";
    ConfigManager.Game.Pad.Cross=[0];
    ConfigManager.Load();
    if(ConfigManager.Game.Keys.Cross!="Space" || ConfigManager.Game.Keys.Square!="J" || ConfigManager.Game.Keys2.Cross!="K") throw new Exception("Keyboard remaps did not persist");
    Console.WriteLine("PASS Keyboard mappings persist across config reload");
    if(!ConfigManager.Game.Pad.Cross.SequenceEqual(new[]{2,100}) || !ConfigManager.Game.PadAnalog.Square.SequenceEqual(new[]{3})) throw new Exception("Controller remaps did not persist");
    Console.WriteLine("PASS Digital and analog controller mappings persist independently");
    ConfigManager.Game.Keys=new KeyBindings();
    ConfigManager.SaveGame();ConfigManager.Load();
    if(ConfigManager.Game.Keys.Cross!="Z" || !ConfigManager.Game.Pad.Cross.SequenceEqual(new[]{2,100})) throw new Exception("Keyboard reset changed controller mappings");
    Console.WriteLine("PASS Resetting keyboard preserves controller bindings");
    Chronicles.Controls.Initialize();Chronicles.Controls.Initialize();
    if(PopupManager.Get<Chronicles.ControlsPopup>()==null) throw new Exception("Controls popup missing");
    Console.WriteLine("PASS Controls popup registered for shared menu");
    var m = new PSMemory();
    var c = new CpuContext { SP = 0x801ff000, S4 = 0x80012000, RA = 0x80012340 };
    RecompOne.Runtime.Runtime.SetContext(c, m);
    m.WriteU32(0x8010f9ec, 1);
    m.WriteU8(0x80059287, 5);
    void Press(uint pad)
    {
        m.WriteU32(0x80059270, pad);
        if (!GameOptions.Handle(m)) throw new Exception("Native menu lost input");
    }
    Press(0x4000); Press(0x4000); Press(0); Press(0x40); Press(0x40);
    if (!GameOptions.Open || GameOptions.Row != 0) throw new Exception("Native entry or hold failed");
    m.WriteU32(0x80097ca8, 0x80030000);
    m.WriteU32(c.S4 + 4, 0x80013000);
    c.A0 = c.S4;
    c.A1 = 7;
    Recompiled.CastlevaniaChronicles_boot.func_8010B7DC(c, m);
    if (c.SP != 0x801ff000 || c.RA != 0x80012340 || m.ReadU32(0x80097ca8) <= 0x80030000 ||
        m.ReadU16(0x80030008) != 32 || m.ReadU16(0x8003000a) != 40 ||
        m.ReadU8(0x80030000 + 13 * 40 + 5) != 0)
        throw new Exception("Native glyph packet, palette or stack mismatch");
    var gui = ImGuiNET.ImGui.CreateContext();
    try
    {
        Widescreen.Enabled = false;
        Press(0); Press(0x2000); Press(0x2000);
        ConfigManager.Load();
        if (!Widescreen.Enabled || !ConfigManager.View.GetBool("Chronicles.Widescreen"))
            throw new Exception("Native widescreen did not persist");
        Press(0); Press(0x8000);
        if (Widescreen.Enabled) throw new Exception("Could not restore 4:3");
    }
    finally { ImGuiNET.ImGui.DestroyContext(gui); }
    void Tap(uint key) { Press(0); Press(key); }
    Tap(0x1000); Tap(0x1000); Tap(0x1000); Tap(0x40);
    if (!GameOptions.InCheats) throw new Exception("CHEATS entry missing");
    for (int i=0; i<4; i++) { Tap(0x40); Tap(0x4000); }
    if (Cheats.EnabledMask != 15) throw new Exception("Cheats failed");
    Tap(0x40);
    if (Cheats.EnabledMask != 0) throw new Exception("Disable all failed");
    Tap(0x20); Tap(0x4000); Tap(0x4000); Tap(0x40);
    if (GameOptions.Open || !GameOptions.Selected) throw new Exception("EXIT did not return");
    Press(0); Press(0x4000);
    if (m.ReadU8(0x80059287) != 6 || GameOptions.Selected) throw new Exception("SPECIAL OPTION lost");
    m.WriteU32(0x80059270, 0); GameOptions.Handle(m);
    Press(0x1000); Press(0); Press(0x800); Press(0); Press(0x20); Press(0); Press(0x1000);
    if (m.ReadU8(0x80059287) != 5 || GameOptions.Selected) throw new Exception("ADJUST DISPLAY lost");
    Console.WriteLine("PASS Native options navigation, font packets, selection color and return");
    var pauseGui = ImGui.CreateContext();
    var io = ImGui.GetIO();
    io.DisplaySize = new System.Numerics.Vector2(960,540);
    io.Fonts.GetTexDataAsRGBA32(out IntPtr pixels, out int width, out int height);
    void RenderPage(string page)
    {
        ImGui.NewFrame();
        PauseMenu.Draw();
        var vertices = ImGui.GetForegroundDrawList().VtxBuffer;
        if (vertices.Size < 1000) throw new Exception("Pause menu failed to render");
        if (Environment.GetEnvironmentVariable("CHRONICLES_TEST_OUTPUT") is string output)
        {
            using var file = new StreamWriter(Path.Combine(output, page + ".txt"));
            for (int i=0; i<vertices.Size; i+=4)
            {
                var a=vertices[i]; var b=vertices[i+2];
                file.WriteLine(FormattableString.Invariant($"{a.pos.X} {a.pos.Y} {b.pos.X} {b.pos.Y} {a.col}"));
            }
        }
        ImGui.Render();
    }
    GameOptions.BeginPause();
    RenderPage("pause");
    uint PauseTap(uint pad) { GameOptions.PauseInput(0); return GameOptions.PauseInput(pad); }
    PauseTap(0x1000); PauseTap(0x1000); PauseTap(0x1000); PauseTap(0x40); PauseTap(0x40);
    RenderPage("cheats");

    if (!GameOptions.Paused || !Cheats.InfiniteHealth || GameOptions.PauseInput(0x40) != 0)
        throw new Exception("Pause toggle failed");
    if (PauseTap(0x20) != 0 || GameOptions.InCheats || PauseTap(0x20) != 0x800)
        throw new Exception("Back and resume failed");
    GameOptions.EndPause();
    if (GameOptions.Paused || !Cheats.InfiniteHealth) throw new Exception("Resume lost settings");
    Cheats.DisableAll();
    Console.WriteLine("PASS Native cheats, disable all, pause and resume");
    if (!BindingMenu.Sony("DualSense Wireless Controller") || !BindingMenu.Sony("Sony PlayStation") ||
        BindingMenu.Sony("Xbox Series X Controller") || BindingMenu.Label(0,true)!="Cross" ||
        BindingMenu.Label(2,false)!="X" || BindingMenu.Label(100,true)!="L2" || BindingMenu.Label(101,false)!="RT")
        throw new Exception("Incorrect controller labels");
    ConfigManager.Game.Pad = new GamepadBindings();
    ConfigManager.Game.PadKind = PadKind.Digital;
    if (!BindingMenu.Assign(0,"X",null) || ConfigManager.Game.Keys.Circle!="Z")
        throw new Exception("Keyboard swap failed");
    BindingMenu.Assign(2,"Mouse:Right",null);
    if (!BindingMenu.Assign(0,null,11)) throw new Exception("Pad swap failed");
    ConfigManager.Load();
    if (ConfigManager.Game.Keys.Square!="Mouse:Right" || ConfigManager.Game.Keys.Cross!="X" ||
        !ConfigManager.Game.Pad.Up.SequenceEqual(new[]{0,104}) || ConfigManager.Game.Pad.Cross.Single()!=11 ||
        ConfigManager.Game.PadAnalog.Square.Single()!=3)
        throw new Exception("Control persistence or isolation failed");
    GameOptions.BeginPause();
    PauseTap(0x1000); PauseTap(0x1000); PauseTap(0x40);
    if (!BindingMenu.Visible || PauseTap(0x800)!=0 || PauseTap(0x20)!=0)
        throw new Exception("Binding capture leaked to pause");
    RenderPage("controls");
    GameOptions.EndPause();
    if (BindingMenu.Visible) throw new Exception("Capture remained after pause");
    ConfigManager.Game.Pad = new GamepadBindings();
    const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
    var editor = typeof(BindingMenu);
    int GlyphCount(bool sony)
    {
        editor.GetField("padMode",flags)!.SetValue(null,true);
        editor.GetField("sony",flags)!.SetValue(null,sony);
        ImGui.NewFrame();
        editor.GetMethod("Paint",flags)!.Invoke(null,new object[]{System.Numerics.Vector2.Zero,1f,-1});
        var count=ImGui.GetForegroundDrawList().VtxBuffer.Size;
        ImGui.Render();
        return count;
    }
    int xbox=GlyphCount(false), ps5=GlyphCount(true);
    if (xbox<1000 || ps5<1000 || xbox==ps5) throw new Exception("Device glyph layout mismatch");
    Console.WriteLine($"PASS Xbox and PlayStation draw lists ({xbox}, {ps5} vertices)");
    DesktopChecks.Run(m);
    NativeListChecks.Run();
    ImGui.DestroyContext(pauseGui);
    Console.WriteLine("PASS Controls rendering, input isolation, labels, swaps and mouse persistence");
    return 0;
} finally { Environment.CurrentDirectory=originalDirectory;Directory.Delete(scratch,true); }
