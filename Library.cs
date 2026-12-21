using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Media;


namespace SplitPlay;

public sealed partial class MainWindow
{
    GameProfile? selected;
    GameProfile Profile => selected ?? throw new InvalidOperationException("Select a game first.");

    void FilterGames(object sender, TextChangedEventArgs e)
    {
        if(Cards!=null) ShowCards();
    }

    void ShowCards()
    {
        Cards.Children.Clear();
        foreach(var profile in GameCatalog.All.Where(p=>p.MatchesSearch(Search.Text)).OrderBy(p=>p.Name))
        {
            var row=new Grid{ColumnSpacing=24};
            row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            row.ColumnDefinitions.Add(new(){Width=new(1,GridUnitType.Star)});
            row.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
            row.Children.Add(Thumbnail(profile));
            var info=new StackPanel{Spacing=5,VerticalAlignment=VerticalAlignment.Center};
            info.Children.Add(new TextBlock{Text=profile.Name,FontSize=25,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
            info.Children.Add(new TextBlock{Text=profile.Edition,FontSize=16,Foreground=Paint(0xC7D1E2)});
            info.Children.Add(new TextBlock{Text=profile.Modes!=null?"Multiplayer   ·   Zombies   ·   Campaign":profile.SteamId!=null?"Steam launch   ·   In-game split-screen":$"Any launcher   ·   2–{Box.MaxPlayers} players",Foreground=Paint(0x9DAAC0),Margin=new(0,8,0,0),TextWrapping=TextWrapping.Wrap});
            Grid.SetColumn(info,1);
            row.Children.Add(info);
            var action=new StackPanel{Orientation=Orientation.Horizontal,Spacing=10,VerticalAlignment=VerticalAlignment.Center,Margin=new(0,0,12,0)};
            action.Children.Add(new TextBlock{Text="Set up",Foreground=Paint(0x76E5C0),FontWeight=Microsoft.UI.Text.FontWeights.SemiBold});
            action.Children.Add(new FontIcon{Glyph="\uE76C",FontSize=14,Foreground=Paint(0x76E5C0)});
            Grid.SetColumn(action,2);
            row.Children.Add(action);
            var button=new Button{Content=row,HorizontalAlignment=HorizontalAlignment.Stretch,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new(14),CornerRadius=new(14),Tag=profile};
            AutomationProperties.SetName(button,$"Set up {profile.Title}");
            button.Click+=(_,_)=>OpenGame(profile);
            Cards.Children.Add(button);
        }
        Empty.Visibility=Cards.Children.Count==0?Visibility.Visible:Visibility.Collapsed;
        GameCount.Text=Search.Text.Trim().Length>0?$"{Cards.Children.Count} of {GameCatalog.All.Length} supported games":
            GameCatalog.All.Length==1?"1 supported game":$"{GameCatalog.All.Length} supported games";
    }

    void OpenGame(GameProfile profile)
    {
        bool changed=selected!=profile;
        if(changed && Desktop.Active) {
            OpenGame(Profile);
            Status.Text="Restore windows before switching games. Your games will stay open.";
            return;
        }
        if(changed) {
            updating=true;
            foreach(var seat in seats) seat.Game.ItemsSource=null;
            updating=false;
        }
        selected=profile;
        ConfigureSteamModes(profile);
        GameTitle.Text=profile.Title;
        Shortcuts.Visibility=profile.Shortcut==null?Visibility.Collapsed:Visibility.Visible;
        ShortcutItem.Text="Open "+profile.Shortcut?.Name;
        Instructions.Text=profile.Setup;
        ControlHelp.Text=""+profile.Controls;
        Library.Visibility=Visibility.Collapsed;
        Setup.Visibility=Visibility.Visible;
        SteamPanel.Visibility=profile.SteamId!=null?Visibility.Visible:Visibility.Collapsed;
        ModeChanged();
        if(!setupReady) RestoreLayout();
        ReadPads();
        timer.Start();
        Back.Focus(FocusState.Programmatic);
    }

    void GoBack(object sender,RoutedEventArgs e)
    {
        StopLaunching();
        timer.Stop();
        Setup.Visibility=Visibility.Collapsed;
        Library.Visibility=Visibility.Visible;
        Search.Text="";
        foreach(Button card in Cards.Children)
            if(Equals(card.Tag,selected)) card.Focus(FocusState.Programmatic);
    }

    static Border Thumbnail(GameProfile profile)
    {
        var cover=new Border{Width=224,Height=126,CornerRadius=new(8),Background=Paint(0x20232B)};
        var bitmap=new BitmapImage();
        bitmap.ImageFailed+=(_,_)=>cover.Child=new FontIcon{Glyph="\uE7FC",FontSize=52};
        cover.Background=new ImageBrush{ImageSource=bitmap,Stretch=Stretch.UniformToFill};
        bitmap.UriSource=new Uri($"ms-appx:///Assets/Games/{profile.Thumbnail}");
        return cover;
    }
}





