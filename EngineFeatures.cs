using System.Reflection;

internal sealed class EngineFeatures
{
    public bool ImmediateWin {get;private set;}=true;
    public bool ImmediateDefense {get;private set;}=true;
    public bool DoubleThreat {get;private set;}=true;
    public bool PreemptiveDefense {get;private set;}=true;
    public void Apply(IReadOnlyDictionary<string,string>? options)
    {
        if(options is null)return;
        // Validate the complete request before changing the active configuration.
        var parsed=new Dictionary<string,bool>(StringComparer.Ordinal);
        foreach(var pair in options)
        {
            if(pair.Key is not(nameof(ImmediateWin) or nameof(ImmediateDefense) or nameof(DoubleThreat) or nameof(PreemptiveDefense)))throw new FormatException("Unknown option: "+pair.Key);
            bool value=pair.Value switch{"1"=>true,"0"=>false,_=>bool.TryParse(pair.Value,out var b)?b:throw new FormatException("Expected true/false: "+pair.Key)};
            parsed[pair.Key]=value;
        }
        foreach(var p in parsed)switch(p.Key){case nameof(ImmediateWin):ImmediateWin=p.Value;break;case nameof(ImmediateDefense):ImmediateDefense=p.Value;break;case nameof(DoubleThreat):DoubleThreat=p.Value;break;case nameof(PreemptiveDefense):PreemptiveDefense=p.Value;break;}
    }
    public Dictionary<string,string> Options()=>new(){[nameof(ImmediateWin)]=ImmediateWin.ToString(),[nameof(ImmediateDefense)]=ImmediateDefense.ToString(),[nameof(DoubleThreat)]=DoubleThreat.ToString(),[nameof(PreemptiveDefense)]=PreemptiveDefense.ToString()};
    public static string Version=>typeof(EngineFeatures).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"development";
}
