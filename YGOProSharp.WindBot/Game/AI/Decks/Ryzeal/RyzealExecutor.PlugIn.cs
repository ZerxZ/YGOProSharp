namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    private bool TryPlugInLevelFour()
    {
        if (Duel.Player == 0 && CurrentTiming == -1)
        {
            bool summonFlag = GetLevel4CountOnField() == 1;
            if (GetLevel4CountOnField() == 0)
            {
                summonFlag |= GetLevel4FinalCountOnField(true, out _) >= 2 && !CheckWhetherHaveFinalMonster();
            }

            // summon extra level4 monster to xyz summon
            if (summonFlag)
            {
                List<int> checkIdList = new List<int> { CardId.NodeRyzeal, CardId.ExRyzeal, CardId.ThodeRyzeal, CardId.IceRyzeal };
                foreach (int id in checkIdList)
                {
                    if (activatedCardIdList.Contains(id)) continue;
                    ClientCard target = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                    if (target == null)
                    {
                        target = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                    }
                    if (target != null)
                    {
                        AI.SelectCard(target);
                        SelectSTPlace(Card, true);
                        return true;
                    }
                }

                foreach (int id in checkIdList)
                {
                    ClientCard target = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                    if (target == null)
                    {
                        target = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                    }
                    if (target != null)
                    {
                        AI.SelectCard(target);
                        SelectSTPlace(Card, true);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    private bool TryPlugInDeadnader()
    {
        if (!Bot.HasInMonstersZone(CardId.RyzealDeadnader, true, true, true) && !Duel.CurrentChain.Any(c => c.IsCode(CardId.TwinsOfTheEclipse))
            && !DefaultCheckWhetherCardIdIsNegated(CardId.RyzealDeadnader) && !Util.ChainContainPlayer(0))
        {
            ClientCard deadnader = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.RyzealDeadnader) && c.IsCanRevive());
            if (deadnader == null)
            {
                deadnader = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.RyzealDeadnader) && c.IsCanRevive());
            }
            if (deadnader != null)
            {
                AI.SelectCard(deadnader);
                SelectSTPlace(Card, true);
                return true;
            }
        }
        return false;
    }

    private bool TryPlugInCross()
    {
        if (Bot.HasInSpellZone(CardId.RyzealCross, true, true) && !activatedCardIdList.Contains(CardId.RyzealCross + 2)
            && Bot.HasInDeck(CardId.ExRyzeal, CardId.IceRyzeal, CardId.NodeRyzeal, CardId.ThodeRyzeal))
        {
            ClientCard lastChainCard = Util.GetLastChainCard();
            if (lastChainCard != null && lastChainCard.IsMonster() && lastChainCard.Controller == 1 && CheckCardShouldNegate(lastChainCard))
            {
                bool activateFlag = false;
                bool shouldRebornXyz = false;
                bool duodriverActivating = Duel.CurrentChain.Any(c => c.IsCode(CardId.RyzealDuodrive) && c.Controller == 0) && activatedCardIdList.Contains(CardId.RyzealDuodrive + 1);
                if (duodriverActivating)
                {
                    // check whether have 3+ material
                    activateFlag = Bot.MonsterZone.Where(c => c != null && c.HasType(CardType.Xyz)).Sum(c => c.Overlays.Count()) >= 3;
                } else
                {
                    if (!Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && c.Overlays.Count() > 0))
                    {
                        activateFlag |= Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Xyz) && c.HasSetcode(SetcodeRyzeal));
                        if (!activateFlag)
                        {
                            bool hasXyzTarget = Bot.Banished.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && c.IsCanRevive() && c.HasType(CardType.Xyz));
                            hasXyzTarget |= Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && c.IsCanRevive() && c.HasType(CardType.Xyz));
                            if (hasXyzTarget)
                            {
                                activateFlag = true;
                                shouldRebornXyz = true;
                            }
                        }
                    }
                }

                if (activateFlag)
                {
                    ClientCard deadnader = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDeadnader));
                    if (deadnader == null)
                    {
                        deadnader = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDeadnader));
                    }
                    if (deadnader != null)
                    {
                        AI.SelectCard(deadnader);
                        SelectSTPlace(Card, true);
                        return true;
                    }

                    if (shouldRebornXyz)
                    {
                        ClientCard duoDriver = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDuodrive));
                        if (duoDriver == null)
                        {
                            duoDriver = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDuodrive));
                        }
                        if (duoDriver != null)
                        {
                            AI.SelectCard(duoDriver);
                            SelectSTPlace(Card, true);
                            return true;
                        }
                    } else
                    {
                        List<int> checkIdList = new List<int> { CardId.NodeRyzeal, CardId.ExRyzeal, CardId.ThodeRyzeal, CardId.IceRyzeal };
                        foreach (int id in checkIdList)
                        {
                            if (activatedCardIdList.Contains(id)) continue;
                            ClientCard target = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                            if (target == null)
                            {
                                target = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                            }
                            if (target != null)
                            {
                                AI.SelectCard(target);
                                SelectSTPlace(Card, true);
                                return true;
                            }
                        }
                        foreach (int id in checkIdList)
                        {
                            ClientCard target = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                            if (target == null)
                            {
                                target = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                            }
                            if (target != null)
                            {
                                AI.SelectCard(target);
                                SelectSTPlace(Card, true);
                                return true;
                            }
                        }
                    }
                }
            }
        }
        return false;
    }

    private bool TryPlugInRecovery()
    {
        bool becomeTargetFlag = DefaultOnBecomeTarget() && Card.Location == CardLocation.SpellZone;
        bool endPhaseFlag = Duel.Player == 1 && Duel.Phase == DuelPhase.End;
        if (becomeTargetFlag || endPhaseFlag)
        {
            if (!(Duel.CurrentChain.Any(c => c != null && c.Controller == 1 && c.IsCode(_CardId.EvenlyMatched)) && deadnaderDestroySelf != null))
            {
                ClientCard deadnader = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDeadnader));
                if (deadnader == null)
                {
                    deadnader = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDeadnader));
                }
                if (deadnader != null)
                {
                    AI.SelectCard(deadnader);
                    SelectSTPlace(Card, true);
                    return true;
                }

                ClientCard duoDriver = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDuodrive));
                if (duoDriver == null)
                {
                    duoDriver = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCanRevive() && c.IsCode(CardId.RyzealDuodrive));
                }
                if (duoDriver != null)
                {
                    AI.SelectCard(duoDriver);
                    SelectSTPlace(Card, true);
                    return true;
                }

                List<int> checkIdList = new List<int> { CardId.NodeRyzeal, CardId.ExRyzeal, CardId.ThodeRyzeal, CardId.IceRyzeal };
                foreach (int id in checkIdList)
                {
                    if (activatedCardIdList.Contains(id)) continue;
                    ClientCard target = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                    if (target == null)
                    {
                        target = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                    }
                    if (target != null)
                    {
                        AI.SelectCard(target);
                        SelectSTPlace(Card, true);
                        return true;
                    }
                }

                if (!endPhaseFlag)
                {
                    foreach (int id in checkIdList)
                    {
                        ClientCard target = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                        if (target == null)
                        {
                            target = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(id));
                        }
                        if (target != null)
                        {
                            AI.SelectCard(target);
                            SelectSTPlace(Card, true);
                            return true;
                        }
                    }
                }
            }
        }
        return false;
    }

    public bool RyzealPlugInActivate()
    {
        if (CheckWhetherNegated(true)) return false;
        return TryPlugInLevelFour() || TryPlugInDeadnader() || TryPlugInCross() || TryPlugInRecovery();
    }

    public bool RyzealPlugInActivateFirst()
    {
        if (CheckWhetherNegated(true)) return false;
        if (Duel.Player == 0 && CurrentTiming == -1 && !activatedCardIdList.Contains(CardId.NodeRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.NodeRyzeal))
        {
            List<ClientCard> nodeCostList = GetCostFromHandAndField(Card, false);
            if (nodeCostList.Count() > 0)
            {
                ClientCard target = Bot.Banished.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.NodeRyzeal));
                if (target == null)
                {
                    target = Bot.Graveyard.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.NodeRyzeal));
                }
                if (target != null)
                {
                    AI.SelectCard(target);
                    SelectSTPlace(Card, true);
                    return true;
                }
            }
        }

        return false;
    }
}
