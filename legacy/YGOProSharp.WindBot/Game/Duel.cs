namespace WindBot.Game;

/// <summary>当前席位可见的对局。卡片区域由 Duel.Cards 维护，连锁生命周期由 Duel.Chain 维护。</summary>
public partial class Duel
{
    public bool IsFirst { get; set; }
    public bool IsNewRule { get; set; }
    public bool IsNewRule2020 { get; set; }
    public bool DeckReversed { get; set; }
    public ClientField[] Fields { get; private set; } = [new(), new()];

    public int Turn { get; set; }
    public int Player { get; set; }
    public DuelPhase Phase { get; set; }
    public MainPhase MainPhase { get; set; } = new();
    public BattlePhase BattlePhase { get; set; } = new();

    public int LastSummonPlayer { get; set; } = -1;
    public IList<ClientCard> SummoningCards { get; set; } = [];
    public IList<ClientCard> LastSummonedCards { get; set; } = [];

    public int GetLocalPlayer(int player) => IsFirst ? player : 1 - player;

    internal void Start(int rule)
    {
        Turn = 0;
        Player = 0;
        Phase = 0;
        MainPhase = new MainPhase();
        BattlePhase = new BattlePhase();
        IsNewRule = rule >= 4;
        IsNewRule2020 = rule >= 5;
        DeckReversed = false;
        LastSummonPlayer = -1;
        SummoningCards.Clear();
        LastSummonedCards.Clear();
        ClearChain();
    }
}
