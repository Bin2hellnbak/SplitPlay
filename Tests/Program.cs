using SplitPlay;

Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
var screens=Desktop.Displays();
Console.WriteLine(string.Join(Environment.NewLine,screens));
var odd=new Box(-1921,-37,1921,1081);
foreach(int[] layout in new int[][] { [1,2],[3,4],[5,6,7,8],[1,6,8] }) {
    var boxes=layout.Select(odd.Part).ToArray();
    if(boxes.Sum(b=>b.Width*b.Height)!=odd.Width*odd.Height ||
       boxes.Any(a=>boxes.Any(b=>a!=b && a.Overlaps(b)))) throw new Exception("Geometry failed");
}
for(int players=2;players<=Box.MaxPlayers;players++) {
    for(int monitors=1;monitors<=6;monitors++) {
        var groups=Enumerable.Range(0,players).GroupBy(i=>Box.MonitorFor(i,players,monitors)).ToArray();
        if(groups.Length!=Math.Min(players,monitors) || groups.Max(g=>g.Count())-groups.Min(g=>g.Count())>1) throw new Exception("Unbalanced monitors");
        foreach(var group in groups)
        foreach(var area in new[]{odd,new Box(30,50,1081,1921),new Box(-300,0,3440,1440)}) {
            var cells=group.Select((_,index)=>area.Cell(index,group.Count())).ToArray();
            if(cells.Sum(b=>b.Width*b.Height)!=area.Width*area.Height ||
               cells.Any(b=>b.Width<=0 || b.Height<=0 || b.X<area.X || b.Y<area.Y || b.X+b.Width>area.X+area.Width || b.Y+b.Height>area.Y+area.Height)
               || cells.Where((a,i)=>cells.Skip(i+1).Any(a.Overlaps)).Any()) throw new Exception($"Invalid grid for {players} players on {monitors} screens");
        }
    }
}
Console.WriteLine("PASS 2-32 players on 1-6 displays");
using Form a=new(){Text="SplitPlay test A"};
using Form b=new(){Text="SplitPlay test B"};
a.Show(); b.Show();
Application.DoEvents();
Game Make(Form f)=>new(f.Handle,Environment.ProcessId,f.Text,System.Diagnostics.Process.GetCurrentProcess().StartTime.Ticks);
var first=Make(a);
var second=Make(b);
var before=(a.Bounds,b.Bounds);
try {
    foreach(var d in screens){
        foreach(int i in new[]{1,3,5}) {
            var x=d.Area.Part(i);
            var y=d.Area.Part(i+1);
            Desktop.Arrange(first,x);
            Desktop.Arrange(second,y);
            Application.DoEvents();
            if(!Desktop.Matches(first,x)||!Desktop.Matches(second,y)) throw new Exception($"Resize failed {a.Bounds} {b.Bounds}");
        }
    }
} finally { Desktop.Restore(); }
Application.DoEvents();
if(before!=(a.Bounds,b.Bounds) || Desktop.Active) throw new Exception($"Restore failed {before} {a.Bounds} {b.Bounds}");
Console.WriteLine("PASS geometry, placement and restore");


void Pump(int ms) {
    var sw=System.Diagnostics.Stopwatch.StartNew();
    while(sw.ElapsedMilliseconds<ms) { Application.DoEvents(); Thread.Sleep(5); }
}
var display=screens.First(d=>d.Full.X==0 && d.Full.Y==0);
var full=display.Full;
bool wasVisible=Shell.Visible();
int presses=0;
a.KeyDown+=(_,e)=>{
    if(e.KeyCode!=Keys.F11) return;
    presses++;
    if(a.FormBorderStyle==FormBorderStyle.None) {
        a.FormBorderStyle=FormBorderStyle.Sizable;
        a.Bounds=before.Item1;
    } else {
        a.FormBorderStyle=FormBorderStyle.None;
        a.Bounds=new Rectangle(full.X,full.Y,full.Width,full.Height);
    }
};
a.FormBorderStyle=FormBorderStyle.None;
a.Bounds=new Rectangle(full.X,full.Y,full.Width,full.Height);
first=Make(a);
Console.WriteLine($"Form {a.Bounds}");
try {
    var task=Desktop.Prepare(first,0x7A,CancellationToken.None);
    for(int i=0;i<120 && !task.IsCompleted;i++) Pump(50);
    if(!task.IsCompleted) throw new Exception("Preparation timeout");
    task.GetAwaiter().GetResult();
    Desktop.Prepare(second,0x7A,CancellationToken.None).GetAwaiter().GetResult();
    if(presses!=1 || a.FormBorderStyle==FormBorderStyle.None) throw new Exception($"F11 transition failed {presses} {a.Bounds}");
    Console.WriteLine("PASS automatic F11 with a fullscreen test window");
    Desktop.Arrange(first,full.Part(1),true);
    Desktop.Arrange(second,full.Part(2),true);
    Desktop.Focus(first);
    Pump(400);
    Desktop.UpdateCoverage();
    Pump(150);
    int wrong=0,downs=0,ups=0;
    a.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.W)wrong++;};
    b.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.W)downs++;};
    b.KeyUp+=(_,e)=>{if(e.KeyCode==Keys.W)ups++;};
    var channel=new Routing.Channel(second,full.Part(2));
    channel.Update(new Routing.State{LY=25000});
    channel.Update(new Routing.State{LY=25000});
    Pump(80);
    channel.Release();
    Pump(80);
    if(wrong!=0 || downs!=1 || ups!=1 || Desktop.GetForegroundWindow()!=first.Handle)
        throw new Exception($"Mapping to second window failed ({wrong},{downs},{ups})");
    Console.WriteLine("PASS simulated stick press and release reached only the background player");
    Pump(450);
    if(wasVisible && Shell.Visible()) throw new Exception("Taskbar guard did not hide the taskbar");
    Console.WriteLine("PASS taskbar guard verified");
    foreach(var (game,part) in new[]{(first,1),(second,2)}) {
        var box=full.Part(part);
        if(!Desktop.Topmost(game.Handle) || !Desktop.OwnsPoint(game,box.X+box.Width/2,box.Y+box.Height-4))
            throw new Exception($"Taskbar still on top at bottom of region {part}, foreground {Desktop.GetForegroundWindow()}, game {game.Handle}");
    }
    Console.WriteLine("PASS both game windows cover taskbar at bottom edge");
    using var other=new Form{Text="SplitPlay focus test"};
    other.Show(); other.Activate();
    Pump(100);
    Desktop.UpdateCoverage();
    Pump(300);
    if(wasVisible && !Shell.Visible()) throw new Exception("Taskbar not restored on Alt+Tab");
    if(Desktop.Topmost(first.Handle)||Desktop.Topmost(second.Handle)) throw new Exception("Focus release failed");
    Desktop.Focus(second);
    Pump(100);
    Desktop.UpdateCoverage();
    if(!Desktop.Topmost(first.Handle)||!Desktop.Topmost(second.Handle)) throw new Exception("Focus return failed");
    Console.WriteLine("PASS release and resume coverage");
} finally { Desktop.Restore(); Pump(200); }
if(presses!=2 || a.FormBorderStyle!=FormBorderStyle.None || Desktop.Topmost(first.Handle)||Desktop.Topmost(second.Handle)) throw new Exception("Fullscreen restoration failed");
Console.WriteLine("PASS original fullscreen and stacking restored");


if(wasVisible && !Shell.Visible()) throw new Exception("Taskbar not restored on exit");
var prior=b.Bounds;
Desktop.Arrange(second,full.Part(2),true);
Desktop.EndRecovery(false);
for(int attempt=0;attempt<30 && (b.Bounds!=prior || Desktop.Topmost(b.Handle));attempt++) Pump(100);
if(b.Bounds!=prior || Desktop.Topmost(b.Handle)) throw new Exception($"Recovery failed {prior} {b.Bounds}");
Console.WriteLine("PASS recovery after lost parent pipe");
Desktop.Restore();
static class Shell
{
    [System.Runtime.InteropServices.DllImport("user32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern nint FindWindow(string cls,string? title);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern bool IsWindowVisible(nint hwnd);
    public static bool Visible()=>IsWindowVisible(FindWindow("Shell_TrayWnd",null));
}

