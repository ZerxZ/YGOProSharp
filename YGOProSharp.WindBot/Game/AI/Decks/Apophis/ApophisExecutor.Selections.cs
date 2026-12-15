namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    private IList<ClientCard> SelectAnubisCost(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (anubisTheLastJudgeSpSummoningStep > 0)
        {
            List<int> cardIdList = new List<int> {
                CardId.VerdictOfAnubis, CardId.ApophisTheSwampDeity, CardId.SongsOfTheDominators, CardId.DominusSpark, CardId.DominusImpulse,
                CardId.ApophisTheSerpent, CardId.DominusPurge, _CardId.InfiniteImpermanence, CardId.SolemnReport };
            foreach (int cardId in cardIdList)
            {
                ClientCard card = cards.FirstOrDefault(c => c.IsCode(cardId));
                if (card != null)
                {
                    if (anubisTheLastJudgeSpSummoningStep == 1)
                    {
                        anubisTheLastJudgeSpSummoningStep = 2;
                    }
                    else
                    {
                        anubisTheLastJudgeSpSummoningStep = 0;
                    }
                    return Util.CheckSelectCount(new List<ClientCard> { card }, cards, min, max);
                }
            }
        }
        return null;
    }

    private IList<ClientCard> SelectActivationTarget(CardSelectionPrompt prompt)
    {
        var last = Util.GetLastChainCard();
        if (last?.Controller != 0) return null;
        return last.Id switch
        {
            _CardId.InfiniteImpermanence => SelectImpermanenceTarget(prompt),
            CardId.SPLittleKnight => SelectKnightTarget(prompt),
            CardId.DivineSerpentApophis => SelectSerpentTarget(prompt),
            _ => SelectTrapTarget(prompt, last.Id) ?? SelectExtraDeckTarget(prompt, last.Id)
        };
    }

    private IList<ClientCard> SelectImpermanenceTarget(CardSelectionPrompt prompt)
    {
        var target = GetMonsterListForTargetNegate(true, CardType.Trap).FirstOrDefault(prompt.Cards.Contains)
            ?? GetProblematicEnemyCardList(true, selfType: CardType.Trap).FirstOrDefault(prompt.Cards.Contains);
        if (target == null) return null;
        currentNegateCardList.Add(target);
        return Util.CheckSelectCount([target], prompt.Cards, prompt.Min, prompt.Max);
    }

    private IList<ClientCard> SelectBanishOrder(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        Logger.DebugWriteLine("=== Evenly Matched activated.");
        List<ClientCard> banishList = new List<ClientCard>();
        List<ClientCard> botMonsters = Bot.GetMonsters().Where(card => !card.HasType(CardType.Token)).ToList();
        // monster
        List<ClientCard> faceDownMonsters = botMonsters.Where(card => card.IsFacedown()).ToList();
        banishList.AddRange(faceDownMonsters);
        List<ClientCard> dumpMainMonsterList = botMonsters.Where(card => !banishList.Contains(card)
            && Bot.HasInDeck(card.GetNonAltartCode())).ToList();
        dumpMainMonsterList.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(dumpMainMonsterList);
        // spells
        List<ClientCard> faceUpSpells = Bot.GetSpells().Where(c => c.IsFaceup()).ToList();
        banishList.AddRange(Util.ShuffleList(faceUpSpells));
        // other monster
        List<ClientCard> otherMonsters = botMonsters.Where(card => !banishList.Contains(card)).ToList();
        otherMonsters.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(otherMonsters);
        List<ClientCard> faceDownSpells = Bot.GetSpells().Where(c => c.IsFacedown()).ToList();
        banishList.AddRange(Util.ShuffleList(faceDownSpells));
        return Util.CheckSelectCount(banishList, cards, min, max);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var chain = Duel.GetCurrentSolvingChainInfo();
        var selected = chain?.ActivateController switch
        {
            null => SelectAnubisCost(prompt) ?? SelectActivationTarget(prompt),
            0 => SelectSearchTarget(prompt, chain.ActivateId)
                ?? SelectTrapResolution(prompt, chain.ActivateId)
                ?? SelectExtraDeckResolution(prompt, chain.ActivateId),
            1 when chain.ActivateId == _CardId.EvenlyMatched => SelectBanishOrder(prompt),
            _ => null
        };
        return selected ?? base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
