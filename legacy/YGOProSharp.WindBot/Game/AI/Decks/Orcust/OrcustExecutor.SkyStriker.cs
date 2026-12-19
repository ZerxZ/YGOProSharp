namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    private bool EngageEffect()
    {
        bool needProtection = Bot.HasInHand(CardId.ArmageddonKnight) || Bot.HasInHand(CardId.TrickstarCandina)
            || Bot.HasInHandOrInGraveyard(CardId.DestrudoTheLostDragonsFrisson)
            && Bot.Hand.IsExistingMatchingCard(card => card.Level <= 4);
        AI.SelectCard(needProtection ? CardId.SkyStrikerMechaEagleBooster : CardId.SkyStrikerMechaHornetDrones);
        AI.SelectYesNo(true);
        return true;
    }

    private bool DronesEffectFirst()
    {
        return Bot.GetMonsterCount() == 0;
    }

    private bool DronesEffect()
    {
        return !Bot.HasInHand(CardId.ArmageddonKnight) && !Bot.HasInHand(CardId.TrickstarCandina);
    }

    private bool EagleBoosterEffect()
    {
        if (Duel.LastChainPlayer != 1)
            return false;
        ClientCard target = Bot.GetMonstersInExtraZone().GetFirstMatchingCard(
            card => Duel.CurrentChain.Contains(card) || card.IsCode(CardId.KnightmareMermaid));
        if (target != null)
        {
            AI.SelectCard(target);
            return true;
        }
        return false;
    }
}
