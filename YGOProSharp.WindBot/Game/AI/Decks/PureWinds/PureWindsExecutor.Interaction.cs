namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        ClientCard currentChainCard = Duel.GetCurrentChainCard();
        if (currentChainCard != null &&
            currentChainCard.Controller == 0 &&
            currentChainCard.IsCode(CardId.MistWurm) &&
            hint == HintMsg.ReturnToHand)
        {
            List<ClientCard> targets = new List<ClientCard>();
            ClientCard problematic = Util.GetProblematicEnemyCard();
            if (problematic != null && cards.Contains(problematic))
                targets.Add(problematic);
            targets.AddRange(cards
                .Where(card => !targets.Contains(card))
                .OrderByDescending(card => card.IsMonsterDangerous())
                .ThenByDescending(card => card.IsFloodgate())
                .ThenByDescending(card => card.GetDefensePower()));
            return Util.CheckSelectCount(targets, cards, min, max);
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private bool ForbiddenChaliceeff()
    {
        if (Duel.LastChainPlayer == 1)
        {
            var target = Util.GetProblematicEnemyMonster(0, true);
            if (target != null && !target.IsShouldNotBeSpellTrapTarget() && Duel.CurrentChain.Contains(target))
            {
                AI.SelectCard(target);
                return true;
            }
        }
        return false;
    }

    private bool CosmicCycloneeff()
    {
        if (Bot.LifePoints <= 1000 || Duel.CurrentChain.Any(card => card.IsCode(CardId.CosmicCyclone)))
            return false;
        int[] floodgates = [CardId.SkillDrain, CardId.SoulDrain, CardId.Rivalry, CardId.OnlyOne];
        if (Enemy.HasInSpellZone(floodgates))
        {
            AI.SelectCard(floodgates);
            return true;
        }
        if (Bot.HasInSpellZone(CardId.OldEntityHastorr))
        {
            AI.SelectCard(CardId.OldEntityHastorr);
            return true;
        }
        return DefaultMysticalSpaceTyphoon();
    }
}
