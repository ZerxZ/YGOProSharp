namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool KagariSummon()
    {
        if (KagariSummoned)
            return false;
        if (!Bot.HasInGraveyard(new[]
        {
            CardId.Engage,
            CardId.HornetDrones,
            CardId.WidowAnchor,
            CardId.Afterburners,
            CardId.JammingWaves
        }))
            return false;
        KagariSummoned = true;
        return true;
    }

    private bool KagariEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        ClientCard target = Bot.GetGraveyardSpells().FirstOrDefault(card => card.IsCode(CardId.Engage));
        if (target == null && EmptyMainMonsterZone() && Util.GetProblematicEnemyMonster() != null)
            target = Bot.GetGraveyardSpells().FirstOrDefault(card => card.IsCode(CardId.Afterburners));
        if (target == null && EmptyMainMonsterZone() && Util.GetProblematicEnemySpell() != null)
            target = Bot.GetGraveyardSpells().FirstOrDefault(card => card.IsCode(CardId.JammingWaves));
        if (target != null)
            AI.SelectCard(target);
        else
            AI.SelectCard(CardId.HornetDrones, CardId.WidowAnchor, CardId.SharkCannon, CardId.Engage);
        return true;
    }

    private bool HayateSummon()
    {
        if (Util.IsTurn1OrMain2())
            return false;
        if (HaveThreeSpellsInGrave() && !Util.IsAllEnemyBetter())
            return false;
        HayateSummoned = true;
        return true;
    }

    private bool HayateEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        if (Bot.HasInMonstersZone(CardId.BorrelswordDragon, true) &&
            !Bot.HasInGraveyard(CardId.Raye) && Bot.HasInDeck(CardId.Raye))
            AI.SelectCard(CardId.Raye);
        else if (!KagariSummoned && !Bot.HasInGraveyard(CardId.Engage) && Bot.HasInDeck(CardId.Engage))
            AI.SelectCard(CardId.Engage);
        else if (!HaveThreeSpellsInGrave())
            AI.SelectCard(CardId.Engage, CardId.WidowAnchor, CardId.HornetDrones, CardId.SharkCannon);
        else if (!Bot.HasInGraveyard(CardId.Raye) && Bot.HasInDeck(CardId.Raye))
            AI.SelectCard(CardId.Raye);
        else
            AI.SelectCard(CardId.Engage, CardId.WidowAnchor, CardId.HornetDrones, CardId.SharkCannon);
        return true;
    }

    private bool ShizukuSummon()
    {
        if (ShizukuSummoned || !Util.IsTurn1OrMain2())
            return false;
        ShizukuSummoned = true;
        return true;
    }

    private bool ShizukuFirstEndPhaseEffect()
    {
        if (Duel.Player != 0 || Duel.Phase != DuelPhase.End ||
            DefaultCheckWhetherCardIsNegated(Card) ||
            !Bot.HasInSpellZone(CardId.Multirole, true, true) ||
            Bot.HasInGraveyard(CardId.WidowAnchor) || !Bot.HasInDeck(CardId.WidowAnchor) ||
            Bot.GetSpellCountWithoutField() >= 5)
            return false;
        AI.SelectCard(CardId.WidowAnchor);
        return true;
    }

    private bool WidowAnchorEndPhaseEffect()
    {
        if (Duel.Player != 0 || Duel.Phase != DuelPhase.End ||
            Card.Location != CardLocation.Hand ||
            !Bot.HasInSpellZone(CardId.Multirole, true, true) ||
            Bot.HasInGraveyard(CardId.WidowAnchor) ||
            Bot.GetSpellCountWithoutField() >= 5)
            return false;
        AI.SelectCard(CardId.Shizuku);
        return true;
    }

    private bool ShizukuEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        AI.SelectCard(GetSkyStrikerSearchPriority(true));
        return true;
    }
}
