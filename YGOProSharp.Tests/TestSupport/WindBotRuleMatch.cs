using WindBot.Game;
using WindBot.Game.AI;
using ClientCard = WindBot.Game.ClientCard;

namespace YGOProSharp.Tests.TestSupport;

// 使用内置执行器注册表，内部类与公开类走相同入口。卡片属性只从测试帧读取。
internal sealed class WindBotRuleMatch : IDisposable
{
    private readonly WindBotTestMatch match = new(null);
    public GameAI AI => match.Legacy.AI;
    public WindBot.Game.Duel Duel => match.Legacy.Duel;
    public ClientField Bot => Duel.Fields[0];
    public Executor Rules { get; }

    public WindBotRuleMatch(string deck, string? expectedFile = null)
    {
        AI.Game.Deck = deck;
        Rules = DecksManager.Instantiate(AI, Duel);
        Assert.Equal(expectedFile ?? "AI_" + deck.Replace(" ", ""), Rules.Deck);
        Duel.Player = 0;
        Duel.Turn = 1;
        Duel.Phase = DuelPhase.Main1;
        Rules.OnNewTurn();
    }

    public bool Activate(ClientCard card, int description = 0) =>
        TryRule(ExecutorType.Activate, card, description);

    public bool TryRule(ExecutorType type, ClientCard card, int description = 0)
    {
        Rules.SetCard(type, card, description);
        return Rules.Executors.Any(r => r.Type == type && r.CardId == card.Id && (r.Func == null || r.Func()));
    }

    public ClientCard Pick(int hint, params ClientCard[] cards) =>
        Assert.Single(Rules.OnSelectCard(cards, 1, 1, hint, false));

    public int Preselected(int hint, CardLocation zone, params int[] codes)
    {
        var cards = codes.Select((id, i) => new ClientCard(id, zone, i)).ToList();
        return Assert.Single(AI.OnSelectCard(cards, 1, 1, hint, false)).Id;
    }

    public void Dispose() => match.Dispose();
}
