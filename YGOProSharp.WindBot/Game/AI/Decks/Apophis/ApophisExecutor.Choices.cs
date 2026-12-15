namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    public override bool OnSelectHand()
    {
        return true;
    }

    public override int OnSelectOption(IList<int> options)
    {
        if (options.Contains(Util.GetStringId(_CardId.PotOfExtravagance, 1)))
        {
            return options.IndexOf(Util.GetStringId(_CardId.PotOfExtravagance, 1));
        }
        if (options.Contains(Util.GetStringId(CardId.SolemnReport, 1)) && options.Contains(Util.GetStringId(CardId.SolemnReport, 2)))
        {
            int destroyOpt = options.IndexOf(Util.GetStringId(CardId.SolemnReport, 1));
            int banishOpt = options.IndexOf(Util.GetStringId(CardId.SolemnReport, 2));
            bool avoidDestroyFlag = false;
            if (Duel.CurrentChain.Count >= 2)
            {
                ClientCard secondLastChainCard = Duel.CurrentChain[Duel.CurrentChain.Count - 2];
                if (secondLastChainCard != null)
                {
                    // avoid destroy if bot have the same cards that can activate
                    switch (secondLastChainCard.Id)
                    {
                        case CardId.DominusSpark:
                            {
                                bool canActivateFlag = !activatedCardIdList.Contains(CardId.DominusSpark) && !Duel.CurrentChain.Any(c => c != null && c.Controller == 0 && c.IsCode(CardId.DominusSpark));
                                if (canActivateFlag)
                                {
                                    canActivateFlag &= Bot.HasInHand(CardId.DominusSpark) && enemyActivateMonsterEffectFromHandGrave
                                        || Bot.GetSpells().Any(c => c.IsCode(CardId.DominusSpark) && !placedThisTurn.Contains(c));
                                }
                                avoidDestroyFlag |= canActivateFlag;
                                break;
                            }
                        case CardId.DominusImpulse:
                        case CardId.DominusPurge:
                            {
                                bool canActivateFlag = !activatedCardIdList.Contains(secondLastChainCard.Id) && !Duel.CurrentChain.Any(c => c != null && c.Controller == 0 && c.IsCode(secondLastChainCard.Id));
                                if (canActivateFlag)
                                {
                                    canActivateFlag &= Bot.HasInHand(secondLastChainCard.Id) || Bot.GetSpells().Any(c => c.IsCode(secondLastChainCard.Id) && !placedThisTurn.Contains(c));
                                }
                                avoidDestroyFlag |= canActivateFlag;
                                break;
                            }
                        case CardId.SongsOfTheDominators:
                            {
                                bool canActivateFlag = !activatedCardIdList.Contains(secondLastChainCard.Id) && !Duel.CurrentChain.Any(c => c != null && c.Controller == 0 && c.IsCode(secondLastChainCard.Id));
                                if (canActivateFlag)
                                {
                                    canActivateFlag &= Bot.HasInHand(secondLastChainCard.Id) && Bot.Graveyard.Count(c => c.IsMonster()) == 0
                                        || Bot.GetSpells().Any(c => c.IsCode(secondLastChainCard.Id) && !placedThisTurn.Contains(c));
                                }
                                avoidDestroyFlag |= canActivateFlag;
                                break;
                            }
                        case _CardId.InfiniteImpermanence:
                        case CardId.ApophisTheSwampDeity:
                            avoidDestroyFlag |= Bot.GetSpells().Any(c => c.IsCode(secondLastChainCard.Id) && !placedThisTurn.Contains(c));
                            break;
                        case CardId.ApophisTheSerpent:
                            avoidDestroyFlag |= Bot.GetSpells().Any(c => c.IsCode(secondLastChainCard.Id) && !placedThisTurn.Contains(c)) && !activatedCardIdList.Contains(secondLastChainCard.Id);
                            break;
                    }

                    if (avoidDestroyFlag)
                    {
                        return banishOpt;
                    }
                    if (secondLastChainCard.IsCode(solemnReportBanishIdList))
                    {
                        return banishOpt;
                    }
                }
            }

            return destroyOpt;
        }

        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null)
        {
            if (currentChain.ActivateController == 0)
            {
                switch (currentChain.ActivateId)
                {
                    case CardId.TheManWithTheMark:
                        if (options.Contains(1190))
                        {
                            return options.IndexOf(1190);
                        }
                        break;
                    default:
                        break;
                }
            }
        }

        return base.OnSelectOption(options);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            List<int> zoneIdList = Util.ShuffleList(new List<int> { 5, 6 });
            zoneIdList.AddRange(Util.ShuffleList(new List<int> { 0, 2, 4 }));
            zoneIdList.AddRange(Util.ShuffleList(new List<int> { 1, 3 }));
            foreach (int zoneId in zoneIdList)
            {
                int zone = (int)System.Math.Pow(2, zoneId);
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                {
                    List<int> infiniteImpermanenceList = Bot.GetSpells().Where(c => c.IsCode(_CardId.InfiniteImpermanence)).Select(c => c.Sequence).ToList();
                    infiniteImpermanenceList.AddRange(infiniteImpermanenceNegatedColumns);
                    // trap monster do not summon to infinite permanence negated columns
                    if ((cardId == CardId.ApophisTheSerpent || cardId == CardId.ApophisTheSwampDeity)
                        && infiniteImpermanenceList.Contains(zoneId))
                    {
                        continue;
                    }
                    if (cardId == CardId.ApophisTheSerpent || cardId == CardId.ApophisTheSwampDeity)
                    {
                        Logger.DebugWriteLine("Apophis select zone: " + zoneId);
                        Logger.DebugWriteLine("infiniteImpermanenceNegatedColumns: " + string.Join(", ", infiniteImpermanenceList));
                    }
                    return zone;
                }
            }
        }
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if (currentChain != null && currentChain.ActivateController == 0)
        {
            switch (currentChain.ActivateId)
            {
                case CardId.TreasuresOfTheKings:
                    {
                        List<int> zoneIdList = Util.ShuffleList(new List<int> { 0, 1, 2, 3, 4 });
                        foreach (int zoneId in zoneIdList)
                        {
                            int zone = (int)System.Math.Pow(2, zoneId);
                            if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                            {
                                return zone;
                            }
                        }
                        break;
                    }
                case CardId.ApophisTheSerpent:
                    {
                        List<int> zoneIdList = Util.ShuffleList(new List<int> { 0, 1, 2, 3, 4 });
                        foreach (int zoneId in zoneIdList)
                        {
                            int zone = (int)System.Math.Pow(2, zoneId);
                            if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null && !infiniteImpermanenceNegatedColumns.Contains(zoneId))
                            {
                                return zone;
                            }
                        }
                        break;
                    }
                default:
                    break;
            }
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.PrimiteDrillbeam, 0))
        {
            return false;
        }

        return base.OnSelectYesNo(desc);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        YGOProSharp.Core.Cards.NamedCard cardData = CardDatabase.Get(cardId);
        if (cardData != null)
        {
            if (Duel.Turn == 1 || Duel.Phase >= DuelPhase.Main2)
            {
                bool turnDefense = false;
                if (cardData.Attack <= cardData.Defense)
                {
                    turnDefense = true;
                }
                if (turnDefense)
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            if (Duel.Player == 1)
            {
                if (cardData.Defense >= cardData.Attack || Util.IsOneEnemyBetterThanValue(cardData.Attack, true))
                {
                    return CardPosition.FaceUpDefence;
                }
            }
            int cardAttack = cardData.Attack;
            if (cardId == CardId.SuperdreadnoughtRailCannonJuggernautLiebe && CheckWhetherCanActivateMonsterEffect(CardAttribute.Earth))
            {
                cardAttack += 2000;
            }
            if (cardId == CardId.SwordsoulSupremeSovereignChengying)
            {
                int removeCount = Bot.Banished.Count() + Enemy.Banished.Count();
                cardAttack += removeCount * 200;
            }
            int bestBotAttack = Math.Max(GetBotBestPower(true), cardAttack);

            if (Util.IsAllEnemyBetterThanValue(bestBotAttack, true))
            {
                return CardPosition.FaceUpDefence;
            }
        }
        return base.OnSelectPosition(cardId, positions);
    }
}
