namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    private IList<ClientCard> SelectEvenlyMatched(CardSelectionPrompt prompt)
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
        bool canUsePluginToSpSummonDeadnader = Bot.Graveyard.Any(c => c != null && c.IsCanRevive() && c.IsCode(CardId.RyzealDeadnader));
        canUsePluginToSpSummonDeadnader |= Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDeadnader));

        List<ClientCard> faceUpSpells = Bot.GetSpells().Where(c => c.IsFaceup()).ToList();
        banishList.AddRange(Util.ShuffleList(faceUpSpells));
        List<ClientCard> faceDownSpells = Bot.GetSpells().Where(c => c.IsFacedown()
            && !(canUsePluginToSpSummonDeadnader && c.IsCode(CardId.RyzealPlugIn))).ToList();
        banishList.AddRange(Util.ShuffleList(faceDownSpells));

        List<ClientCard> uniqueMainMonster = botMonsters.Where(card => !banishList.Contains(card)
            && !card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && !Bot.HasInDeck(card.GetNonAltartCode())).ToList();
        uniqueMainMonster.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(uniqueMainMonster);

        List<ClientCard> dumpExtraMonsterList = botMonsters.Where(card => !banishList.Contains(card)
            && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && Bot.HasInExtra(card.Id)).ToList();
        dumpExtraMonsterList.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(dumpExtraMonsterList);

        List<ClientCard> uniqueExtraMonsterList = botMonsters.Where(card => !banishList.Contains(card)
            && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && !Bot.HasInExtra(card.Id)).ToList();
        uniqueExtraMonsterList.Sort(CardContainer.CompareCardAttack);
        banishList.AddRange(uniqueExtraMonsterList);

        return Util.CheckSelectCount(banishList, cards, min, max);
    }

    private IList<ClientCard> SelectActivationCost(CardSelectionPrompt prompt)
    {
        var (cards, min, max, hint, _) = prompt;
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (lastChainCard != null)
        {
            // handle for RyzealDeadnader
            if (lastChainCard.Controller == 0 && lastChainCard.IsCode(CardId.RyzealDeadnader))
            {
                if (hint == HintMsg.RemoveXyz)
                {
                    if (deadnaderDestroySelf != null)
                    {
                        ClientCard detachTarget = cards.FirstOrDefault(c => c.IsCode(CardId.MereologicAggregator, CardId.TwinsOfTheEclipse));
                        if (detachTarget != null)
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { detachTarget }, cards, min, max);
                        }
                    }
                    List<ClientCard> targets = cards.OrderBy(c => c.Attack).ToList();
                    return Util.CheckSelectCount(targets, cards, min, max);
                } else if (hint == HintMsg.Destroy)
                {
                    if (deadnaderDestroySelf != null && cards.Contains(deadnaderDestroySelf))
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { deadnaderDestroySelf }, cards, min, max);
                    }
                    List<ClientCard> targetList = CanDestroyList();
                    foreach (ClientCard target in targetList)
                    {
                        if (cards.Contains(target))
                        {
                            currentDestroyCardList.Add(target);
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                }
            }

            if (hint == HintMsg.RemoveXyz && Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn))
            {
                List<int> checkRyzealIdList = new List<int> { CardId.NodeRyzeal, CardId.ThodeRyzeal, CardId.ExRyzeal };
                foreach (int checkId in checkRyzealIdList)
                {
                    if (!activatedCardIdList.Contains(checkId))
                    {
                        ClientCard target = cards.FirstOrDefault(c => c.IsCode(checkId));
                        if (target != null)
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                }
            }
        }
        return null;
    }

    private IList<ClientCard> SelectSpecialSummon(CardSelectionPrompt prompt, ChainInfo currentSolvingChain)
    {
        var (cards, min, max, _, _) = prompt;
        if (currentSolvingChain.IsActivateCode(CardId.IceRyzeal))
        {
            ClientCard thode = cards.FirstOrDefault(c => c.IsCode(CardId.ThodeRyzeal));
            ClientCard ex = cards.FirstOrDefault(c => c.IsCode(CardId.ExRyzeal));
            ClientCard node = cards.FirstOrDefault(c => c.IsCode(CardId.NodeRyzeal));
            if (thode != null)
            {
                bool flag = !activatedCardIdList.Contains(CardId.ThodeRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.ThodeRyzeal);
                flag |= Bot.HasInHand(CardId.ExRyzeal) && !spSummonedCardIdList.Contains(CardId.ExRyzeal);
                flag |= ex == null && node == null;
                if (flag)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { thode }, cards, min, max);
                }
            }
            if (ex != null)
            {
                bool flag = !activatedCardIdList.Contains(CardId.ExRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.ExRyzeal);
                flag |= Bot.HasInHand(CardId.ThodeRyzeal) && !spSummonedCardIdList.Contains(CardId.ThodeRyzeal);
                flag |= thode == null && node == null;
                if (flag)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { ex }, cards, min, max);
                }
            }
            if (node != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { node }, cards, min, max);
            }
        }

        if (currentSolvingChain.IsActivateCode(CardId.TwinsOfTheEclipse))
        {
            ClientCard target = TwinsOfTheEclipseRebornTarget(new List<ClientCard>(cards));

            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
        }
        return null;
    }

    private IList<ClientCard> SelectTacticsReturn(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        foreach (ClientCard hand in cards)
        {
            RecordEnemyDeckType(hand);
        }
        return Util.CheckSelectCount(Util.ShuffleList(cards), cards, min, max);
    }

    private IList<ClientCard> SelectDugaresTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        ClientCard maxAttackMonster = cards.Where(c => c != null && (c.HasPosition(CardPosition.FaceUpAttack) || !summonThisTurn.Contains(c)))
            .OrderByDescending(c => c.Attack).FirstOrDefault();
        if (maxAttackMonster != null)
        {
            return Util.CheckSelectCount(new List<ClientCard> { maxAttackMonster }, cards, min, max);
        }
        return null;
    }

    public override void OnSelectChain(IList<ClientCard> cards)
    {
        if (cards != null && cards.Count() > 0)
        {
            currentCanActivateEffect.Clear();
            currentCanActivateEffect.AddRange(cards);
        }
        base.OnSelectChain(cards);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var link = Duel.GetCurrentSolvingChainInfo();
        var selected = link == null ? SelectActivationCost(prompt) : SelectResolution(link, prompt);
        return selected ?? base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private IList<ClientCard> SelectResolution(ChainInfo link, CardSelectionPrompt prompt)
    {
        // 场地魔法会插入选宿主、取除素材两次询问，优先于正在处理的卡片效果。
        if (botSolvingCross && SelectCrossMaterial(prompt) is { } cross) return cross;
        if (link.ActivatePlayer == 1 && link.IsActivateCode(_CardId.EvenlyMatched))
            return SelectEvenlyMatched(prompt);

        if (link.ActivatePlayer == 0)
        {
            var result = prompt.Hint switch
            {
                HintMsg.AddToHand => SelectSearch(link, prompt),
                HintMsg.SpSummon => SelectSpecialSummon(prompt, link),
                HintMsg.ToDeck when link.IsActivateCode(CardId.TripleTacticsTalent) => SelectTacticsReturn(prompt),
                HintMsg.XyzMaterial when link.IsActivateCode(CardId.RyzealDeadnader, CardId.RyzealDuodrive, CardId.RyzealPlugIn)
                    => SelectXyzMaterial(prompt),
                HintMsg.RemoveXyz when link.IsActivateCode(CardId.RyzealDuodrive) => SelectDuodriveDetach(prompt),
                _ => null
            };
            if (result != null) return result;
            if (prompt.Cards.All(c => c.Location == CardLocation.MonsterZone))
            {
                if (link.IsActivateCode(CardId.RyzealPlugIn)) return SelectPlugInRecipient(prompt);
                if (link.IsActivateCode(CardId.Number60DugaresTheTimeless)) return SelectDugaresTarget(prompt);
            }
        }

        if (prompt.Hint is HintMsg.ToDeck or HintMsg.ToGrave or HintMsg.Discard && prompt.AllFromOurHand)
            return SelectHandCost(prompt);
        return null;
    }
}
