namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool MultiroleActivation()
    {
        return Card.Location == CardLocation.Hand || Card.IsFacedown();
    }

    private bool MultiroleIgnitionEffect()
    {
        if (Card.Location != CardLocation.SpellZone || Card.IsFacedown() ||
            (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2))
            return false;

        ClientCard stolen = Bot.GetMonsters().FirstOrDefault(ControlledEnemyCards.Contains);
        if (stolen != null && Duel.Phase == DuelPhase.Main2)
        {
            AI.SelectCard(stolen);
            return true;
        }

        ClientCard raye = Bot.GetMonsters().FirstOrDefault(card =>
            card.IsCode(CardId.Raye) && Bot.GetMonstersExtraZoneCount() == 0);
        if (raye != null && HasAvailableRayeExtraDeckTarget())
        {
            AI.SelectCard(raye);
            return true;
        }

        ClientCard areaZero = Bot.GetFieldSpellCard();
        if (areaZero != null && areaZero.IsCode(CardId.AreaZero) &&
            Bot.GetMonsterCount() == 0 && Bot.HasInDeck(CardId.Raye))
        {
            AI.SelectCard(areaZero);
            return true;
        }

        bool preserveHornetDrones = HasTopologicComboPayoff() &&
            (TopologicComboStarted || ShouldStartTopologicCombo());
        ClientCard spentSpell = Bot.GetSpells().Where(card =>
            card != Card && card.IsSpell() && !MultiroleSetCards.Contains(card) &&
            !card.IsCode(CardId.WidowAnchor, CardId.Engage) &&
            (!preserveHornetDrones || !card.IsCode(CardId.HornetDrones)))
            .OrderBy(card => card.Id == CardId.MetalfoesFusion ? 0 : 1).FirstOrDefault();
        if (spentSpell != null &&
            (Bot.Graveyard.Count(card => card.IsSpell()) == 2 || spentSpell.Id == CardId.MetalfoesFusion))
        {
            AI.SelectCard(spentSpell);
            return true;
        }
        return false;
    }

    private bool MultiroleEndPhaseEffect()
    {
        return Duel.Phase == DuelPhase.End;
    }
}
