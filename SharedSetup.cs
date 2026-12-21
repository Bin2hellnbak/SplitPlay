using System.Text.Json;

namespace SplitPlay;

sealed record InputChoice(string Id,string Label);
sealed class PlayerSetup
{
    public string? Display {get;set;}
    public int Region {get;set;}=9;
    public InputChoice? Audio {get;set;}
    public InputChoice? ModInput {get;set;}
    public InputChoice? NativeInput {get;set;}
    public InputChoice? Input(int mode)=>mode==1?NativeInput:ModInput;
    public void Assign(int mode,InputChoice choice)
    {
        if(mode==1) NativeInput=choice;
        else ModInput=choice;
    }
}

sealed class SharedSetup
{
#if NAVIGATION_TEST
    internal static readonly string PathName=Path.Combine(AppContext.BaseDirectory,Environment.GetEnvironmentVariable("SPLITPLAY_TEST_FILE")??"test-settings.json");
#else
    internal static readonly string PathName=Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SplitPlay","settings.json");
#endif
    public int Count {get;set;}=2;
    public int Preset {get;set;}
    public bool CoverTaskbar {get;set;}=true;
    public int Mode {get;set;}
    public List<PlayerSetup> Players {get;set;}=[];
    public PlayerSetup Player(int index)
    {
        while(Players.Count<=index) Players.Add(new());
        return Players[index];
    }
    public static SharedSetup Load()
    {
        try {

            if(File.Exists(PathName)){
                var setup=JsonSerializer.Deserialize<SharedSetup>(File.ReadAllText(PathName));
                if(setup is {Count:>=2 and <=Box.MaxPlayers,Preset:>=0 and <=4,Mode:0 or 1,Players:not null}
                    && setup.Players.Count<=Box.MaxPlayers
                    && setup.Players.All(p=>p is {Region:>=0 and <=9} && Valid(p.Audio) && Valid(p.ModInput) && Valid(p.NativeInput)))
                    return setup;
            }
        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or JsonException) {}
        return new();
    }
    static bool Valid(InputChoice? c)=>c==null || (c.Id!=null && c.Label!=null);
    public bool Save()
    {
        var temp=PathName+"."+Environment.ProcessId+".tmp";
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(PathName)!);
            File.WriteAllText(temp,JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true}));
            File.Move(temp,PathName,true);
            return true;
        } catch(Exception ex) when(ex is IOException or UnauthorizedAccessException) {return false;}
    }
}



