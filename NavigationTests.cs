#if NAVIGATION_TEST
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
namespace SplitPlay;
public sealed partial class MainWindow
{
    async void CheckNavigation(object sender,RoutedEventArgs e)
    {
        Library.Loaded-=CheckNavigation;
        void Check(bool ok,string step) {
            if(!ok) throw new Exception(step);
        }
        async Task Click(Button button) {
            var peer=new ButtonAutomationPeer(button);
            ((IInvokeProvider)peer.GetPattern(PatternInterface.Invoke)).Invoke();
            await Task.Delay(300);
        }
        try {
            await Task.Delay(400);
            Check(Library.ActualWidth>0 && Setup.Visibility==Visibility.Collapsed && !timer.IsEnabled && Cards.Children.Count>0,"Startup");
            Search.Text="zzzzzz";
            await Task.Delay(200);
            Check(Empty.Visibility==Visibility.Visible && Cards.Children.Count==0,"Empty");
            Search.Text="mineCRAFT java edition";
            await Task.Delay(200);
            var card=(Button)Cards.Children[0];
            Check(card.ActualHeight>100 && card.ActualWidth>500,"Card");
            var cover=(Border)((Grid)card.Content).Children[0];
            var bitmap=(Microsoft.UI.Xaml.Media.Imaging.BitmapImage)((Microsoft.UI.Xaml.Media.ImageBrush)cover.Background).ImageSource;
            for(int i=0;i<30 && bitmap.PixelWidth==0;i++) await Task.Delay(100);
            Check(bitmap.PixelWidth>0 && bitmap.PixelHeight>0 && cover.ActualWidth>0,"Thumbnail decode");
            await Click(card);
            if(Environment.GetEnvironmentVariable("SPLITPLAY_TEST_RESTORE")=="1"){
                Check(seats[0].Audio.SelectedIndex==1 && seats[1].Audio.SelectedIndex==2 && seats[2].Audio.SelectedIndex==1,"Saved individual outputs");
                Check(Players==3 && seats.Count==3 && Preset.SelectedIndex==4 && !Full.IsChecked.GetValueOrDefault(),"Saved count and layout");
                Check(Mode.SelectedIndex==1 && seats[0].Input.SelectedIndex==0 && seats[1].Input.SelectedIndex==1,"Saved controller mode and keyboard");
                Check(seats[0].Part.SelectedIndex==5 && seats[1].Part.SelectedIndex==7 && seats[2].Part.SelectedIndex==2,"Saved custom regions");
                Check(seats.All(s=>s.Saved.Display==displays[0].Name),"Saved display");
                Check(Missing(seats[2]),"Offline controller placeholder");
                Scan(true);
                OpenGame(GameCatalog.All.Single(g=>g.SteamId==311210));
                Check(Players==3 && Preset.SelectedIndex==4 && seats[1].Input.SelectedIndex==1 && Missing(seats[2]),"Shared across games");
                updating=true;
                pads=[new Pad("slot:test","Reconnected test pad",null,0)];
                FillInputs();
                updating=false;
                Check(seats[2].Input.SelectedIndex==2 && !Missing(seats[2]),"Reconnected controller");
                File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"navigation.txt"),"PASS saved audio devices, relaunch, shared layout, keyboard, saved mode, monitor, offline controller, reconnect");
                return;
            }
            Check(Setup.Visibility==Visibility.Visible && timer.IsEnabled && Profile.Name=="Minecraft" && Preview.Children.Count>0 && Preset.SelectedIndex==0,"Setup");
            Check(Full.IsChecked==true && Mode.SelectedIndex==0 && ControlHelp.Text.Contains("Controlify"),"Mod instructions");
            Mode.SelectedIndex=1;
            await Task.Delay(100);
            Check(ControlHelp.Text.Contains("Xbox") && pads.All(p=>p.Slot>=0),"Native pad choices");
            Mode.SelectedIndex=0;
            await Task.Delay(100);
            Check(ControlHelp.Text.Contains("Controlify"),"Return to controller mod");
            Check(GameTitle.Text=="Minecraft Java Edition" && !Instructions.Text.Contains("CurseForge") && Profile.MatchesWindow("GLFW30","Custom pack") && Profile.MatchesProcess("javaw") && Profile.MatchesProcess("java"),"Launcher-independent setup");
            Check(ShortcutItem.Text=="Open CurseForge","Optional shortcut");
            await Click(Plus);
            Check(Players==3 && Rows.Children.Count==3,"Add player");
            await Click(Minus);
            Check(Players==2 && Rows.Children.Count==2,"Remove player");
            foreach(int number in new[]{5,12,32,7,2}) {
                Count.SelectedIndex=number-2;
                await Task.Delay(200);
                Check(Players==number && seats.Count==number && Rows.Children.Count==number && Plus.IsEnabled==(number<Box.MaxPlayers),"Count "+number);
                var targets=seats.Select(Target).ToArray();
                Check(!targets.Where((a,i)=>targets.Skip(i+1).Any(a.Overlaps)).Any(),"Overlap "+number);
                Preset.SelectedIndex=3;
                await Task.Delay(100);
                Check(seats.All(s=>s.Part.SelectedIndex==9),"Auto grid");
                Preset.SelectedIndex=2;
            }
            await Click(Back);
            Check(Library.Visibility==Visibility.Visible && !timer.IsEnabled && Search.Text=="","Back");
            var bo2=Cards.Children.OfType<Button>().Single(b=>((GameProfile)b.Tag).MatchesSearch("BO2"));
            await Click(bo2);
            var thumb=(Border)((Grid)bo2.Content).Children[0];
            var cover2=(Microsoft.UI.Xaml.Media.Imaging.BitmapImage)((Microsoft.UI.Xaml.Media.ImageBrush)thumb.Background).ImageSource;
            Check(cover2.PixelWidth>0 && cover2.PixelHeight>0 && Profile.Thumbnail=="codbo2.jpg","BO2 thumbnail");
            Check(GameMode.Visibility==Visibility.Visible && Profile.MatchesSearch("Black Ops 2") && !Profile.MatchesProcess("BlackOps3"),"BO2 selection");
            int sharedCount=Players;
            foreach(var (index,id,exe) in new[]{(0,202990,"t6mp"),(1,212910,"t6zm"),(2,202970,"t6sp")}) {
                GameMode.SelectedIndex=index;
                await Task.Delay(120);
                Check(AppId==id && CurrentMode!.Matches(exe) && Players==sharedCount,"Steam mode "+exe);
                if(index==1) {
                    Check(LaunchNotice.IsOpen && !ApplyButton.IsEnabled,"Zombies limitation visible");
                    if(installed) Check((string)SteamLaunch.Content=="Launch one window" && (string)SingleLaunch.Content=="Try 2 copies","Zombies buttons");
                    launchQueue=new LaunchQueue(2);
                    launchQueue.Poll(1,Environment.TickCount64-13000);
                    games=[new Game(100,10,"Zombies",1)];
                    UpdateSteam();
                    Check(LaunchNotice.IsOpen && LaunchNotice.Title.StartsWith("Still waiting"),"Delayed second copy warning");
                    games=[];
                    UpdateSteam();
                    Check(launchQueue==null && LaunchNotice.Title=="Launch incomplete" && LaunchNotice.Message.Contains("closed"),"Early window close");
                    games=[new Game(100,10,"Zombies",1),new Game(101,11,"Zombies",2)];
                    UpdateSteam();
                    Check(!LaunchNotice.IsOpen && ApplyButton.IsEnabled && (string)SteamLaunch.Content=="Arrange players","Two existing windows allowed");
                    games=[];
                    UpdateSteam();
                } else Check(!LaunchNotice.IsOpen,"No stale warning");
                Check(!SteamHint.Text.Contains("Black Ops III") && ApplyButton.IsEnabled==(index==0),"Mode-specific controls");
            }
            await Click(Back);
            await Click(Cards.Children.OfType<Button>().Single(b=>((GameProfile)b.Tag).SteamId==311210));
            Check(GameMode.Visibility==Visibility.Collapsed && ApplyButton.IsEnabled,"BO3 setup isolated");
            Check(Setup.Visibility==Visibility.Visible && timer.IsEnabled,"Reopen");
            Check(Profile.SteamId==311210 && SteamPanel.Visibility==Visibility.Visible && !ControlHelp.Text.Contains("Controlify"),"Steam setup");
            Check(Profile.MatchesSearch("bo3") && Profile.MatchesSearch("Black Ops 3") && Profile.MatchesProcess("BlackOps3") && !Profile.MatchesProcess("javaw"),"BO3 filters");
            var boCard=Cards.Children.OfType<Button>().Single(b=>Equals(b.Tag,Profile));
            var art=(Border)((Grid)boCard.Content).Children[0];
            var jpg=(Microsoft.UI.Xaml.Media.Imaging.BitmapImage)((Microsoft.UI.Xaml.Media.ImageBrush)art.Background).ImageSource;
            Check(jpg.PixelWidth>0 && jpg.PixelHeight>0,"Black Ops III thumbnail");
            if(!Installed(311210) && games.Count==0) Check((string)SteamLaunch.Content=="Install in Steam","Install prompt");
            var queue=new LaunchQueue(3);
            Check(queue.Poll(1,0)==LaunchQueue.Step.Request && queue.Poll(1,100)==LaunchQueue.Step.Waiting,"Request missing game once");
            Check(queue.Poll(2,200)==LaunchQueue.Step.Waiting && queue.Poll(2,4500)==LaunchQueue.Step.Request,"Wait for second copy");
            Check(queue.Poll(3,5000)==LaunchQueue.Step.Waiting && queue.Poll(3,9200)==LaunchQueue.Step.Ready && queue.Requests==2,"Complete queue");
            var blocked=new LaunchQueue(2);
            Check(blocked.Poll(1,0)==LaunchQueue.Step.Request && blocked.Poll(1,46000)==LaunchQueue.Step.Timeout && blocked.Requests==1,"Blocked second launch");
            Count.SelectedIndex=1;
            Mode.SelectedIndex=1;
            Full.IsChecked=false;
            seats[0].Part.SelectedIndex=5;
            seats[1].Part.SelectedIndex=7;
            seats[2].Part.SelectedIndex=2;
            seats[0].Input.SelectedIndex=0;
            seats[1].Input.SelectedIndex=1;
            updating=true;
            pads=[new Pad("slot:test","Test pad",null,0)];
            FillInputs();
            updating=false;
            seats[2].Input.SelectedIndex=0;
            seats[2].Input.SelectedIndex=2;
            Check(outputs.Count>=3,"Two test outputs needed");
            AllAudio.SelectedIndex=1;
            await Task.Delay(100);
            Check(AllAudio.SelectedIndex==-1 && seats.All(s=>s.Audio.SelectedIndex==1),"Shared audio selection");
            seats[1].Audio.SelectedIndex=2;
            Scan(true);
            Check(seats[0].Audio.SelectedIndex==1 && seats[1].Audio.SelectedIndex==2 && seats[2].Audio.SelectedIndex==1,"Individual audio selection");
            Check(SharedSetup.Load().Player(2).NativeInput?.Id=="slot:test","Autosaved input");
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"navigation.txt"),"PASS Zombies single window warning, delay, early close, existing copies, shared and individual audio outputs, BO2 thumbnail, mode selection, process filters, BO3 card, Steam install prompt, launch queue, blocked copy, launcher-independent setup, optional shortcut, thumbnail decode, input modes and taskbar default, add/remove and 2-32 player UI, startup, search, empty results, Minecraft, preview, back, reopen, timer");
        } catch(Exception ex) { File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"navigation.txt"),ex.ToString()); }
        finally {Close();}
    }
}
#endif









