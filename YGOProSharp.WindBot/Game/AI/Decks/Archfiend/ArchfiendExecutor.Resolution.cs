namespace WindBot.Game.AI.Decks;

public partial class ArchfiendExecutor
{
    private IList<ClientCard> SelectPrimiteCard(CardSelectionPrompt prompt, ChainInfo currentChain)
    {
        var (cards, min, max, hint, _) = prompt;
        switch (currentChain.ActivateId)
        {
            case CardId.PMBeryl:
                if (hint == HintMsg.Set)
                {
                    int targetId = CardId.PMLL;
                    if (activatedCardIdList.Contains(CardId.PMLL) || !DefaultCheckWhetherBotCanSearch() || Bot.HasInSpellZone(CardId.PMLL))
                    {
                        targetId = CardId.PMDR;
                    }
                    ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                    if (target != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                }
                break;

            case CardId.PMLL:
                {
                    if (hint == HintMsg.AddToHand)
                    {
                        List<int> targetIdList = new List<int>();
                        if (ShouldPMLLSearchDrillbeam())
                        {
                            targetIdList.Add(CardId.PMDR);
                            targetIdList.Add(CardId.PMBeryl);
                        }
                        else
                        {
                            targetIdList.Add(CardId.PMBeryl);
                            targetIdList.Add(CardId.PMDR);
                        }

                        foreach (int targetId in targetIdList)
                        {
                            if (!Bot.HasInDeck(targetId)) continue;

                            ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                            if (target != null)
                            {
                                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                            }
                        }
                    }
                    break;
                }
        }
        return null;
    }

    private IList<ClientCard> SelectArchfiendCard(CardSelectionPrompt prompt, ChainInfo currentChain)
    {
        var (cards, min, max, hint, _) = prompt;
        switch (currentChain.ActivateId)
        {
            case CardId.Strategy:
                {
                    if (hint == HintMsg.Remove)
                    {
                        ClientCard cost = cards
                            .Where(c => c != null && c.Controller == 0)
                            .OrderBy(c => GetArchfiendCostPriority(c))
                            .FirstOrDefault();

                        if (cost != null)
                            return Util.CheckSelectCount(new List<ClientCard> { cost }, cards, min, max);
                    }

                    if (hint == HintMsg.AddToHand)
                    {
                        int targetId = GetArchfiendSearchTarget(exceptId: CardId.Strategy);
                        ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                        if (target != null)
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                    break;
                }

            case CardId.Royal:
                {
                    if (hint == HintMsg.AddToHand)
                    {
                        int targetId = GetArchfiendSearchTarget(exceptId: CardId.Royal);
                        ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                        if (target != null)
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                    break;
                }

            case CardId.Highness:
                {
                    if (hint == HintMsg.Remove)
                    {
                        ClientCard cost = cards
                            .Where(c => c != null && c.Controller == 0 && c.HasSetcode(SetcodeArchfiend))
                            .OrderBy(c => GetArchfiendCostPriority(c))
                            .FirstOrDefault();

                        if (cost != null)
                            return Util.CheckSelectCount(new List<ClientCard> { cost }, cards, min, max);
                    }

                    if (hint == HintMsg.AddToHand)
                    {
                        List<int> targetIds = GetHighnessSearchTargets();
                        List<ClientCard> selected = new List<ClientCard>();

                        foreach (int id in targetIds)
                        {
                            ClientCard target = cards.FirstOrDefault(c => c.IsCode(id) && !selected.Contains(c));
                            if (target != null) selected.Add(target);
                        }

                        if (selected.Count > 0)
                            return Util.CheckSelectCount(selected, cards, min, max);
                    }
                    break;
                }
            case CardId.Makourai:
                {
                    if (hint == HintMsg.AddToHand)
                    {
                        ClientCard target = cards.FirstOrDefault(c => c.IsCode(CardId.SMSkull));
                        if (target != null)
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }

                    break;
                }
        }
        return null;
    }

    private IList<ClientCard> SelectOpponentEffect(CardSelectionPrompt prompt, ChainInfo currentChain)
    {
        var (cards, min, max, hint, _) = prompt;
        switch (currentChain.ActivateId)
        {
            case CardId.AmeNoMurakumoNoMitsurugi:
                {
                    if (hint == HintMsg.Discard
                        && cards != null
                        && cards.Count > 0
                        && cards.All(c =>
                            c != null
                            && c.Controller == 0
                            && c.Location == CardLocation.Hand))
                    {
                        ClientCard discard = cards.OrderBy(GetMurakumoDiscardPriority).FirstOrDefault();

                        if (discard != null)
                        {
                            Logger.DebugWriteLine($"[MURAKUMO] Archfiend discard => " + $"{discard.Name}({discard.Id})");
                            return Util.CheckSelectCount(new List<ClientCard> { discard }, cards, min, max);
                        }
                    }

                    break;
                }
            case _CardId.EvenlyMatched:
                {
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
        }
        return null;
    }
}
