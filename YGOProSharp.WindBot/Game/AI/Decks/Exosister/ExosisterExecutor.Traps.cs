namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool ExosisterVadisActivate()
    {
        if (Bot.LifePoints <= 800)
        {
            return false;
        }

        List<int> checkListForSpSummon = new List<int>{
            CardId.ExosisterSophia, CardId.ExosisterIrene, CardId.ExosisterStella, CardId.ExosisterMartha, CardId.ExosisterElis
        };

        bool decideToActivate = false;
        bool checkTransform = false;

        // special summon for xyz
        if (Duel.Player == 0 && Duel.Phase > DuelPhase.Draw && !CheckLessOperation(CardLocation.Deck))
        {
            decideToActivate = true;
        }

        // move grave
        CheckEnemyMoveGrave();
        if (enemyMoveGrave)
        {
            decideToActivate = true;
            checkTransform = true;
        }

        // for returia
        if (!oncePerTurnEffectActivatedList.Contains(CardId.ExosisterReturnia) && Bot.HasInSpellZone(CardId.ExosisterReturnia) && Bot.GetMonsters().Count() == 0)
        {
            decideToActivate = true;
        }

        if (CheckInDanger() || (DefaultOnBecomeTarget() && !Util.ChainContainsCard(_CardId.EvenlyMatched)))
        {
            decideToActivate = true;
        }

        if (decideToActivate)
        {
            foreach (int checkId in checkListForSpSummon)
            {
                int checkTarget = CheckExosisterMentionCard(checkId);
                if (checkTarget > 0 && Bot.HasInDeck(checkId) && Bot.HasInDeck(checkTarget))
                {
                    if (checkTransform)
                    {
                        int canTransformCount = 0;
                        foreach (int transformCheckId in new List<int> { checkId, checkTarget })
                        {
                            if (!Bot.HasInMonstersZone(checkId) && !exosisterTransformEffectList.Contains(checkId))
                            {
                                canTransformCount++;
                            }
                        }

                        if (canTransformCount == 0)
                        {
                            continue;
                        }
                    }
                    oncePerTurnEffectActivatedList.Add(Card.Id);
                    Logger.DebugWriteLine("Exosiseter Vadis decide: " + checkId);
                    AI.SelectCard(checkId);
                    AI.SelectNextCard(checkTarget);
                    return true;
                }
            }
        }

        return false;
    }

    public bool ExosisterReturniaActivate()
    {
        if (Bot.LifePoints <= 800)
        {
            return false;
        }

        // banish problem card
        ClientCard target = GetProblematicEnemyCard(true);
        if (target != null && Duel.LastChainPlayer != 0)
        {
            Logger.DebugWriteLine("===Exosister: returnia target 1: " + target?.Name);
            removeChosenList.Add(target);
            oncePerTurnEffectActivatedList.Add(Card.Id);
            AI.SelectCard(target);
            return true;
        }

        // banish target
        if (Duel.LastChainPlayer == 1)
        {
            List<ClientCard> targetList = Duel.LastChainTargets.Where(card => card.Controller == 1 &&
                (card.Location == CardLocation.Grave || card.Location == CardLocation.MonsterZone || card.Location == CardLocation.SpellZone || card.Location == CardLocation.FieldZone)).ToList();
            if (targetList.Count() > 0)
            {
                oncePerTurnEffectActivatedList.Add(Card.Id);
                List<ClientCard> shuffleTargetList = Util.ShuffleList(targetList);
                Logger.DebugWriteLine("===Exosister: returnia target 2: " + shuffleTargetList[0]?.Name);
                AI.SelectCard(shuffleTargetList);
                return true;
            }
        }

        // dump banish
        target = GetBestEnemyCard(false, true, true);
        bool check1 = DefaultOnBecomeTarget() && target != null && (target.Location != CardLocation.Onfield || target.Id != _CardId.EvenlyMatched);
        bool check2 = Bot.UnderAttack;
        bool check3 = (Duel.Player == 1 && Duel.Phase == DuelPhase.End && Duel.LastChainPlayer != 0 && target != null && target.Location != CardLocation.Grave);
        bool check4 = (Duel.Player == 1 && Enemy.GetMonsterCount() >= 2 && Duel.LastChainPlayer != 0);
        Logger.DebugWriteLine("===Exosister: returnia check flag: " + check1 + " " + check2 + " " + check3 + " " + check4);
        if (check1 || check2 || check3 || check4)
        {
            oncePerTurnEffectActivatedList.Add(Card.Id);
            Logger.DebugWriteLine("===Exosister: returnia target 3: " + target?.Name);
            AI.SelectCard(target);
            return true;
        }

        return false;
    }
}
