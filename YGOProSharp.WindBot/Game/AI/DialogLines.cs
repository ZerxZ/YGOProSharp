using System.Runtime.Serialization;
using WindBot.Game.AI.Lua;

namespace WindBot.Game.AI;

[DataContract]
public class DialogsData
{
    [DataMember]
    public string[] welcome { get; set; }
    [DataMember]
    public string[] deckerror { get; set; }
    [DataMember]
    public string[] duelstart { get; set; }
    [DataMember]
    public string[] newturn { get; set; }
    [DataMember]
    public string[] endturn { get; set; }
    [DataMember]
    public string[] directattack { get; set; }
    [DataMember]
    public string[] attack { get; set; }
    [DataMember]
    public string[] ondirectattack { get; set; }
    [DataMember]
    public string facedownmonstername { get; set; }
    [DataMember]
    public string[] activate { get; set; }
    [DataMember]
    public string[] summon { get; set; }
    [DataMember]
    public string[] setmonster { get; set; }
    [DataMember]
    public string[] chaining { get; set; }
    [DataMember]
    public string[] surrender { get; set; }
    [DataMember]
    public string[] custom { get; set; }
}

/// <summary>按底层到上层合并台词。未声明的事件保留原值，显式空数组清除继承。</summary>
internal sealed partial class DialogLines
{
    private readonly Dictionary<string, IReadOnlyList<string>> _events = new(StringComparer.Ordinal);

    internal string FacedownName { get; private set; }

    internal IReadOnlyList<string> this[string key] => _events.GetValueOrDefault(key) ?? Array.Empty<string>();

    internal void Apply(DialogsData data)
    {
        if (!string.IsNullOrEmpty(data.facedownmonstername))
            FacedownName = data.facedownmonstername;
        ApplyJsonEvents(data);
    }

    internal void Apply(LuaDialogScript script)
    {
        if (!string.IsNullOrEmpty(script.FacedownMonsterName))
            FacedownName = script.FacedownMonsterName;
        foreach (var (key, lines) in script.DefinedLines)
            Set(key, lines);
    }

    private void Set(string key, string[] lines)
    {
        if (lines != null)
            _events[key] = Array.AsReadOnly(lines);
    }
}
