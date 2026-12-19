namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool ExosistersMagnificaActivateTrigger()
    {
        // sp summon
        if (ActivateDescription == Util.GetStringId(CardId.ExosistersMagnifica, 1))
        {
            // return after effect used
            if (activatedMagnificaList.Contains(Card))
            {
                // return to Mikailis for danger card
                if (Card.Overlays.Contains(CardId.ExosisterMikailis) && !mikailisEffect1Activated)
                {
                    ClientCard target = GetProblematicEnemyCard(true);
                    if (target != null && !Duel.CurrentChain.Any(card => card == Card))
                    {
                        transformDestList.Add(CardId.ExosisterMikailis);
                        return true;
                    }
                }

                // negate important card
                if (Card.Overlays.Contains(CardId.ExosisterGibrine) && !gibrineEffect1Activated)
                {
                    ClientCard target = Enemy.MonsterZone.GetShouldBeDisabledBeforeItUseEffectMonster();
                    if (target != null)
                    {
                        transformDestList.Add(CardId.ExosisterGibrine);
                        return true;
                    }
                }
            }

            // become target
            if ((DefaultOnBecomeTarget() && !Util.ChainContainsCard(_CardId.EvenlyMatched)) || (Duel.CurrentChain.Any(c => c == Card) && Duel.LastChainPlayer != 0))
            {
                targetedMagnificaList.Add(Card);
                transformDestList.AddRange(new List<int> { CardId.ExosistersMagnifica, CardId.ExosisterMikailis, CardId.ExosisterGibrine, CardId.ExosisterKaspitell, CardId.ExosisterAsophiel });
                return true;
            }
        }
        return false;
    }

    public bool ExosistersMagnificaActivateBanish()
    {
        // banish
        if (ActivateDescription == Util.GetStringId(CardId.ExosistersMagnifica, 0))
        {
            if (CheckWhetherNegated())
            {
                return false;
            }
            // banish problem card
            ClientCard target = GetProblematicEnemyCard();
            bool isProblemCard = false;
            if (target != null)
            {
                isProblemCard = true;
                Logger.DebugWriteLine("===Exosister: magnifica target 1: " + target?.Name);
            }

            // banish target
            if (Duel.LastChainPlayer == 1 && target == null)
            {
                List<ClientCard> currentTargetList = Duel.LastChainTargets.Where(card => card.Controller == 1 &&
                    (card.Location == CardLocation.MonsterZone || card.Location == CardLocation.SpellZone || card.Location == CardLocation.FieldZone)).ToList();
                if (currentTargetList.Count() > 0)
                {
                    target = Util.ShuffleList(currentTargetList)[0];
                    Logger.DebugWriteLine("===Exosister: magnifica target 2: " + target?.Name);
                }
            }

            // dump banish
            if (target == null)
            {
                target = GetBestEnemyCard(false, false);
                bool check1 = !DefaultOnBecomeTarget() || Util.ChainContainsCard(_CardId.EvenlyMatched);
                bool check2 = !targetedMagnificaList.Contains(Card);
                bool check3 = !Bot.UnderAttack;
                bool check4 = Duel.Phase != DuelPhase.End;
                bool check5 = Duel.Player == 0 || Enemy.GetMonsterCount() < 2;
                Logger.DebugWriteLine("===Exosister: magnifica check flag: " + check1 + " " + check2 + " " + check3 + " " + check4 + " " + check5);
                if (check1 && check2 && check3 && check4 && check5)
                {
                    target = null;
                }
            }

            if (target != null && (Duel.LastChainPlayer != 0 || Util.GetLastChainCard() == Card))
            {
                if (isProblemCard)
                {
                    removeChosenList.Add(target);
                }
                Logger.DebugWriteLine("===Exosister: magnifica target final: " + target?.Name);
                activatedMagnificaList.Add(Card);
                AI.SelectCard(CardId.ExosisterGibrine, CardId.ExosisterAsophiel, CardId.ExosisterKaspitell, CardId.ExosisterMikailis);
                AI.SelectNextCard(target);
                return true;
            }

            return false;
        }
        return false;
    }
}
