namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (IsRemovalPrompt(Duel.GetCurrentSolvingChainInfo(), hint))
        {
            var targets = GetEnemyTargetPriority(cards);
            if (targets.Count > 0) return Util.CheckSelectCount(targets, cards, min, max);
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private static bool IsRemovalPrompt(ChainInfo chain, int hint) =>
        chain is { ActivatePlayer: 0 } && (hint switch
        {
            HintMsg.Destroy => chain.IsActivateCode(CardId.MinervaTheExalted, CardId.Ryko),
            HintMsg.Remove => chain.IsActivateCode(CardId.TrishulaDragonOfTheIceBarrier),
            _ => false
        });

    public override bool OnSelectYesNo(int desc)
    {
        ChainInfo solvingChain = Duel.GetCurrentSolvingChainInfo();
        if (solvingChain != null && solvingChain.ActivatePlayer == 0 &&
            solvingChain.IsActivateCode(CardId.MinervaTheExalted, CardId.Ryko))
        {
            return Enemy.GetFieldCount() > 0;
        }

        return base.OnSelectYesNo(desc);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        if ((cardId == CardId.PerformageTrickClown ||
             cardId == CardId.Felis ||
             cardId == CardId.Lumina ||
             cardId == CardId.Minerva ||
             cardId == CardId.Ryko ||
             cardId == CardId.GlowUpBulb) &&
            positions.Contains(CardPosition.FaceUpDefence))
        {
            return CardPosition.FaceUpDefence;
        }

        return base.OnSelectPosition(cardId, positions);
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle() &&
            attacker.HasAttribute(CardAttribute.Light) &&
            Bot.HasInHand(CardId.Honest) &&
            !DefaultCheckWhetherCardIdIsNegated(CardId.Honest))
        {
            attacker.RealPower += defender.Attack;
        }

        return base.OnPreBattleBetween(attacker, defender);
    }
}
