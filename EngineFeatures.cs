using System.Reflection;

internal sealed class EngineFeatures
{
    public bool ImmediateWin {get;private set;}=true;
    public bool ImmediateDefense {get;private set;}=true;
    public bool DoubleThreat {get;private set;}=true;
    public bool ContinuousFour { get; private set; }
    private bool acceptsContinuousFour;
    public bool PreferShortContinuousFour { get; private set; }
    private bool acceptsPreferShortContinuousFour;
    public bool ExtendContinuousFour { get; private set; }
    private bool acceptsExtendContinuousFour;
    public bool RandomMove { get; private set; }
    public bool PreemptiveDefense {get;private set;}=true;
    public void Apply(IReadOnlyDictionary<string,string>? options)
    {
        if(options is null)return;
        // Validate the complete request before changing the active configuration.
        var parsed=new Dictionary<string,bool>(StringComparer.Ordinal);
        foreach(var pair in options)
        {
            if(pair.Key is not(nameof(ImmediateWin) or nameof(ImmediateDefense) or nameof(DoubleThreat) or nameof(PreemptiveDefense) or nameof(ContinuousFour) or nameof(PreferShortContinuousFour) or nameof(ExtendContinuousFour) or "random-move"))throw new FormatException("Unknown option: "+pair.Key);
            bool value=pair.Value switch{"1"=>true,"0"=>false,_=>bool.TryParse(pair.Value,out var b)?b:throw new FormatException("Expected true/false: "+pair.Key)};
            parsed[pair.Key]=value;
        }
        foreach(var p in parsed)switch(p.Key){case "random-move":RandomMove=p.Value;break;case nameof(ImmediateWin):ImmediateWin=p.Value;break;case nameof(ImmediateDefense):ImmediateDefense=p.Value;break;case nameof(DoubleThreat):DoubleThreat=p.Value;break;case nameof(ContinuousFour):ContinuousFour=p.Value;acceptsContinuousFour=true;break;case nameof(PreferShortContinuousFour):PreferShortContinuousFour=p.Value;acceptsPreferShortContinuousFour=true;break;case nameof(ExtendContinuousFour):ExtendContinuousFour=p.Value;acceptsExtendContinuousFour=true;break;case nameof(PreemptiveDefense):PreemptiveDefense=p.Value;break;}
    }
    public Dictionary<string, string> Options()
    {
        var options = new Dictionary<string, string>
        {
            [nameof(ImmediateWin)] = ImmediateWin.ToString(),
            [nameof(ImmediateDefense)] = ImmediateDefense.ToString(),
            [nameof(DoubleThreat)] = DoubleThreat.ToString(),
            [nameof(PreemptiveDefense)] = PreemptiveDefense.ToString()
        };
        if (acceptsContinuousFour)
            options[nameof(ContinuousFour)] = ContinuousFour.ToString();
        if (acceptsPreferShortContinuousFour)
            options[nameof(PreferShortContinuousFour)] = PreferShortContinuousFour.ToString();
        if (acceptsExtendContinuousFour)
            options[nameof(ExtendContinuousFour)] = ExtendContinuousFour.ToString();
        if (RandomMove) options["random-move"] = RandomMove.ToString();
        return options;
    }
    public static string Version=>typeof(EngineFeatures).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"development";
}
