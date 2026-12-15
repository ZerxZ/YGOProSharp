namespace WindBot.Game.AI.Decks;

internal partial class Chaos408Executor
{
    private IList<ClientCard> SelectCharityDiscards(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> selected = new List<ClientCard>();
        List<ClientCard> graveyardMonsters = Bot.GetGraveyardMonsters();

        if (Bot.HasInHand(CardId.ChaosSorcerer))
            AddMissingChaosAttributes(selected, cards, graveyardMonsters);

        IEnumerable<ClientCard> duplicateCards = cards
            .GroupBy(c => c.Id)
            .Where(group => group.Count() > 1)
            .SelectMany(group => group.Skip(1));
        AddGracefulCharityDiscards(
            selected, duplicateCards, c => true, 2);

        if (!Bot.Hand.Any(c => c.IsMonster()) &&
            Bot.GetMonsterCount() == 0)
            AddGracefulCharityDiscards(selected, cards,
                c => c.IsCode(CardId.CreatureSwap));

        if (Bot.HasInHand(CardId.MagicianOfFaith) &&
            !Bot.Graveyard.Any(c => c.IsSpell()))
            AddGracefulCharityDiscards(
                selected, cards, c => c.IsSpell());

        // 已选中的怪兽也会进入墓地，后续不再重复补同属性。
        AddMissingChaosAttributes(selected, cards, graveyardMonsters);

        if (Bot.GetMonsterCount() > 0 || Util.IsTurn1OrMain2())
            AddGracefulCharityDiscards(selected, cards,
                c => c.IsCode(CardId.CyberDragon));
        if (Bot.GetMonsterCount() == 0)
            AddGracefulCharityDiscards(selected, cards,
                c => c.IsCode(CardId.ZaborgTheThunderMonarch));

        if (Bot.Hand.Count(c => c.IsMonster()) == 1)
            AddGracefulCharityDiscards(selected, cards,
                c => c.IsSpell() || c.IsTrap());
        if (graveyardMonsters.Count < 3)
            AddGracefulCharityDiscards(selected, cards,
                c => c.IsCode(CardId.PotOfAvarice));

        int[] discardOrder =
        {
            CardId.CyberDragon,
            CardId.ChaosSorcerer,
            CardId.SpiritReaper,
            CardId.SmashingGround,
            CardId.ExiledForce,
            CardId.MysticTomato,
            CardId.CreatureSwap,
            CardId.PotOfAvarice
        };
        foreach (int cardId in discardOrder)
            AddGracefulCharityDiscards(
                selected, cards, c => c.IsCode(cardId));

        return Util.CheckSelectCount(selected, cards, min, max);
    }

    private void AddMissingChaosAttributes(List<ClientCard> selected, IList<ClientCard> cards,
        IList<ClientCard> graveyardMonsters)
    {
        foreach (var attribute in new[] { CardAttribute.Light, CardAttribute.Dark })
        {
            if (graveyardMonsters.Any(c => c.HasAttribute(attribute))
                || selected.Any(c => c.IsMonster() && c.HasAttribute(attribute)))
                continue;
            AddGracefulCharityDiscards(selected, cards, c => c.IsMonster() && c.HasAttribute(attribute)
                && (attribute != CardAttribute.Dark || !c.IsCode(CardId.ChaosSorcerer)));
        }
    }

    private IList<ClientCard> SelectConfiscationDiscard(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> targets = new List<ClientCard>();
        targets.AddRange(cards.Where(c =>
            c.IsCode(CardId.GracefulCharity)));
        targets.AddRange(cards.Where(c =>
            c.IsCode(CardId.HeavyStorm)));
        targets.AddRange(cards
            .Where(c => c.IsMonster())
            .OrderByDescending(c => c.Attack));
        targets.AddRange(cards.Where(c =>
            c.IsCode(CardId.ReinforcementOfTheArmy)));
        targets.AddRange(cards.Where(c =>
            c.IsCode(CardId.Confiscation)));
        targets.AddRange(cards.Where(c =>
            c.IsTrap() && !targets.Contains(c)));
        targets.AddRange(cards.Where(c =>
            c.IsSpell() && !targets.Contains(c)));
        targets.AddRange(cards.Where(c => !targets.Contains(c)));
        return Util.CheckSelectCount(targets, cards, min, max);
    }

    private void AddGracefulCharityDiscards(
        List<ClientCard> selected,
        IEnumerable<ClientCard> cards,
        Func<ClientCard, bool> predicate,
        int count = 1)
    {
        foreach (ClientCard card in cards)
        {
            if (selected.Count >= 2 || count == 0)
                return;
            if (selected.Contains(card) || !predicate(card))
                continue;

            selected.Add(card);
            count--;
        }
    }
}
