namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    private IList<ClientCard> SelectActivationTarget(CardSelectionPrompt prompt)
    {
        var last = Util.GetLastChainCard();
        if (last?.Controller != 0) return null;
        if (last.IsCode(CardId.PMDR)) return SelectDrillbeamTarget(prompt);
        if (!last.IsCode(_CardId.InfiniteImpermanence)) return null;

        var target = GetMonsterListForTargetNegate(true, CardType.Trap).FirstOrDefault(prompt.Cards.Contains)
            ?? GetProblematicEnemyCardList(true, selfType: CardType.Trap).FirstOrDefault(prompt.Cards.Contains);
        if (target == null) return null;
        currentNegateCardList.Add(target);
        return Util.CheckSelectCount([target], prompt.Cards, prompt.Min, prompt.Max);
    }

    private IList<ClientCard> SelectDrillbeamTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        // negate cards on chain
        foreach (ClientCard card in Duel.CurrentChain)
        {
            if (card.Controller == 1 && card.IsOnField() && card.IsFaceup() && !card.IsDisabled() && !currentNegateCardList.Contains(card)
                && CheckCanBeTargeted(card, true, CardType.Spell) && CheckCardShouldNegate(card) && cards.Contains(card))
            {
                currentNegateCardList.Add(card);
                return Util.CheckSelectCount(new List<ClientCard> { card }, cards, min, max);
            }
        }
        // remove problematic enemy cards
        List<ClientCard> targetList = GetNormalEnemyTargetList(canBeTarget: true, ignoreCurrentDestroy: true, selfType: CardType.Monster, forNegate: false);
        foreach (ClientCard target in targetList)
        {
            if (cards.Contains(target))
            {
                currentNegateCardList.Add(target);
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        // select enemy cards
        List<ClientCard> enemyCards = Util.ShuffleList(cards.Where(c => c.Controller == 1).ToList());
        foreach (ClientCard target in enemyCards)
        {
            if (cards.Contains(target))
            {
                currentNegateCardList.Add(target);
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return null;
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var chain = Duel.GetCurrentSolvingChainInfo();
        var selected = chain?.ActivateController switch
        {
            null => SelectActivationTarget(prompt),
            0 => SelectPrimiteCard(prompt, chain) ?? SelectArchfiendCard(prompt, chain),
            1 => SelectOpponentEffect(prompt, chain),
            _ => null
        };
        return selected ?? base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
