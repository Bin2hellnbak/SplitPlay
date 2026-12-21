using System.Diagnostics;
using Microsoft.Win32;
using Microsoft.UI.Xaml;

namespace SplitPlay;

// One request at a time. A launcher returning successfully does not mean a new game exists.
sealed class LaunchQueue(int target)
{
    public int Target=>target;
    public int Requests {get;private set;}
    int waitingFor;
    int seen;
    public bool AdditionalCopyDelayed(long now)=>waitingFor>1 && now>=deadline-33000;
    long deadline;
    long settleUntil;
    public enum Step {Request,Waiting,Ready,Timeout,Closed}
    public Step Poll(int count,long now)
    {
        if(count<seen) return Step.Closed;
        seen=count;
        if(waitingFor>0) {
            if(count<waitingFor) return now>=deadline?Step.Timeout:Step.Waiting;
            waitingFor=0;
            settleUntil=now+4000;
        }
        if(now<settleUntil) return Step.Waiting;
        if(count>=target) return Step.Ready;
        if(Requests>=target) return Step.Timeout;
        waitingFor=count+1;
        Requests++;
        deadline=now+(count==0?120000:45000);
        return Step.Request;
    }
}

public sealed partial class MainWindow
{
    bool changingModes;
    SteamMode? CurrentMode=>selected?.Modes is { } modes && GameMode.SelectedIndex>=0 && GameMode.SelectedIndex<modes.Length ? modes[GameMode.SelectedIndex] : null;
    int? AppId=>CurrentMode?.Id ?? selected?.SteamId;
    void ConfigureSteamModes(GameProfile profile)
    {
        LaunchNotice.IsOpen=false;
        launchFailure=null;
        changingModes=true;
        GameMode.ItemsSource=profile.Modes?.Select(m=>m.Name).ToArray();
        GameMode.Visibility=profile.Modes==null?Visibility.Collapsed:Visibility.Visible;
        if(profile.Modes!=null) GameMode.SelectedIndex=Math.Max(0,Array.FindIndex(profile.Modes,m=>ModeInstalled(m)));
        changingModes=false;
        steamMessage=null;
    }
    void ChangeSteamMode(object sender,Microsoft.UI.Xaml.Controls.SelectionChangedEventArgs e)
    {
        if(changingModes || CurrentMode==null || launchQueue!=null) return;
        steamMessage=null;
        launchFailure=null;
        Scan(true);
    }
    static bool ModeInstalled(SteamMode mode)
    {
        // Steam can mark all three entries installed while the shared folder is empty.
        try {
            using var steam=Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(steam?.GetValue("SteamPath") is string root) {
                roots.Add(root);
                var file=Path.Combine(root,"steamapps","libraryfolders.vdf");
                if(File.Exists(file)) foreach(string line in File.ReadLines(file)){
                    var fields=line.Split('"');
                    if(fields.Length>=4 && fields[1]=="path") roots.Add(fields[3].Replace(@"\\",@"\"));
                }
            }
            foreach(var library in roots) {
                var apps=Path.Combine(library,"steamapps");
                var manifest=Path.Combine(apps,$"appmanifest_{mode.Id}.acf");
                if(!File.Exists(manifest)) continue;
                foreach(var line in File.ReadLines(manifest)){
                    var fields=line.Split('"');
                    if(fields.Length>=4 && fields[1]=="installdir" &&
                       File.Exists(Path.Combine(apps,"common",fields[3],mode.ProcessName+".exe"))) return true;
                }
            }
            if(roots.Count>0) return false;
        } catch(IOException) {} catch(UnauthorizedAccessException) {}
        return Installed(mode.Id);
    }
    LaunchQueue? launchQueue;
    bool single;
    bool installed;
    string? steamMessage;
    string? launchFailure;
    bool LimitedSteamMode=>CurrentMode?.SingleSteamCopy==true && games.Count<Players;

    void LaunchFailed(string reason)
    {
        StopLaunching();
        launchFailure=reason;
        Status.Text=reason;
        Activate();
    }

    static bool Installed(int id)
    {
        try {
            using var app=Registry.CurrentUser.OpenSubKey($@"Software\Valve\Steam\Apps\{id}");
            if(app?.GetValue("Installed") is int value && value==1) return true;
            using var uninstall=Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Steam App {id}");
            return uninstall?.GetValue("InstallLocation") is string folder && Directory.Exists(folder);
        } catch { return false; }
    }

    static void SteamCommand(int id,bool install)
    {
        string operation=install?"install":"run";
        Process.Start(new ProcessStartInfo($"steam://{operation}/{id}"){UseShellExecute=true})?.Dispose();
    }

    void StopLaunching()
    {
        launchQueue=null;
        steamMessage=null;
        Count.IsEnabled=ApplyButton.IsEnabled=true;
        Plus.IsEnabled=Players<Box.MaxPlayers;
        Minus.IsEnabled=Players>2;
    }

    void LaunchSteam(object sender,RoutedEventArgs e)
    {
        if(launchQueue!=null) {
            StopLaunching();
            steamMessage="Stopped requesting copies. Windows already launched stay open.";
            UpdateSteam();
        } else BeginLaunch(CurrentMode?.SinglePlayer==true || LimitedSteamMode);
    }
    void LaunchSingle(object sender,RoutedEventArgs e)=>BeginLaunch(!LimitedSteamMode);
    void BeginLaunch(bool one)
    {
        if(applying || AppId is not int id) return;
        launchFailure=null;
        Scan(true);
        steamMessage=null;
        if(!installed) {
            try {
                SteamCommand(id,true);
                steamMessage="Finish installation in Steam. SplitPlay checks again automatically.";
            } catch(Exception ex) {LaunchFailed(ex.Message);}
            UpdateSteam();
            return;
        }
        single=one;
        launchQueue=new(one?1:Players);
        Count.IsEnabled=Minus.IsEnabled=Plus.IsEnabled=ApplyButton.IsEnabled=false;
        UpdateSteam();
    }

    void UpdateSteam()
    {
        if(AppId is not int id) return;
        bool available=games.Count>0 || (CurrentMode is { } mode?ModeInstalled(mode):Installed(id));
        if(launchQueue==null && (available!=installed || games.Count==0 && installed)) steamMessage=null;
        if(games.Count>=Players) launchFailure=null;
        installed=available;
        bool arrange=false;
        if(launchQueue is { } batch) {
            switch(batch.Poll(games.Count,Environment.TickCount64)) {
                case LaunchQueue.Step.Request:
                    try { SteamCommand(id,false); }
                    catch(Exception ex){ LaunchFailed(ex.Message); }
                    break;
                case LaunchQueue.Step.Ready:
                    StopLaunching();
                    arrange=!single;
                    if(single) {
                        steamMessage=CurrentMode!=null?$"{CurrentMode.Name} is running.":"Use the in-game split-screen option and join with a second controller.";
                        Desktop.Focus(games[0]);
                    }
                    break;
                case LaunchQueue.Step.Closed:
                    LaunchFailed($"A game closed during startup. {games.Count} of {batch.Target} windows remain. No layout was applied.");
                    break;
                case LaunchQueue.Step.Timeout:
                    LaunchFailed(games.Count==0?"Steam did not open a game window. Check Steam for prompts.":
                        $"Only {games.Count} of {batch.Target} windows opened. Steam did not start another copy. No layout was applied.");
                    break;
            }
        }
        bool campaign=CurrentMode?.SinglePlayer==true;
        bool delayed=launchQueue?.AdditionalCopyDelayed(Environment.TickCount64)==true;
        LaunchNotice.IsOpen=launchFailure!=null || LimitedSteamMode || delayed;
        if(LaunchNotice.IsOpen) {
            LaunchNotice.Title=launchFailure!=null?"Launch incomplete":delayed?"Still waiting for another window":"Zombies opens one window through Steam";
            LaunchNotice.Message=launchFailure ?? (delayed?
                $"Only {games.Count} of {Players} windows have appeared. Steam may be reusing the first copy.":
                $"You selected {Players} players. Steam did not start a second copy in testing. SplitPlay can arrange {Players} windows if they are already running.");
        }
        GameMode.IsEnabled=launchQueue==null && !Desktop.Active;
        SteamLaunch.Content=launchQueue!=null?"Cancel launch":!installed?"Install in Steam":
            LimitedSteamMode?(games.Count>0?"Focus Zombies":"Launch one window"):
            campaign?(games.Count>0?"Focus campaign":"Launch campaign"):
            games.Count>=Players?"Arrange players":$"Launch {Players} players";
        SingleLaunch.Visibility=!campaign && installed && launchQueue==null?Visibility.Visible:Visibility.Collapsed;
        SingleLaunch.Content=LimitedSteamMode?$"Try {Players} copies":games.Count==0?"One window":"Focus game";
        SteamHint.Text=launchQueue!=null?$"Waiting for Steam · {games.Count} of {launchQueue.Target} windows detected":
            launchFailure??steamMessage??(!installed?$"Install {CurrentMode?.Name??Profile.Name} through Steam.":
                LimitedSteamMode?$"{games.Count} of {Players} windows detected. Each player needs a separate window.":
                campaign?"Campaign uses one window. Your shared player settings stay unchanged.":
                CurrentMode!=null?"Steam may limit simultaneous copies. SplitPlay stops if another window fails to open.":
                "Steam may allow only one copy. Choose one window for built-in split-screen.");
        ApplyButton.IsEnabled=!campaign && !LimitedSteamMode && launchQueue==null;
        if(arrange) Apply(ApplyButton,new RoutedEventArgs());
    }
}


