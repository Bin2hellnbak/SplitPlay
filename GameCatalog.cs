using System.Diagnostics;

namespace SplitPlay;

sealed record LauncherShortcut(string Name, Action Open);

sealed record SteamMode(string Name,int Id,string ProcessName,bool SinglePlayer=false,bool SingleSteamCopy=false)
{
    public bool Matches(string process)=>process.Equals(ProcessName,StringComparison.OrdinalIgnoreCase);
}

sealed record GameProfile(
    string Name, string Edition, string Setup, string Controls,
    Func<string,string,bool> MatchesWindow, Func<string,bool> MatchesProcess,
    string Thumbnail, int? FullscreenKey = null, LauncherShortcut? Shortcut = null, int? SteamId = null, string Aliases = "", SteamMode[]? Modes = null)
{
    public string Title => $"{Name} {Edition}".Trim();
    public bool MatchesSearch(string query) =>
        ($"{Title} {Aliases}").Contains(query.Trim(),StringComparison.OrdinalIgnoreCase);
}

static class GameCatalog
{
    internal static readonly SteamMode[] BlackOpsII = [
        new("Multiplayer",202990,"t6mp"),
        new("Zombies",212910,"t6zm",SingleSteamCopy:true),
        new("Campaign",202970,"t6sp",true)
    ];
    public static readonly GameProfile[] All = [
        new("Call of Duty: Black Ops II", "Steam",
            "Select a mode to install or launch through Steam. Steam opens one Zombies window. A separate running game window is required for each player. Use windowed mode for layouts.",
            "Choose your input in each game. SplitPlay does not change game files or controller settings.",
            (cls,title)=>cls!="#32770" && (title.Contains("Black Ops",StringComparison.OrdinalIgnoreCase) || title.Contains("BlackOps",StringComparison.OrdinalIgnoreCase) || cls.StartsWith("CoD",StringComparison.OrdinalIgnoreCase)),
            process=>BlackOpsII.Any(mode=>mode.Matches(process)),
            "codbo2.jpg", SteamId:202970, Aliases:"BO2 CODBO2 COD BO2 Black Ops 2 Call of Duty Black Ops 2 COD Black Ops II Multiplayer Zombies Campaign", Modes:BlackOpsII),
        new("Minecraft", "Java Edition",
            "Start one Minecraft Java Edition instance per player using any launcher. Select each running window above. SplitPlay switches fullscreen games to windowed mode automatically. Press F3 + P in each game to disable pause on lost focus.",
            "Keep the keyboard player focused.",
            (cls,title) => cls.StartsWith("GLFW") || cls.Contains("LWJGL") || title.Contains("Minecraft",StringComparison.OrdinalIgnoreCase),
            process => process is "javaw" or "java",
            "minecraft.png", 0x7A, new LauncherShortcut("CurseForge",OpenCurseForge)),
        new("Call of Duty: Black Ops III", "Steam",
            "Launch players requests one Steam window per player. If only one opens, use built-in two-player split-screen in Multiplayer or Zombies.",
            "Use the in-game controller settings. For built-in split-screen, join with a second controller in the game lobby.",
            (cls,title)=>cls!="#32770" && (title.Contains("Black Ops",StringComparison.OrdinalIgnoreCase) || title.Contains("BlackOps3",StringComparison.OrdinalIgnoreCase)),
            process=>process.Equals("BlackOps3",StringComparison.OrdinalIgnoreCase),
            "codbo3.jpg", SteamId:311210, Aliases:"BO3 CODBO3 COD BO3 Black Ops 3 Call of Duty Black Ops 3 COD Black Ops III")
    ];

    static void OpenCurseForge()
    {
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Programs\CurseForge Windows\CurseForge.exe");
        if(File.Exists(path)) Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
        else Process.Start("explorer.exe",@"shell:AppsFolder\com.overwolf.curseforge");
    }
}








