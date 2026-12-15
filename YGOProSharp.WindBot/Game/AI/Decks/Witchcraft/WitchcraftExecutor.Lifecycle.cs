namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // go first
    public override bool OnSelectHand()
    {
        return true;
    }

    // reset the negated card in case of activated again
    public override void OnChainEnd()
    {
        currentNegatingIdList.Clear();
        base.OnChainEnd();
    }

    public override void OnChainSolved(int chainIndex)
    {
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null && currentChain.ActivatePlayer == 1)
        {
            if (Duel.IsCurrentSolvingChainNegated())
            {
                // MagiciansLeftHand / MagicianRightHand
                if (!MagicianRightHand_used && currentChain.IsSpell())
                {
                    if (Bot.MonsterZone.GetFirstMatchingCard(c => c.HasRace(CardRace.SpellCaster) && c.IsFaceup()) != null
                        && Bot.HasInSpellZone(CardId.MagicianRightHand, true))
                    {
                        Logger.DebugWriteLine("MagicianRightHand negate: " + currentChain.RelatedCard.Name ?? "???");
                        MagicianRightHand_used = true;
                    }
                }
                if (!MagiciansLeftHand_used && currentChain.IsTrap() && currentChain.ActivatePlayer == 1)
                {
                    if (Bot.MonsterZone.GetFirstMatchingCard(c => c.HasRace(CardRace.SpellCaster) && c.IsFaceup()) != null
                        && Bot.HasInSpellZone(CardId.MagiciansLeftHand, true))
                    {
                        Logger.DebugWriteLine("MagiciansLeftHand negate: " + currentChain.RelatedCard.Name ?? "???");
                        MagiciansLeftHand_used = true;
                    }
                }
            }

        }
        base.OnChainSolved(chainIndex);
    }

    // new turn reset
    public override void OnNewTurn()
    {
        MadameVerreGainedATK = false;
        summoned = false;
        MagiciansLeftHand_used = false;
        MagicianRightHand_used = false;

        FirstCheckSS.Clear();
        UseSSEffect.Clear();
        ActivatedCards.Clear();
        currentNegatingIdList.Clear();
        base.OnNewTurn();
    }
}
