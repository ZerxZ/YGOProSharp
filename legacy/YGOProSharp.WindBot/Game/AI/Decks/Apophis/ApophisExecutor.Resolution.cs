namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    private IList<ClientCard> SelectSearchTarget(CardSelectionPrompt prompt, int code)
    {
        var (cards, min, max, hint, _) = prompt;
        switch (code)
        {
            case CardId.PrimiteDragonEtherBeryl:
                if (hint == HintMsg.Set)
                {
                    int targetId = CardId.PrimiteLordlyLode;
                    if (activatedCardIdList.Contains(CardId.PrimiteLordlyLode) || !DefaultCheckWhetherBotCanSearch() || Bot.HasInSpellZone(CardId.PrimiteLordlyLode))
                    {
                        targetId = CardId.PrimiteDrillbeam;
                    }
                    ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                    if (target != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                }
                break;
            case CardId.TheManWithTheMark:
                if (hint == HintMsg.OperateCard)
                {
                    int targetId = CardId.TreasuresOfTheKings;
                    if (activatedCardIdList.Contains(CardId.TreasuresOfTheKings) || Bot.HasInHandOrInSpellZone(CardId.TreasuresOfTheKings))
                    {
                        targetId = CardId.VerdictOfAnubis;
                    }
                    ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                    if (target != null)
                    {
                        return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                    }
                }
                break;
            case CardId.TreasuresOfTheKings:
                {
                    List<int> targetIdList = new List<int>();
                    if (hint == HintMsg.Set)
                    {
                        targetIdList.AddRange(new List<int> { CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity });
                    }
                    else if (hint == HintMsg.AddToHand)
                    {
                        if (songsOfTheDominatorsResolvedCount > 0)
                        {
                            targetIdList.AddRange(new List<int> { CardId.TheManWithTheMark, CardId.AnubisTheLastJudge });
                        }
                        else
                        {
                            targetIdList.AddRange(new List<int> { CardId.AnubisTheLastJudge, CardId.TheManWithTheMark });
                        }
                    }
                    foreach (int targetId in targetIdList)
                    {
                        ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                        if (target != null)
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    break;
                }
        }
        return null;
    }

    private IList<ClientCard> SelectTrapResolution(CardSelectionPrompt prompt, int code)
    {
        var (cards, min, max, hint, _) = prompt;
        switch (code)
        {
            case CardId.PrimiteLordlyLode:
                {
                    if (hint == HintMsg.AddToHand)
                    {
                        List<int> targetIdList = new List<int> { CardId.PrimiteDragonEtherBeryl, CardId.PrimiteDrillbeam };
                        if (summonCount == 0 || !CheckWhetherCanActivateMonsterEffect(CardAttribute.Earth))
                        {
                            // whether need to search drillbeam
                            bool canTriggerPrimiteBeam = Bot.Hand.Any(c => c.IsCode(CardId.PrimiteDragonEtherBeryl, CardId.PrimiteLordlyLode, CardId.LabradoriteDragon));
                            canTriggerPrimiteBeam |= Bot.HasInMonstersZone(new List<int> { CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity, CardId.LabradoriteDragon }, faceUp: true);
                            canTriggerPrimiteBeam |= Bot.GetSpells().Any(c => c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity) && (c.IsFacedown() || Duel.CurrentChain.Contains(c)));
                            if (canTriggerPrimiteBeam)
                            {
                                targetIdList.Insert(0, CardId.PrimiteDrillbeam);
                            }
                        }
                        foreach (int targetId in targetIdList)
                        {
                            ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                            if (target != null)
                            {
                                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                            }
                        }
                    }
                    break;
                }
            case CardId.SongsOfTheDominators:
                {
                    List<int> checkIdList = new List<int> { CardId.DominusPurge, CardId.DominusImpulse, CardId.DominusSpark };
                    // 1. Prefer a card NOT in activatedCardIdList and not in hand / spell&trap of bot
                    foreach (int checkId in checkIdList)
                    {
                        if (!activatedCardIdList.Contains(checkId) && !Bot.HasInHandOrInSpellZone(checkId) && !Duel.CurrentChain.Any(c => c != null && c.Controller == 0 && c.IsCode(checkId)))
                        {
                            ClientCard target = cards.FirstOrDefault(c => c.IsCode(checkId));
                            if (target != null)
                            {
                                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                            }
                        }
                    }
                    // 2. Next, prefer a card not in hand/spell&trap
                    foreach (int checkId in checkIdList)
                    {
                        if (!Bot.HasInHandOrInSpellZone(checkId))
                        {
                            ClientCard target = cards.FirstOrDefault(c => c.IsCode(checkId));
                            if (target != null)
                            {
                                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                            }
                        }
                    }
                    // 3. Finally, pick by id order if any exists
                    foreach (int checkId in checkIdList)
                    {
                        ClientCard target = cards.FirstOrDefault(c => c.IsCode(checkId));
                        if (target != null)
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    break;
                }
        }
        return null;
    }

    private IList<ClientCard> SelectExtraDeckResolution(CardSelectionPrompt prompt, int code)
    {
        var (cards, min, max, _, _) = prompt;
        switch (code)
        {
            case CardId.ApophisTheSwampDeity:
                {
                    List<ClientCard> negateCardList = new List<ClientCard>();
                    // select cards to negate
                    for (int i = Duel.CurrentChain.Count - 1; i >= 0; i--)
                    {
                        ClientCard card = Duel.CurrentChain[i];
                        if (card != null && card.IsFaceup() && cards.Contains(card))
                        {
                            negateCardList.Add(card);
                        }
                    }
                    // negate other face-up cards
                    foreach (ClientCard card in cards)
                    {
                        if (card != null && card.IsFaceup() && !negateCardList.Contains(card))
                        {
                            negateCardList.Add(card);
                        }
                    }
                    return Util.CheckSelectCount(negateCardList, cards, min, max);
                }
            case CardId.SwordsoulSupremeSovereignChengying:
                {
                    List<ClientCard> fieldTargetList = GetNormalEnemyTargetList(false);
                    foreach (ClientCard target in fieldTargetList)
                    {
                        if (cards.Contains(target))
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    // banish fron grave
                    List<ClientCard> graveTargetList = Duel.CurrentChain.Where(c => c != null && c.Controller == 1 && c.Location == CardLocation.Grave).ToList();
                    graveTargetList.AddRange(Duel.ChainTargets.Where(c => c != null && c.Controller == 1 && c.Location == CardLocation.Grave).ToList());
                    graveTargetList.AddRange(Enemy.Graveyard.Where(c => c.IsMonster()).OrderByDescending(c => c.Attack).ToList());
                    return Util.CheckSelectCount(graveTargetList, cards, min, max);
                }
            case CardId.SilhouhatteRabbit:
                {
                    List<int> targetIdList = new List<int> { CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity };
                    foreach (int targetId in targetIdList)
                    {
                        ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
                        if (target != null)
                        {
                            return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                        }
                    }
                    break;
                }
        }
        return null;
    }
}
