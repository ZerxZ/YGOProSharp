namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private bool LightStageEffect()
    {
        if (Card.Location == CardLocation.Hand || Card.IsFacedown())
        {
            ClientCard field = Bot.GetFieldSpellCard();
            if ((field?.IsCode(CardId.OrcustratedBabel) ?? false) && Bot.GetMonsterCount() > 1)
                return false;
            if (field?.IsCode(CardId.TrickstarLightStage) == true
                && Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.TrickstarCandina)
                && Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.TrickstarCarobein))
                return false;
            AI.SelectYesNo(true);
            if (Bot.HasInHandOrHasInMonstersZone(CardId.TrickstarCandina))
                AI.SelectCard(CardId.TrickstarCarobein);
            else
                AI.SelectCard(CardId.TrickstarCandina);
            return true;
        }
        var target = Enemy.GetSpells().FirstOrDefault(card => card.IsFacedown());
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool CarobeinSummon() => Bot.HasInMonstersZone(CardId.TrickstarCandina)
        ? Bot.HasInExtra(CardId.KnightmarePhoenix)
        : !NormalSummoned && Bot.Hand.IsExistingMatchingCard(card => card.Level <= 4);
    private bool CandinaSummon() => OtherSummon();

    private bool CandinaEffect()
    {
        AI.SelectCard(CardId.TrickstarLightStage);
        return true;
    }
}
