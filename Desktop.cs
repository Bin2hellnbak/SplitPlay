using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace SplitPlay;

record Game(nint Handle, int Pid, string Title, long Started)
{
    public override string ToString() => $"{Pid}  ·  {Title}";
}
record Display(string Name, Box Area, Box Full);
record struct Box(int X, int Y, int Width, int Height)
{
    public const int MaxPlayers=32;

    // Split at integer boundaries, giving shorter rows the remaining width.
    public Box Cell(int slot,int count)
    {
        if(slot<0 || slot>=count) throw new ArgumentOutOfRangeException(nameof(slot));
        if(count==1) return this;
        if(count==2) return Part(Width>=Height?1+slot:3+slot);
        if(count==3 && Width>=Height) return Part(slot switch {0=>1,1=>6,_=>8});
        int rows=Math.Clamp((int)Math.Round(Math.Sqrt(count*Height*1.6/Width)),1,count);
        int small=count/rows, extra=count%rows;
        int row=slot<(small+1)*extra ? slot/(small+1) : extra+(slot-(small+1)*extra)/small;
        int cols=small+(row<extra?1:0);
        int col=slot-row*small-Math.Min(row,extra);
        int left=Width*col/cols, top=Height*row/rows;
        return new(X+left,Y+top,Width*(col+1)/cols-left,Height*(row+1)/rows-top);
    }
    public static int MonitorFor(int player,int players,int monitors) =>
        player*Math.Min(players,monitors)/players;
    public Box Part(int index)
    {
        int l=Width/2, t=Height/2;
        return index switch {
            1 => new(X,Y,l,Height), 2 => new(X+l,Y,Width-l,Height),
            3 => new(X,Y,Width,t), 4 => new(X,Y+t,Width,Height-t),
            5 => new(X,Y,l,t), 6 => new(X+l,Y,Width-l,t),
            7 => new(X,Y+t,l,Height-t), 8 => new(X+l,Y+t,Width-l,Height-t),
            _ => this
        };
    }
    public bool Overlaps(Box b) => X<b.X+b.Width && X+Width>b.X && Y<b.Y+b.Height && Y+Height>b.Y;
}

static class Desktop
{
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int L,T,R,B; public Box Box => new(L,T,R-L,B-T); }
    [StructLayout(LayoutKind.Sequential)]
    struct Placement { public int Size,Flags,Show,MinX,MinY,MaxX,MaxY; public Rect Normal; }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Monitor {
        public int Size;
        public Rect Screen,Work;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
    }
    delegate bool MonitorProc(nint m,nint dc,nint rect,nint data);
    delegate bool WindowProc(nint h,nint data);
    const string U="user32.dll";
    [DllImport(U)] static extern bool EnumDisplayMonitors(nint dc,nint rect,MonitorProc proc,nint data);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(nint m,ref Monitor info);
    [DllImport(U)] static extern bool EnumWindows(WindowProc proc,nint data);
    [DllImport(U)] static extern bool IsWindowVisible(nint h);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetWindowText(nint h,StringBuilder s,int length);
    [DllImport(U,CharSet=CharSet.Unicode)] static extern int GetClassName(nint h,StringBuilder s,int length);
    [DllImport(U)] static extern uint GetWindowThreadProcessId(nint h,out int pid);
    [DllImport(U)] static extern bool GetWindowPlacement(nint h,ref Placement p);
    [DllImport(U)] static extern bool SetWindowPlacement(nint h,ref Placement p);
    [DllImport(U,EntryPoint="GetWindowLongW")] static extern int Style(nint h,int index);
    [DllImport(U,EntryPoint="SetWindowLongW",SetLastError=true)] static extern int SetStyle(nint h,int index,int value);
    [DllImport(U)] static extern bool SetWindowPos(nint h,nint after,int x,int y,int w,int height,uint flags);
    [DllImport(U)] static extern bool ShowWindow(nint h,int mode);
    [DllImport(U)] static extern bool IsIconic(nint h);
    [DllImport(U)] static extern bool IsZoomed(nint h);
    [DllImport(U)] static extern bool SetForegroundWindow(nint h);
    [DllImport(U)] internal static extern nint GetForegroundWindow();
    [DllImport(U)] static extern bool GetWindowRect(nint h,out Rect r);
    [DllImport(U,EntryPoint="PostMessageW")] static extern bool PostMessage(nint h,uint message,nint key,nint data);
    [DllImport(U)] static extern nint WindowFromPoint(System.Drawing.Point point);
    static readonly Dictionary<Game,(Placement Place,int Style,bool Topmost)> saved=new();
    static readonly Dictionary<nint,Game> fullscreen=new();
    static readonly Dictionary<nint,Box> covered=new();
    static bool raised;
    internal static bool Topmost(nint h)=>(Style(h,-20)&8)!=0;
    static bool SetLayer(nint h,bool above)=>SetWindowPos(h,above?-1:-2,0,0,0,0,0x213);
    const int captionOrSizingFrame=0x00C40000;
    static bool Toggle(Game game,int key)
    {
        // Deliver the key only to this HWND. F11 has scan code 0x57.
        return Valid(game) && key==0x7A &&
            PostMessage(game.Handle,0x100,key,0x00570001) &&
            PostMessage(game.Handle,0x101,key,unchecked((int)0xC0570001));
    }

    public static async Task Prepare(Game g,int? key,CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        if(!Valid(g)) throw new Exception("Game closed. Refresh your windows.");
        var h=g.Handle;
        if(key==null || (Style(h,-16)&captionOrSizingFrame)!=0) return;
        if(IsIconic(h)) ShowWindow(h,9);
        await Task.Delay(100,cancel);
        if(!Valid(g)) throw new Exception("Game closed while preparing the layout.");
        if((Style(h,-16)&captionOrSizingFrame)!=0) return;
        // A frameless window smaller than a display is already windowed.
        if(GetWindowRect(h,out var r) && !Displays().Any(d=>d.Full==r.Box)) return;
        if(!Toggle(g,key.Value)) throw new Exception($"Couldn't switch game {g.Pid} automatically. Press F11 in that game and retry.");
        fullscreen[h]=g;
        for(int i=0;i<60;i++) {
            await Task.Delay(75,cancel);
            if(!Valid(g)) throw new Exception("A game closed during the fullscreen switch.");
            if((Style(h,-16)&captionOrSizingFrame)==0) continue;
            await Task.Delay(180,cancel);
            if((Style(h,-16)&captionOrSizingFrame)!=0) return;
        }
        throw new Exception($"Game {g.Pid} didn't switch to windowed mode. Check its fullscreen key or press F11 and retry.");
    }

    internal static bool OwnsPoint(Game g,int x,int y)=>WindowFromPoint(new(x,y))==g.Handle;
    // Keep the group above the taskbar during play, without trapping Alt+Tab.
    static Process? guard;
    static Process? recovery;
    static void RememberWindow(Game g,Placement p,int style,bool topmost)
    {
        recovery??=Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"SplitPlay.Taskbar.exe"),"--restore-windows"){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true
        }) ?? throw new Exception("Window recovery unavailable.");
        var item=new RecoveryWindow(g.Handle,g.Pid,g.Started,style,topmost,p.Show,p.Flags,p.MinX,p.MinY,p.MaxX,p.MaxY,
            p.Normal.L,p.Normal.T,p.Normal.R,p.Normal.B);
        recovery.StandardInput.WriteLine(System.Text.Json.JsonSerializer.Serialize(item));
        recovery.StandardInput.Flush();
    }
    internal static void EndRecovery(bool restored)
    {
        if(recovery==null) return;
        try {
            if(restored) recovery.StandardInput.WriteLine("released");
            recovery.StandardInput.Close();
        } catch(IOException) {}
        recovery.Dispose();
        recovery=null;
    }
    static readonly HashSet<nint> bars=[];
    static long nextCheck;
    static void CoverBars(bool playing)
    {
        if(!playing) {
            if(guard==null) return;
            try { guard.StandardInput.Close(); guard.WaitForExit(400); } catch {}
            guard.Dispose();
            guard=null;
            bars.Clear();
            nextCheck=0;
            return;
        }
        if(Environment.TickCount64<nextCheck) return;
        nextCheck=Environment.TickCount64+500;
        var path=Path.Combine(AppContext.BaseDirectory,"SplitPlay.Taskbar.exe");
        if(!File.Exists(path)) return;
        try {
            if(guard==null || guard.HasExited) {
                guard?.Dispose();
                guard=Process.Start(new ProcessStartInfo(path){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
            }
            if(guard==null) return;
            bars.Clear();
            EnumWindows((h,_)=>{
                var cls=new StringBuilder(64);
                GetClassName(h,cls,64);
                if((cls.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") && GetWindowRect(h,out var rect)
                    && covered.Any(p=>p.Value.Overlaps(rect.Box) && IsWindowVisible(p.Key) && !IsIconic(p.Key))) bars.Add(h);
                return true;
            },0);
            guard.StandardInput.WriteLine(string.Join(",",bars));
            guard.StandardInput.Flush();
        } catch { CoverBars(false); }
    }
    public static void UpdateCoverage()
    {
        if(covered.Count==0) return;
        var fg=GetForegroundWindow();
        bool play=saved.Keys.Any(g=>g.Handle==fg && Valid(g));
        foreach(var (g,state) in saved) {
            if(!covered.TryGetValue(g.Handle,out var box) || !Valid(g)) continue;
            if(!play) {
                if(raised && !state.Topmost) SetLayer(g.Handle,false);
                continue;
            }
            if(IsIconic(g.Handle)) continue;
            bool behind=!raised || !Topmost(g.Handle);
            if(!behind) {
                var hit=WindowFromPoint(new(box.X+box.Width/2,box.Y+box.Height-3));
                if(hit!=g.Handle) {
                    var name=new StringBuilder(64);
                    GetClassName(hit,name,64);
                    behind=name.ToString() is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
                }
            }
            if(behind) SetLayer(g.Handle,true);
        }
        CoverBars(play);
        raised=play;
    }
    public static bool Active => saved.Count>0 || fullscreen.Count>0;
    public static bool LostWindow => saved.Keys.Any(g=>!Valid(g));
    public static List<Display> Displays()
    {
        List<Display> list=[];
        EnumDisplayMonitors(0,0,(m,_,_,_)=>{
            Monitor info=new(){Size=Marshal.SizeOf<Monitor>()};
            if(GetMonitorInfo(m,ref info)) list.Add(new(info.Name,info.Work.Box,info.Screen.Box));
            return true;
        },0);
        return list.OrderBy(d=>d.Name).ToList();
    }
    public static List<Game> Games(GameProfile profile)
    {
        List<Game> list=[];
        EnumWindows((h,_)=>{
            if(!IsWindowVisible(h)) return true;
            var s=new StringBuilder(512);
            GetClassName(h,s,512);
            string cls=s.ToString();
            GetWindowText(h,s,512);
            string title=s.ToString();
            if(title.Length==0 || !profile.MatchesWindow(cls,title)) return true;
            GetWindowThreadProcessId(h,out int pid);
            try {
                using var p=Process.GetProcessById(pid);
                if(profile.MatchesProcess(p.ProcessName)) list.Add(new(h,pid,title,p.StartTime.Ticks));
            } catch {}
            return true;
        },0);
        return list.OrderBy(g=>g.Started).ToList();
    }
    internal static bool Valid(Game g) => GetWindowThreadProcessId(g.Handle,out int pid)!=0 && pid==g.Pid;
    public static bool Focus(Game g)
    {
        if(!Valid(g)) return false;
        if(IsIconic(g.Handle)) ShowWindow(g.Handle,9);
        return SetForegroundWindow(g.Handle);
    }
    const int frame=0x00CF0000;
    static void ChangeFrame(nint h,int style)
    {
        if(SetStyle(h,-16,style)==0 && Marshal.GetLastWin32Error()!=0)
            throw new Exception("Windows denied the resize. Run both apps at the same privilege level.");
    }
    public static void Arrange(Game g,Box b,bool cover=false)
    {
        nint h=g.Handle;
        if(!Valid(g)) throw new Exception("Game closed. Refresh your windows.");
        if(!saved.Keys.Any(k=>k.Handle==h && k.Pid==g.Pid)) {
            Placement p=new(){Size=Marshal.SizeOf<Placement>()};
            if(!GetWindowPlacement(h,ref p)) throw new Exception("Could not read window position.");
            int original=Style(h,-16);

            bool topmost=Topmost(h);
            RememberWindow(g,p,original,topmost);
            saved.Add(g,(p,original,topmost));
        }
        if(IsZoomed(h)||IsIconic(h)) ShowWindow(h,9);
        ChangeFrame(h,Style(h,-16)&~frame);
        if(cover) { covered[h]=b; raised=true; }
        if(!SetWindowPos(h,cover?-1:0,b.X,b.Y,b.Width,b.Height,0x230))
            throw new Exception("Could not move the game window.");
    }
    public static bool Matches(Game g,Box b) => Valid(g) && GetWindowRect(g.Handle,out var r) && r.Box==b;
    public static bool Restore(Game[]? keepWindowed=null)
    {
        CoverBars(false);
        foreach(var (g,v) in saved.ToArray()) {
            if(Valid(g)) {
                try {
                    if(covered.ContainsKey(g.Handle) && !SetLayer(g.Handle,v.Topmost)) continue;
                    ChangeFrame(g.Handle,(Style(g.Handle,-16)&~frame)|(v.Style&frame));
                    var p=v.Place;
                    if(!SetWindowPlacement(g.Handle,ref p) || !SetWindowPos(g.Handle,0,0,0,0,0,0x37)) continue;
                } catch {continue;}
            }
            covered.Remove(g.Handle);
            saved.Remove(g);
        }
        if(saved.Count==0) EndRecovery(true);
        foreach(var (h,g) in fullscreen.ToArray()) {
            if(keepWindowed?.Any(k=>k.Handle==h && k.Pid==g.Pid)==true || saved.Keys.Any(k=>k.Handle==h)) continue;
            if(Valid(g) && (Style(h,-16)&captionOrSizingFrame)!=0 && !Toggle(g,0x7A)) continue;
            fullscreen.Remove(h);
        }
        return saved.Count==0 && (keepWindowed!=null || fullscreen.Count==0);
    }
}









