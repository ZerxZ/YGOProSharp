namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    // ===== 魔法与陷阱 =====
    private bool HeavyStormActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        int enemyCount = Enemy.GetSpellCount();
        int botCount = Bot.GetSpellCount() -
            (Card.Location == CardLocation.SpellZone ? 1 : 0);
        return enemyCount >= botCount + 2 ||
            Enemy.SpellZone.GetFloodgate() != null;
    }

    private bool DestinyDrawActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        List<int> discardPriority = [];
        bool hasMaliciousRemaining = Bot.HasInDeck(CardId.DestinyHEROMalicious);
        if (hasMaliciousRemaining)
            discardPriority.Add(CardId.DestinyHEROMalicious);
        if (DiskCommanderEffectAvailable && HasRevivalAvailable())
            discardPriority.Add(CardId.DestinyHERODiskCommander);
        if (!hasMaliciousRemaining)
            discardPriority.Add(CardId.DestinyHEROMalicious);
        if (!DiskCommanderEffectAvailable)
            discardPriority.Add(CardId.DestinyHERODiskCommander);
        discardPriority.Add(CardId.DestinyHEROFearMonger);
        discardPriority.Add(CardId.DestinyHEROMalicious);
        discardPriority.Add(CardId.DestinyHERODiskCommander);
        AI.SelectCard(discardPriority);
        return true;
    }

    private bool ReinforcementOfTheArmyActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        List<int> priority = [];
        if (Bot.HasInDeck(CardId.ElementalHEROStratos))
            priority.Add(CardId.ElementalHEROStratos);
        if (Util.GetProblematicEnemyMonster(0, true) != null ||
            Util.IsOneEnemyBetter())
            priority.Add(CardId.DDWarriorLady);
        if (DiskCommanderEffectAvailable &&
            Bot.HasInGraveyard(CardId.DestinyHERODiskCommander))
            priority.Add(CardId.DestinyHEROFearMonger);
        if (Bot.HasInHand(CardId.DestinyDraw))
            priority.Add(CardId.DestinyHERODiskCommander);
        priority.AddRange(new[]
        {
            CardId.DDWarriorLady,
            CardId.DestinyHEROFearMonger,
            CardId.DestinyHERODiskCommander
        });
        AI.SelectCard(priority);
        return true;
    }

    private bool FoolishBurialActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        List<int> priority = [];
        if (!Bot.HasInGraveyard(CardId.TreebornFrog) &&
            Bot.HasInDeck(CardId.TreebornFrog))
            priority.Add(CardId.TreebornFrog);
        if (Bot.GetCardCountInDeck(CardId.DestinyHEROMalicious) >= 2)
            priority.Add(CardId.DestinyHEROMalicious);
        if (DiskCommanderEffectAvailable &&
            HasRevivalAvailable() &&
            Bot.HasInDeck(CardId.DestinyHERODiskCommander))
            priority.Add(CardId.DestinyHERODiskCommander);
        if (priority.Count == 0)
            return false;

        AI.SelectCard(priority);
        return true;
    }
}
