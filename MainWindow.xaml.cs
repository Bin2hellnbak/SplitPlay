using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

using Windows.Gaming.Input;
using Windows.UI;
using Microsoft.UI.Windowing;

namespace SplitPlay;

public sealed partial class MainWindow : Window
{
    static SolidColorBrush Paint(uint rgb)=>new(Color.FromArgb(255,(byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb));
    readonly uint[] colors=[0x76E5C0,0x94ACFF,0xFFBA80,0xE7A3FF,0xF4D67B,0xF795AD,0x77CFF8,0xB3E68B];
    readonly string[] parts=["Whole screen","Left","Right","Top","Bottom","Top left","Top right","Bottom left","Bottom right","Auto grid"];
    class Seat(PlayerSetup saved) {
        public PlayerSetup Saved=>saved;
        public ComboBox Game=new(), Screen=new(), Part=new(), Input=new(), Audio=new();
        public Game? Selected=>Game.SelectedItem as Game;
        public Grid Row=new(){ColumnSpacing=10,Padding=new(12),Background=Paint(0x20232B),CornerRadius=new(9)};
    }
    record Pad(string Id,string Label,RawGameController? Device,int Slot=-1);
    readonly DispatcherTimer mapping=new(){Interval=TimeSpan.FromMilliseconds(16)};
    void StopMapping(){mapping.Stop();Routing.Stop();}
    void ModeChanged()
    {
        bool native=Mode.SelectedIndex==1;
        ControlHelp.Text=Profile.Modes!=null ? (native?"Native mapping sends keyboard and mouse messages. Background input depends on the game.":Profile.Controls) : Profile.SteamId!=null ? (native?"Native mapping uses keyboard and mouse messages. Use In-game controls for built-in split-screen.":Profile.Controls) : native
            ?"Turn controller mods off for every player. SplitPlay maps each Xbox-compatible pad to its assigned window. Mouse look and background keys depend on the game."
            :"Turn controller input off in the keyboard game. In each pad game, choose its controller and turn on Controlify’s Out of Focus Input. SplitPlay does not send duplicate inputs.";
        Scan(true);
        Status.Text=Profile.SteamId!=null?"Choose your player count and launch through Steam.":games.Count<Players?"Start one game per player with any launcher. Running windows appear automatically.":"Select a different game window for each player.";
    }
    readonly List<Seat> seats=[];
    List<Game> games=[];
    List<Display> displays=[];
    List<Pad> pads=[];
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(120)};
    readonly CancellationTokenSource closing=new();
    readonly DispatcherTimer coverage=new(){Interval=TimeSpan.FromMilliseconds(200)};
    bool applying;
    int ticks;
    bool updating;
    int Players=>Count.SelectedIndex+2;
    IEnumerable<Seat> ActiveSeats=>seats.Take(Players);
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetDpiForWindow(nint hwnd);
    public MainWindow()
    {
        InitializeComponent();
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory,"Assets","SplitPlay.ico"));
        var area=DisplayArea.GetFromWindowId(AppWindow.Id,DisplayAreaFallback.Primary).WorkArea;
        double scale=GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this))/96d;
        int w=Math.Min((int)(1160*scale),area.Width);
        int h=Math.Min((int)(840*scale),area.Height);
        AppWindow.MoveAndResize(new(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h));
        if(AppWindow.Presenter is OverlappedPresenter presenter) {
            presenter.PreferredMinimumWidth=800;
            presenter.PreferredMinimumHeight=560;
        }
        Count.ItemsSource=Enumerable.Range(2,Box.MaxPlayers-1).Select(n=>$"{n} players").ToArray();
        Count.SelectedIndex=preferences.Count-2;
        Mode.SelectedIndex=preferences.Mode;
        Full.IsChecked=preferences.CoverTaskbar;
        HorizontalPair.IsEnabled=VerticalPair.IsEnabled=Players==2;
        Plus.IsEnabled=Players<Box.MaxPlayers;
        Minus.IsEnabled=Players>2;
        Minus.Click+=(_,_)=>Count.SelectedIndex--;
        Plus.Click+=(_,_)=>Count.SelectedIndex++;
        for(int i=0;i<Players;i++) AddSeat(i);
        Count.SelectionChanged+=(_,_)=>{
            if(updating || Count.SelectedIndex<0) return;
            Minus.IsEnabled=Players>2;
            Plus.IsEnabled=Players<Box.MaxPlayers;
            int previous=seats.Count;
            while(seats.Count<Players) AddSeat(seats.Count);
            while(seats.Count>Players) {
                Rows.Children.RemoveAt(seats.Count-1);
                seats.RemoveAt(seats.Count-1);
            }
            Scan(true);
            SetPreset(Preset.SelectedIndex==3?3:Players==2?0:2);
            Remember();
            HorizontalPair.IsEnabled=VerticalPair.IsEnabled=Players==2;
            if(Players==previous+1) seats[^1].Row.StartBringIntoView();
            else Roster.ChangeView(null,0,null,true);
        };
        void ResizeRoster()=>Roster.MaxHeight=Math.Max(200,Setup.ActualHeight-540);
        Setup.SizeChanged+=(_,_)=>ResizeRoster();
        ResizeRoster();
        Preset.SelectionChanged+=(_,_)=>{if(!updating && Preset.SelectedIndex>=0) { SetPreset(Preset.SelectedIndex); Remember(); }};
        Full.Click+=(_,_)=>{Draw();Remember();};
        ShowCards();
        ConfigureUpdates();
#if NAVIGATION_TEST
        Library.Loaded+=CheckNavigation;
#endif

        timer.Tick+=(_,_)=>{
            if(++ticks%20==0) Scan(false);
            ReadPads();
        };

        coverage.Tick+=(_,_)=>{
            if(applying) return;
            if(Desktop.LostWindow) {
                Reset(Undo,new RoutedEventArgs());
                if(!Desktop.Active) Status.Text="A game closed. Restored the remaining windows.";
                return;
            }
            Desktop.UpdateCoverage();
            if(++soundTick%5==0) ShowAudioStatus();
        };
        Mode.SelectionChanged+=(_,_)=>{if(selected!=null){ModeChanged();Remember();}};
        mapping.Tick+=(_,_)=>{ if(!Routing.Tick()) Status.Text="Pad unavailable or input blocked. Check the connection and reapply."; };
        Closed+=(_,_)=>{closing.Cancel();timer.Stop();coverage.Stop();StopAudio();StopMapping();Desktop.Restore();};
    }
    void AddSeat(int i)
    {
        Seat s=new(preferences.Player(i));
        seats.Add(s);
        void Add(FrameworkElement element,double weight) {
            Grid.SetColumn(element,s.Row.Children.Count);
            s.Row.ColumnDefinitions.Add(new(){Width=weight==0?GridLength.Auto:new(weight,GridUnitType.Star)});
            s.Row.Children.Add(element);
        }
        Add(new TextBlock{Text=$"P{i+1}",Width=40,FontSize=18,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,Foreground=Paint(colors[i%colors.Length]),VerticalAlignment=VerticalAlignment.Center},0);
        foreach(var (combo,title,weight) in new[]{(s.Game,"Game window",2.1),(s.Screen,"Display",1.05),(s.Part,"Region",1.26),(s.Input,"Controls",1.65),(s.Audio,"Audio output",2.1)}) {
            combo.Header=title;
            combo.HorizontalAlignment=HorizontalAlignment.Stretch;
            combo.MinWidth=0;
            Add(combo,weight);
        }
        s.Audio.SelectionChanged+=(_,_)=>SelectAudio(s);
        s.Part.ItemsSource=parts;
        s.Part.SelectionChanged+=Changed;
        s.Screen.SelectionChanged+=Changed;
        s.Input.SelectionChanged+=(_,_)=>{if(!updating && s.Input.SelectedIndex>=0) {
            Status.Text="Apply layout to use your new assignments.";
            if(!Missing(s)) s.Saved.Assign(Mode.SelectedIndex,Choice(s.Input.SelectedIndex));
            Remember();
        }};
        Button focus=new(){Content="Focus",VerticalAlignment=VerticalAlignment.Bottom};
        focus.Click+=(_,_)=>{if(s.Selected is not Game g || !Desktop.Focus(g)) Status.Text="Select a running game or click its window.";};
        Add(focus,0);
        Rows.Children.Add(s.Row);
    }
    void Changed(object sender,SelectionChangedEventArgs e)
    {
        if(updating) return;
        var edited=seats.FirstOrDefault(s=>ReferenceEquals(s.Screen,sender));
        if(edited!=null && edited.Screen.SelectedIndex>=0) edited.Saved.Display=displays[edited.Screen.SelectedIndex].Name;
        updating=true;
        Preset.SelectedIndex=4;
        updating=false;
        Remember();
        Draw();
    }
    void SetPreset(int p)
    {
        if(p<0 || displays.Count==0) return;
        updating=true;
        if(Players>2 && p<2) p=2;
        Preset.SelectedIndex=p;
        for(int i=0;i<Players && p!=4;i++){
            var s=seats[i];
            s.Screen.SelectedIndex=p==3?Box.MonitorFor(i,Players,displays.Count):0;
            s.Saved.Display=displays[s.Screen.SelectedIndex].Name;
            s.Part.SelectedIndex=p switch {
                0=>1+i,1=>3+i,
                2 when Players==3=>i switch {0=>1,1=>6,_=>8},
                2 when Players==4=>5+i,
                _=>9
            };
        }
        updating=false;
        Draw();
    }
    Box Area(int i)=>Full.IsChecked==true?displays[i].Full:displays[i].Area;
    Box Target(Seat s)
    {
        int screen=s.Screen.SelectedIndex;
        var a=Area(screen);
        if(s.Part.SelectedIndex!=9) return a.Part(s.Part.SelectedIndex);
        var local=seats.Where(other=>other.Screen.SelectedIndex==screen).ToList();
        return a.Cell(local.IndexOf(s),local.Count);
    }
    void Draw()
    {
        Preview.Children.Clear();
        for(int i=0;i<displays.Count;i++) {
            var a=Area(i);
            double scale=Math.Min(160d/a.Height,335d/a.Width);
            var canvas=new Canvas{Width=a.Width*scale,Height=a.Height*scale,Background=Paint(0x11141B)};
            var panel=new StackPanel{Spacing=5};
            panel.Children.Add(canvas);
            panel.Children.Add(new TextBlock{Text=$"Display {i+1}   {a.Width} × {a.Height}",FontSize=12});
            Preview.Children.Add(panel);
            foreach(var s in ActiveSeats.Where(s=>s.Screen.SelectedIndex==i)) {
                var b=Target(s);
                int n=seats.IndexOf(s);
                var tile=new Border{Background=Paint(colors[n%colors.Length]),CornerRadius=new(5),Width=Math.Max(1,b.Width*scale-4),Height=Math.Max(1,b.Height*scale-4),
                    Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Margin=new(1),Child=new TextBlock{Text=$"P{n+1}",Foreground=Paint(0x10141A),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,FontWeight=Microsoft.UI.Text.FontWeights.Bold}}};
                Canvas.SetLeft(tile,(b.X-a.X)*scale+2);
                Canvas.SetTop(tile,(b.Y-a.Y)*scale+2);
                canvas.Children.Add(tile);
            }
        }
    }
    void Scan(bool force)
    {
        var screens=Desktop.Displays();
        if(screens.Count==0) return;
        var found=Desktop.Games(CurrentMode is { } variant ? Profile with {MatchesProcess=variant.Matches} : Profile);
        if(Profile.SteamId!=null) found=found.DistinctBy(g=>g.Pid).ToList();
        List<RawGameController> devices=[];
        try { devices=RawGameController.RawGameControllers.Where(d=>d.ButtonCount>=2).ToList(); } catch {}
        updating=true;
        RefreshOutputs(force);
        bool topologyChanged=!screens.SequenceEqual(displays);
        if(force || topologyChanged) {
            displays=screens;
            foreach(var s in seats) {
                int old=screens.FindIndex(d=>d.Name==s.Saved.Display);
                s.Screen.ItemsSource=Enumerable.Range(1,screens.Count).Select(i=>$"Display {i}").ToArray();
                s.Screen.SelectedIndex=Math.Clamp(old,0,screens.Count-1);
            }
            Draw();
        }
        if(force || !games.SequenceEqual(found)) {
            games=found;
            var taken=ActiveSeats.Select(s=>s.Selected?.Handle).ToHashSet();
            foreach(var s in seats) {
                var old=s.Selected;
                Game? pick=games.FirstOrDefault(g=>g.Handle==old?.Handle) ?? games.FirstOrDefault(g=>!taken.Contains(g.Handle));
                if(pick!=null) taken.Add(pick.Handle);
                s.Game.ItemsSource=new object[]{"Waiting for game"}.Concat(games).ToArray();
                s.Game.SelectedIndex=pick==null?0:games.IndexOf(pick)+1;
            }
            Status.Text=Profile.SteamId!=null?$"{games.Count} of {Players} windows detected.":games.Count<Players?$"{games.Count} of {Players} {Profile.Title} windows detected. Launch one per player.":"Use Focus to identify each window.";
        }
        var options=Mode.SelectedIndex==1
            ?Routing.Slots().Select(slot=>new Pad("slot:"+slot,$"Xbox pad {slot+1}",null,slot)).ToList()
            :devices.Select((d,i)=>new Pad("raw:"+d.NonRoamableId,$"Pad {i+1} · {d.DisplayName}",d)).ToList();
        if(force || !options.Select(d=>d.Id).SequenceEqual(pads.Select(p=>p.Id))) {
            pads=options;
            FillInputs();
        }
        Summary.Text=$"{games.Count} windows   ·   {pads.Count} controllers";
        updating=false;
        if(topologyChanged && Preset.SelectedIndex==3) SetPreset(3);
        UpdateSteam();
    }
    void ReadPads()
    {
        string message=pads.Count==0?"No controllers detected. Connect a pad to identify it.":"Press a controller button to identify its assignment.";
        for(int i=0;i<pads.Count;i++) {
            try {
                var d=pads[i].Device;
                if(d==null) {
                    if(!Routing.Read(pads[i].Slot,out var state) || state.Buttons==0) continue;
                } else {
                bool[] buttons=new bool[d.ButtonCount];
                d.GetCurrentReading(buttons,new GameControllerSwitchPosition[d.SwitchCount],new double[d.AxisCount]);
                if(!buttons.Contains(true)) continue;
                }
                var owners=ActiveSeats.Where(s=>s.Input.SelectedIndex==i+2).Select(s=>$"P{seats.IndexOf(s)+1}").ToArray();
                message=pads[i].Label+"   →   "+(owners.Length==0?"Unassigned":string.Join(", ",owners));
                break;
            } catch {}
        }
        if(Activity.Text!=message) Activity.Text=message;
    }

    void Refresh(object sender,RoutedEventArgs e)=>Scan(true);
    void Launch(object sender,RoutedEventArgs e)
    {
        try {
            Profile.Shortcut?.Open();
            Status.Text=Profile.Setup;
        } catch(Exception ex){ Status.Text=ex.Message; }
    }
    void Reset(object sender,RoutedEventArgs e)
    {
        coverage.Stop();
        StopAudio();
        StopMapping();
        Status.Text=Desktop.Restore()?"Original window positions restored.":"Some windows could not be restored. Try again.";
        Undo.IsEnabled=Desktop.Active;
    }
    async void Apply(object sender,RoutedEventArgs e)
    {
        if(applying || launchQueue!=null) return;
        Scan(false);
        var group=ActiveSeats.ToArray();
        if(group.Any(s=>s.Selected==null)){Status.Text="Select a running game for each player.";return;}
        if(group.Select(s=>s.Selected!.Handle).Distinct().Count()!=Players){Status.Text="Each player needs a different game window.";return;}
        if(group.Any(Missing)){Status.Text="Reconnect the offline controller or change its assignment.";return;}
        if(group.Any(s=>s.Saved.Display!=null && !displays.Any(d=>d.Name==s.Saved.Display))){Status.Text="Reconnect the saved monitor or choose a new preset.";return;}
        if(group.Any(s=>s.Audio.SelectedIndex>=outputs.Count)){Status.Text="Reconnect the offline audio output or select Game default.";return;}
        if(group.GroupBy(s=>s.Selected!.Pid).Any(g=>g.Count()>1 && g.Any(s=>s.Audio.SelectedIndex>0))){
            Status.Text="Separate outputs require a separate game process per player.";return;
        }
        var assigned=group.Select(s=>s.Input.SelectedIndex).Where(i=>i>0).ToArray();
        if(assigned.Distinct().Count()!=assigned.Length){Status.Text="Assign each input to only one player.";return;}
        var plan=group.Select(s=>(game:s.Selected!,box:Target(s))).ToArray();
        if(plan.Any(a=>plan.Any(b=>a.game!=b.game && a.box.Overlaps(b.box)))){Status.Text="Regions overlap. Choose a different display or region.";return;}
        try {
            applying=true;
            timer.Stop();
            coverage.Stop();
            Setup.IsEnabled=false;
            bool cover=Full.IsChecked==true;
            StopAudio();
            StopMapping();
            var keep=plan.Select(p=>p.game).ToArray();
            if(!Desktop.Restore(keep)) throw new Exception("Restore previous windows first.");
            Status.Text="Preparing game windows…";
            foreach(var g in keep) await Desktop.Prepare(g,Profile.FullscreenKey,closing.Token);
            closing.Token.ThrowIfCancellationRequested();
            // Leaving exclusive fullscreen can change the monitor resolution.
            var current=Desktop.Displays();
            if(!current.Select(d=>d.Name).SequenceEqual(displays.Select(d=>d.Name)))
                throw new Exception("Connected displays changed. Refresh and apply again.");
            displays=current;
            Draw();
            plan=group.Select((s,i)=>(game:keep[i],box:Target(s))).ToArray();
            foreach(var item in plan) Desktop.Arrange(item.game,item.box,cover);
            Undo.IsEnabled=true;
            var keyboard=group.FirstOrDefault(s=>s.Input.SelectedIndex==1);
            bool focused=Desktop.Focus(keyboard?.Selected ?? plan[0].game);
            bool native=Mode.SelectedIndex==1;
            if(native) {
                Routing.Start(keep,group.Select((s,i)=>(s,i)).Where(p=>p.s.Input.SelectedIndex>=2)
                    .Select(p=>(pads[p.s.Input.SelectedIndex-2].Slot,keep[p.i],plan[p.i].box)));
                if(Routing.Active) mapping.Start();
            }
            StartAudio(keep);
            coverage.Start();
            await Task.Delay(350,closing.Token);
            Desktop.UpdateCoverage();
            if(++soundTick%5==0) ShowAudioStatus();
            if(!Desktop.Active) return;
            if(plan.Any(item=>!Desktop.Matches(item.game,item.box)))
                throw new Exception("A game rejected the layout. Try windowed mode.");
            Status.Text=
                !focused?"Click the keyboard player's window to play.":
                native?$"Layout applied. {group.Count(s=>s.Input.SelectedIndex>=2)} native pad mappings active.":
                "Layout applied. Each game handles its own controller input.";
        } catch(OperationCanceledException) when(closing.IsCancellationRequested) {
            return;
        } catch(Exception ex){
            coverage.Stop();
            StopAudio();
            StopMapping();
            bool restored=Desktop.Restore();
            Undo.IsEnabled=Desktop.Active;
            Status.Text=restored?ex.Message:ex.Message+" Select Restore windows to retry.";
        } finally {
            applying=false;
            if(!closing.IsCancellationRequested) {
                Setup.IsEnabled=true;
                timer.Start();
            }
        }
    }
}




















