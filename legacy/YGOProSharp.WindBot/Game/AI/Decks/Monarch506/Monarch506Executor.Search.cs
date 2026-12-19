namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private IList<ClientCard> SelectFearMongerRevival(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<int> priority = DiskCommanderEffectAvailable
            ? [CardId.DestinyHERODiskCommander, CardId.DestinyHEROMalicious]
            : [CardId.DestinyHEROMalicious, CardId.DestinyHERODiskCommander];
        var targets = Util.SelectPreferredCards(priority, cards, min, max);
        return Util.CheckSelectCount(targets, cards, min, max);
    }

    private IList<ClientCard> SelectSanganSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<int> priority = [];
        if (Util.GetProblematicEnemyMonster(0, true) != null ||
            Util.IsOneEnemyBetter())
        {
            priority.Add(CardId.NeoSpacianGrandMole);
            priority.Add(CardId.DDWarriorLady);
        }
        if (!Bot.HasInGraveyard(CardId.TreebornFrog) &&
            Bot.HasInDeck(CardId.TreebornFrog))
            priority.Add(CardId.TreebornFrog);
        if (!UseNerfedCardEffects &&
            Bot.HasInHand(CardId.DestinyDraw) &&
            !Bot.HasInGraveyard(CardId.DestinyHEROMalicious) &&
            Bot.HasInDeck(CardId.DestinyHEROMalicious))
            priority.Add(CardId.DestinyHEROMalicious);
        if (DiskCommanderEffectAvailable &&
            Bot.HasInGraveyard(CardId.DestinyHERODiskCommander))
            priority.Add(CardId.DestinyHEROFearMonger);
        if (!UseNerfedCardEffects &&
            Enemy.GetGraveyardMonsters().Count > 0)
            priority.Add(CardId.DDCrow);
        priority.AddRange(new[]
        {
            CardId.SpiritReaper,
            CardId.DDWarriorLady,
            CardId.NeoSpacianGrandMole,
            CardId.DestinyHEROFearMonger,
            CardId.DestinyHEROMalicious,
            CardId.DestinyHERODiskCommander,
            CardId.TreebornFrog,
            CardId.DDCrow,
            CardId.Sangan
        });
        IList<ClientCard> targets = Util.SelectPreferredCards(
            priority, cards, min, max);
        return Util.CheckSelectCount(targets, cards, min, max);
    }
}
