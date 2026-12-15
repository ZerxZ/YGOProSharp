namespace WindBot.Game.AI;

/// <summary>卡组和脚本共用的局面查询入口。每个实例只读取所绑定的决斗。</summary>
public partial class AIUtil
{
    private readonly ChainQueries _chain;

    public Duel Duel { get; private set; }
    public ClientField Bot { get; private set; }
    public ClientField Enemy { get; private set; }

    public AIUtil(Duel duel)
    {
        Duel = duel;
        Bot = duel.Fields[0];
        Enemy = duel.Fields[1];
        _chain = new ChainQueries(duel);
    }

    public ClientCard GetPZone(int player, int id) =>
        Duel.Fields[player].SpellZone[Duel.IsNewRule ? id * 4 : 6 + id];

    public int GetStringId(int id, int option) => id * 16 + option;

    public bool IsTurn1OrMain2() => Duel.Turn == 1 || Duel.Phase == DuelPhase.Main2;

    public bool IsChainTarget(ClientCard card) => card != null && Duel.ChainTargets.Contains(card);

    public bool IsChainTargetOnly(ClientCard card) =>
        card != null && Duel.ChainTargetOnly.Count == 1 && card == Duel.ChainTargetOnly[0];

    public bool ChainContainsCard(int id) => _chain.Contains([id]);

    public bool ChainContainsCard(int[] ids) => _chain.Contains(ids);

    public bool ChainContainsCard(int id, int player) => _chain.Contains([id], player);

    public int ChainCountPlayer(int player) => _chain.Count(player);

    public bool ChainContainPlayer(int player) => _chain.HasActivation(player);

    public bool HasChainedTrap(int player) => _chain.HasActivation(player, CardType.Trap);

    public ClientCard GetLastChainCard() => Duel.CurrentChain.LastOrDefault();

    // 这些重载只收集命中的偏好。卡组可以先组合多套偏好，再调用 CheckSelectCount 补足数量。
    public IList<ClientCard> SelectPreferredCards(ClientCard preferred, IList<ClientCard> cards, int min, int max) =>
        CardSelectionRules.Match(cards, [preferred], max);

    public IList<ClientCard> SelectPreferredCards(int preferred, IList<ClientCard> cards, int min, int max) =>
        new CardSelector(preferred).Select(cards, 0, max);

    public IList<ClientCard> SelectPreferredCards(IList<ClientCard> preferred, IList<ClientCard> cards, int min, int max) =>
        CardSelectionRules.Match(cards, preferred, max);

    public IList<ClientCard> SelectPreferredCards(IList<int> preferred, IList<ClientCard> cards, int min, int max) =>
        new CardSelector(preferred).Select(cards, 0, max);

    public IList<ClientCard> CheckSelectCount(IList<ClientCard> _selected, IList<ClientCard> cards, int min, int max)
    {
        if (min < 0 || max < min || min > cards.Count)
            return null;
        var selected = CardSelectionRules.Match(cards, _selected, max);
        // 保留旧执行器的补选策略。偏好不足时尽量选满，已足够时不追加。
        if (selected.Count < min)
            CardSelectionRules.Fill(selected, cards, max);
        return selected.Count >= min ? selected : null;
    }

    public List<T> ShuffleList<T>(IList<T> list)
    {
        var result = new List<T>(list);
        ShuffleListInPlace(result);
        return result;
    }

    public void ShuffleListInPlace<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int index = WindBotRuntime.Random.Next(i + 1);
            (list[i], list[index]) = (list[index], list[i]);
        }
    }
}
