using RecompOne.Runtime.Context;
using RecompOne.Runtime.Host;
using ImGuiNET;
using System.Numerics;
using RecompOne.Runtime.Memory;
using Page = Chronicles.DesktopMenus.Page;

namespace Chronicles;

public static partial class DesktopMenus
{
    const uint Cursor = 0x80059287;
    static int allowed;
    static int activation = -1;
    static int confirmAt;

    static int selectedRow;
    static Page selectedPage;
    static int Token(Page page,int row) => ((int)page << 8) | row;

    static int ListHit(Page page,float x,float y)
    {
        if (x<0 || x>=320 || y<0 || y>=240) return -1;
        int Rows(int top,int step,int count,int height,int left=14,int right=306)
        {
            float dy=y-top;
            return x>=left && x<right && dy>=0 && dy<step*count && dy%step<height ? (int)(dy/step) : -1;
        }
        if (page==Page.Letters) return NameHit(x,y);
        if (page==Page.Records && y>=106 && y<135)
            return x<30 ? 0 : x>=290 ? 1 : -1;
        if (page==Page.Position && y>=196 && y<218 && x>=60 && x<260)
            return (int)((x-60)/40);
        switch(page)
        {
            case Page.SaveList: return Rows(52,24,7,20);
            case Page.EmptySlot: case Page.DeleteSlot: return Rows(52,24,3,20);
            case Page.TimeAttack: return Rows(68,24,3,20);
            case Page.LoadDialog: case Page.SaveDialog: case Page.Overwrite:
                return Rows(144,16,2,16,106,214);
            case Page.LoadLower: case Page.SaveLower: return Rows(160,16,2,16,106,214);
            case Page.Continue: return Rows(100,24,3,20,69,252);
            case Page.Mode: return Rows(142,16,3,16,72,248);
            case Page.TwoChoices: return Rows(158,16,2,16,72,248);
            case Page.Settings: return Rows(76,40,2,30,32,288);
            case Page.Extras: return Rows(92,32,2,25,60,260);
            case Page.Artwork:
                if (x<24 || x>=304 || y<32 || y>=192 || (x-24)%40>=32 || (y-32)%40>=32) return -1;
                return (int)((y-32)/40)*7+(int)((x-24)/40);
            case Page.Bonus:
                return y>=88 && y<104 ? 0 : y>=104 && y<120 ? 1 : y>=128 && y<144 ? 2 : -1;
            case Page.Choices:
                if (y>=176 && y<201 && x>=130 && x<190) return 6;
                int line=y>=48 && y<73 ? 0 : y>=112 && y<137 ? 1 : y>=144 && y<169 ? 2 : -1;
                return line<0 || x<24 || x>=296 ? -1 : line*2+(x<160 ? 0 : 1);
            default: return -1;
        }
    }

    public static int EnabledRows(IMemory m,Page page)
    {
        if (page==Page.Artwork) return (1<<Math.Min(28,(int)m.ReadU8(0x8006E461)))-1;
        if (page is not (Page.SaveList or Page.EmptySlot or Page.DeleteSlot or Page.TimeAttack)) return -1;
        int used=0;
        uint start=0x8006E46Au+48u*m.ReadU8(0x80059243);
        for(int i=0;i<3;i++) if(m.ReadU8(start+16u*(uint)i)!=0) used|=1<<i;
        return page switch {
            Page.EmptySlot => 7 ^ used,
            Page.SaveList => used | (used==7 ? 0 : 8) | (used==0 ? 0 : 16) | 96,
            _ => used
        };
    }

    static Page Resolve(Page page,CpuContext cpu) => page switch {
        Page.LoadDialog when cpu.S3==4 => Page.LoadLower,
        Page.SaveDialog when cpu.S3==4 => Page.SaveLower,
        _ => page
    };

    public static void BeginList(CpuContext cpu,IMemory m,Page kind,int confirm)
    {
        Page page=Resolve(kind,cpu);
        int mask=EnabledRows(m,page);
        Volatile.Write(ref allowed,mask);
        if (page==Page.Letters)
        {
            BeginName(m,confirm);
            return;
        }
        int hover=Focus(page);
        int click=Interlocked.Exchange(ref activation,-1);
        confirmAt=0;
        bool clicked=click>=0 && (click>>8)==(int)page;
        int row=clicked ? click&255 : hover;
        if (row<0 || row>=28 || (mask&(1<<row))==0) return;
        if (page is Page.Position or Page.Records)
        {
            if (!clicked) return;
            confirm=page==Page.Records ? (row==0 ? 0x66B0 : 0x66E4) :
                row switch {0=>0xC2A4,1=>0xC244,2=>0xC274,3=>0xC2D0,_=>0xC330};
        }
        else if (page==Page.Artwork)
        {
            m.WriteU8(0x8011E258,(byte)(row%7));
            m.WriteU8(0x8011E259,(byte)(row/7));
        }
        else if (IsDialog(page)) cpu.S4=(uint)row;
        else m.WriteU8(Cursor,(byte)row);
        if (!clicked) return;
        if (page==Page.Settings && row==1) confirm=0x44BC;
        selectedRow=row;
        selectedPage=page;
        confirmAt=confirm;
    }

    static bool IsDialog(Page page) => page is Page.LoadDialog or Page.LoadLower or Page.SaveDialog or Page.SaveLower or Page.Overwrite;

    public static void ConfirmList(CpuContext cpu,IMemory m,int address)
    {
        if (address is 0x5AA8 or 0x5AE0 or 0x5B18 or 0x5B84 or 0x5B94)
            cpu.V0=0;
        if (address!=confirmAt) return;
        confirmAt=0;
        if (selectedPage is Page.Letters or Page.Position or Page.Records) { cpu.V0=1; return; }
        int current=IsDialog(selectedPage) ? (int)cpu.S4 :
            selectedPage==Page.Artwork ? m.ReadU8(0x8011E258)+7*m.ReadU8(0x8011E259) : m.ReadU8(Cursor);
        if(current==selectedRow && (EnabledRows(m,selectedPage)&(1<<current))!=0) cpu.V0=1;
    }

    static void DrawTools(Page page,Vector2 mouse)
    {
        var list=ImGui.GetForegroundDrawList();
        var size=InputManager.OutputSize/new Vector2(320,240);
        if (size.X<=0 || size.Y<=0) return;
        Vector2 P(float x,float y)=>InputManager.OutputPosition+new Vector2(x,y)*size;
        void Button(int index,float x,float y,float w,float h,string label)
        {
            bool hover=index>=0 && ListHit(page,mouse.X,mouse.Y)==index;
            list.AddRectFilled(P(x+0.6f,y+0.6f),P(x+w-0.6f,y+h-0.6f),hover ? 0xff37268a : 0xf4251821,3);
            float font=Math.Min(10*size.Y,(w-3)*size.X*ImGui.GetFontSize()/ImGui.CalcTextSize(label).X);
            var pos=P(x+w/2,y+h/2)-ImGui.CalcTextSize(label)*(font/ImGui.GetFontSize()/2);
            list.AddText(ImGui.GetFont(),font,pos,hover?0xffffffff:0xffa8cff2,label);
        }
        if (page==Page.DeleteSlot) Button(-1,55,211,210,17,"Double-click a name to delete");
        if (page==Page.Records) { Button(0,0,106,30,29,"<"); Button(1,290,106,30,29,">"); }
        if (page==Page.Position)
            for(int i=0;i<5;i++) Button(i,60+i*40,196,40,22,i switch {0=>"Left",1=>"Up",2=>"Down",3=>"Right",_=>"OK"});
    }
}
