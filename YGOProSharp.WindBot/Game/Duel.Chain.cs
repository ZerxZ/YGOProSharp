namespace WindBot.Game;

public partial class Duel
{
    public int LastChainPlayer { get; set; } = -1;
    public CardLocation LastChainLocation { get; set; }
    public IList<ClientCard> CurrentChain { get; set; } = [];
    public IList<ChainInfo> CurrentChainInfo { get; set; } = [];
    public IList<ClientCard> ChainTargets { get; set; } = [];
    public IList<ClientCard> LastChainTargets { get; set; } = [];
    public IList<ClientCard> ChainTargetOnly { get; set; } = [];
    public int SolvingChainIndex { get; set; }
    public IList<int> NegatedChainIndexList { get; set; } = [];

    // 连锁逆序结算。两环之间没有正在结算的卡，也不再接受发动时的选择。
    private int _lastSolved;
    internal bool IsBuildingChain => SolvingChainIndex == 0 && _lastSolved == 0;

    public ClientCard GetCurrentChainCard() =>
        IsBuildingChain && CurrentChain.Count > 0 ? CurrentChain[^1] : null;

    public ClientCard GetCurrentSolvingChainCard() =>
        SolvingChainIndex > 0 && SolvingChainIndex <= CurrentChain.Count ? CurrentChain[SolvingChainIndex - 1] : null;

    public ChainInfo GetCurrentSolvingChainInfo() =>
        SolvingChainIndex > 0 && SolvingChainIndex <= CurrentChainInfo.Count ? CurrentChainInfo[SolvingChainIndex - 1] : null;

    public bool IsCurrentSolvingChainNegated() =>
        SolvingChainIndex > 0 && NegatedChainIndexList.Contains(SolvingChainIndex);

    internal void AppendLink(ChainInfo info)
    {
        CurrentChain.Add(info.RelatedCard);
        CurrentChainInfo.Add(info);
        LastChainPlayer = info.ActivatePlayer;
        LastChainTargets.Clear();
        ChainTargetOnly.Clear();
    }

    internal bool IsPendingLink(int link) =>
        link > 0 && link <= CurrentChainInfo.Count && (_lastSolved == 0 || link < _lastSolved);

    internal bool BeginResolution(int link)
    {
        if (!IsPendingLink(link) || SolvingChainIndex != 0)
            return false;

        SolvingChainIndex = link;
        LastChainTargets.Clear();
        ChainTargetOnly.Clear();
        foreach (var target in CurrentChainInfo[link - 1].Targets)
            ChainTargetOnly.Add(target);
        return true;
    }

    internal void FinishResolution()
    {
        _lastSolved = SolvingChainIndex;
        SolvingChainIndex = 0;
        LastChainTargets.Clear();
        ChainTargetOnly.Clear();
    }

    internal void AddChainTarget(ClientCard card)
    {
        if (!LastChainTargets.Contains(card))
            LastChainTargets.Add(card);
        if (!ChainTargets.Contains(card))
            ChainTargets.Add(card);
        if (!ChainTargetOnly.Contains(card))
            ChainTargetOnly.Add(card);

        var info = IsBuildingChain && CurrentChainInfo.Count > 0
            ? CurrentChainInfo[^1] : GetCurrentSolvingChainInfo();
        if (info != null && !info.Targets.Contains(card))
            info.Targets.Add(card);
    }

    internal void ClearChain()
    {
        LastChainPlayer = -1;
        LastChainLocation = 0;
        CurrentChain.Clear();
        CurrentChainInfo.Clear();
        ChainTargets.Clear();
        LastChainTargets.Clear();
        ChainTargetOnly.Clear();
        SolvingChainIndex = 0;
        _lastSolved = 0;
        NegatedChainIndexList.Clear();
    }
}
