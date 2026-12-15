namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private IList<ClientCard> SelectEnemyMonster(IList<ClientCard> cards, int min, int max)
    {
        ClientCard target = Util.GetProblematicEnemyCard();
        if (target == null || !cards.Contains(target))
            target = Util.GetBestEnemyCard();
        if (target == null || !cards.Contains(target))
            target = cards.Where(c => c != null && c.Controller == 1)
                .OrderByDescending(c => c.Attack)
                .FirstOrDefault();
        if (target == null)
            target = cards[0];
        return new List<ClientCard> { target };
    }

    private IList<ClientCard> SelectEnemySpellTrap(IList<ClientCard> cards, int min, int max)
    {
        ClientCard target = Util.GetBestEnemyCard();
        if (target == null || !cards.Contains(target))
            target = cards.FirstOrDefault(c => c != null && c.Controller == 1);
        if (target == null)
            target = cards[0];
        return new List<ClientCard> { target };
    }

    private IList<ClientCard> SelectAizaReturn(IList<ClientCard> cards, int min, int max)
    {
        int limit = Math.Min(max, 3);
        List<ClientCard> selected = new List<ClientCard>();

        foreach (ClientCard card in cards.Where(c => c != null && c.Controller == 0
            && Duel.ChainTargets.Contains(c)).OrderBy(c => IsCore(c.Id) ? 0 : 1))
        {
            if (selected.Count >= limit)
                break;
            selected.Add(card);
        }

        foreach (ClientCard card in cards.Where(c => c != null && c.Controller == 1)
            .OrderByDescending(c => c.Attack))
        {
            if (selected.Count >= limit)
                break;
            if (!selected.Contains(card))
                selected.Add(card);
        }

        foreach (ClientCard card in cards.Where(c => c != null && c.Controller == 0)
            .OrderBy(c => IsCore(c.Id) ? 1 : 0))
        {
            if (selected.Count >= min || selected.Count >= limit)
                break;
            if (!selected.Contains(card))
                selected.Add(card);
        }
        return selected;
    }

    private IList<ClientCard> SelectFlipEffectCards(ClientCard solvingCard,
        IList<ClientCard> cards, int min, int max)
    {
        if ((solvingCard.IsCode(CardId.Ekto) || solvingCard.IsCode(CardId.Proto))
            && cards.Any(c => c != null && c.Controller == 1
                && c.Location == CardLocation.MonsterZone))
        {
            return SelectEnemyMonster(cards, min, max);
        }

        if (solvingCard.IsCode(CardId.Trito)
            && cards.Any(c => c != null && c.Controller == 1
                && c.Location == CardLocation.SpellZone))
        {
            pendingTritoSpecialSet = true;
            return SelectEnemySpellTrap(cards, min, max);
        }

        if (solvingCard.IsCode(CardId.Enato)
            && cards.Any(c => c != null && c.Controller == 1
                && (c.Location == CardLocation.Grave
                    || c.Location == CardLocation.Removed)))
        {
            return SelectEnemyGraveOrBanished(cards, min, max);
        }

        return null;
    }
}
