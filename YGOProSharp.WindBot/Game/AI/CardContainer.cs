namespace WindBot.Game.AI;

public static class CardContainer
{
    public static int CompareCardAttack(ClientCard cardA, ClientCard cardB) =>
        cardA.Attack.CompareTo(cardB.Attack);

    public static int CompareCardAttackPower(ClientCard cardA, ClientCard cardB) =>
        cardA.GetAttackPower().CompareTo(cardB.GetAttackPower());

    public static int CompareCardLevel(ClientCard cardA, ClientCard cardB) =>
        cardA.Level.CompareTo(cardB.Level);

    public static int CompareCardLink(ClientCard cardA, ClientCard cardB) =>
        cardA.LinkCount.CompareTo(cardB.LinkCount);

    public static int CompareDefensePower(ClientCard cardA, ClientCard cardB) =>
        Nullable.Compare(cardA?.GetDefensePower(), cardB?.GetDefensePower());

    // 协议已公开卡号即可查找。卡号 0 仅表示未知的占位卡。
    internal static bool MatchesCode(ClientCard card, int id) => card is { Id: > 0 } && card.IsCode(id);

    internal static bool MatchesCode(ClientCard card, IList<int> ids) => card is { Id: > 0 } && card.IsCode(ids);

    public static bool ContainsCardWithId(this IEnumerable<ClientCard> cards, int id) =>
        cards.Any(card => MatchesCode(card, id));

    public static int GetCardCount(this IEnumerable<ClientCard> cards, int id) =>
        cards.Count(card => MatchesCode(card, id));

    public static int GetCardCount(this IEnumerable<ClientCard> cards, IList<int> ids) =>
        cards.Count(card => MatchesCode(card, ids));

    internal static IEnumerable<ClientCard> KnownMonsters(this IEnumerable<ClientCard> cards) =>
        cards.Where(card => card?.Data != null && card.HasType(CardType.Monster));

    public static List<ClientCard> GetMonsters(this IEnumerable<ClientCard> cards) => cards.KnownMonsters().ToList();

    public static List<ClientCard> GetFaceupPendulumMonsters(this IEnumerable<ClientCard> cards) =>
        cards.KnownMonsters().Where(card => card.IsFaceup() && card.HasType(CardType.Pendulum)).ToList();

    private static IEnumerable<ClientCard> VisibleMonsters(IEnumerable<ClientCard> cards, bool canBeTarget) =>
        cards.KnownMonsters().Where(card => card.IsFaceup() && (!canBeTarget || !card.IsShouldNotBeTarget()));

    public static ClientCard GetHighestAttackMonster(this IEnumerable<ClientCard> cards, bool canBeTarget = false) =>
        VisibleMonsters(cards, canBeTarget).MaxBy(card => card.Attack);

    public static ClientCard GetHighestDefenseMonster(this IEnumerable<ClientCard> cards, bool canBeTarget = false) =>
        VisibleMonsters(cards, canBeTarget).MaxBy(card => card.Defense);

    public static ClientCard GetLowestAttackMonster(this IEnumerable<ClientCard> cards, bool canBeTarget = false) =>
        VisibleMonsters(cards, canBeTarget).MinBy(card => card.Attack);

    public static ClientCard GetLowestDefenseMonster(this IEnumerable<ClientCard> cards, bool canBeTarget = false) =>
        VisibleMonsters(cards, canBeTarget).MinBy(card => card.Defense);

    private static ClientCard FirstVisible(IEnumerable<ClientCard> cards, bool canBeTarget, Func<ClientCard, bool> filter) =>
        cards.FirstOrDefault(card => card?.Data != null && card.IsFaceup() && filter(card)
            && (!canBeTarget || !card.IsShouldNotBeTarget()));

    public static ClientCard GetInvincibleMonster(this IEnumerable<ClientCard> cards, bool canBeTarget = false) =>
        FirstVisible(cards, canBeTarget, static card => card.IsMonsterInvincible());

    public static ClientCard GetDangerousMonster(this IEnumerable<ClientCard> cards, bool canBeTarget = false) =>
        FirstVisible(cards, canBeTarget, static card => card.IsMonsterDangerous());

    public static ClientCard GetFloodgate(this IEnumerable<ClientCard> cards, bool canBeTarget = false) =>
        FirstVisible(cards, canBeTarget, static card => card.IsFloodgate());

    public static ClientCard GetShouldBeDisabledBeforeItUseEffectMonster(this IEnumerable<ClientCard> cards, bool canBeTarget = true) =>
        FirstVisible(cards, canBeTarget, static card => card.IsMonsterShouldBeDisabledBeforeItUseEffect());

    public static ClientCard GetFirstMatchingCard(this IEnumerable<ClientCard> cards, Func<ClientCard, bool> filter) =>
        cards.FirstOrDefault(card => card?.Data != null && filter(card));

    public static ClientCard GetFirstMatchingFaceupCard(this IEnumerable<ClientCard> cards, Func<ClientCard, bool> filter) =>
        FirstVisible(cards, false, filter);

    private static IEnumerable<ClientCard> MatchingCards(IEnumerable<ClientCard> cards, Func<ClientCard, bool> filter) =>
        cards.Where(card => card?.Data != null && filter(card));

    public static IList<ClientCard> GetMatchingCards(this IEnumerable<ClientCard> cards, Func<ClientCard, bool> filter) =>
        MatchingCards(cards, filter).ToList();

    public static int GetMatchingCardsCount(this IEnumerable<ClientCard> cards, Func<ClientCard, bool> filter) =>
        MatchingCards(cards, filter).Count();

    public static bool IsExistingMatchingCard(this IEnumerable<ClientCard> cards, Func<ClientCard, bool> filter, int count = 1) =>
        count <= 0 || MatchingCards(cards, filter).Take(count).Count() == count;

    public static IEnumerable<IEnumerable<T>> GetCombinations<T>(this IEnumerable<T> elements, int k)
    {
        if (k < 0)
            yield break;
        if (k == 0)
        {
            yield return Array.Empty<T>();
            yield break;
        }

        foreach (var group in Choose(elements as IList<T> ?? elements.ToList(), k))
            yield return group;
    }

    // 按候选下标的字典序枚举，保留同名卡的不同副本。每组拥有独立的列表。
    internal static IEnumerable<List<T>> Choose<T>(IList<T> pool, int count)
    {
        if (count < 0 || count > pool.Count)
            yield break;

        int[] indexes = Enumerable.Range(0, count).ToArray();
        while (true)
        {
            var group = new List<T>(count);
            foreach (int index in indexes)
                group.Add(pool[index]);
            yield return group;

            int position = count - 1;
            while (position >= 0 && indexes[position] == pool.Count - count + position)
                position--;
            if (position < 0)
                yield break;
            indexes[position]++;
            for (int i = position + 1; i < count; i++)
                indexes[i] = indexes[i - 1] + 1;
        }
    }
}
