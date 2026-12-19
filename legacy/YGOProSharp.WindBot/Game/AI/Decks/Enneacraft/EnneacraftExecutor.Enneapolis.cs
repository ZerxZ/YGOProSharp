namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private IList<ClientCard> SelectOpeningPolisReturn(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> scales = cards.Where(c => c != null && IsPendulumScale(c))
            .OrderBy(c => c.Sequence)
            .Take(2)
            .ToList();

        openingReturnExpected.Clear();
        openingReturnMovedCount = 0;
        foreach (ClientCard card in scales)
        {
            int count;
            openingReturnExpected.TryGetValue(card.Id, out count);
            openingReturnExpected[card.Id] = count + 1;
        }
        return scales;
    }

    private IList<ClientCard> SelectRecoveryPolisReturn(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> selected = cards.Where(c => c != null && c.Controller == 0
                && c.Location == CardLocation.MonsterZone
                && c.IsFaceup() && IsEnneacraftMonster(c))
            .OrderBy(DeploymentPriority)
            .Take(max)
            .ToList();

        recoveryReturnExpected.Clear();
        recoveryReturnMovedCount = 0;
        foreach (ClientCard card in selected)
        {
            int count;
            recoveryReturnExpected.TryGetValue(card.Id, out count);
            recoveryReturnExpected[card.Id] = count + 1;
        }
        return selected;
    }

    private IList<ClientCard> SelectEnneapolisFlippedMonster(IList<ClientCard> cards,
        int min, int max)
    {
        ClientCard target = cards.Where(c => c != null && c.Controller == 0
                && c.Location == CardLocation.MonsterZone && IsEnneacraftMonster(c))
            .OrderBy(PolisRecyclePriority)
            .FirstOrDefault();
        if (target == null)
            target = cards[0];

        enneapolisDestination = CanMoveFlippedToScale(target)
            ? EnneapolisDestination.PendulumZone
            : EnneapolisDestination.Hand;
        optionMode = OptionMode.EnneapolisDestination;
        return new List<ClientCard> { target };
    }
}
