namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool DogmatikaPunishmentActivate()
    {
        if (CheckWhetherNegated() || DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra)) return false;

        ClientCard targetCard = null;
        ClientCard extraToDiscard = null;

        // destroy problem card by ntss
        List<ClientCard> targetList = GetProblematicEnemyCardList(true, true);
        if (targetList.Count() > 0 && Duel.LastChainPlayer != 0 && Bot.HasInExtra(CardId.ElderEntityNtss))
        {
            foreach (ClientCard target in targetList)
            {
                if (target.IsFaceup() && target.IsMonster() && target.Attack <= 2500)
                {
                    targetCard = target;
                    extraToDiscard = GetExtraToDiscard(2500, target);
                    if (extraToDiscard != null)
                    {
                        break;
                    }
                }
            }
            if (targetCard == null || extraToDiscard == null)
            {
                List<ClientCard> enemyMonsterList = Enemy.GetMonsters().Where(card => card.IsFaceup()
                    && !card.IsShouldNotBeTarget() && card.IsShouldNotBeSpellTrapTarget()).ToList();
                enemyMonsterList.Sort(CardContainer.CompareCardAttack);
                foreach (ClientCard target in enemyMonsterList)
                {
                    if (target.IsFaceup() && target.IsMonster() && target.Attack <= 2500)
                    {
                        targetCard = target;
                        extraToDiscard = GetExtraToDiscard(2500, target);
                        if (extraToDiscard != null)
                        {
                            break;
                        }
                    }
                }
            }
        }

        if (targetCard == null || extraToDiscard == null)
        {
            targetCard = GetProblematicEnemyMonster(0, true, true);
            if (targetCard != null)
            {
                extraToDiscard = GetExtraToDiscard(targetCard.Attack, targetCard);
            }
        }

        if (targetCard == null || extraToDiscard == null)
        {
            bool check1 = DefaultOnBecomeTarget();
            bool check2 = Bot.UnderAttack && (Bot.BattlingMonster?.GetDefensePower() ?? 0) <= (Enemy.BattlingMonster?.GetDefensePower() ?? 0) && Duel.LastChainPlayer != 0; ;
            bool check3 = Duel.Player == 1 && Duel.Phase == DuelPhase.End && Duel.LastChainPlayer != 0;
            bool check4 = Duel.Player == 1 && avoid2Monster && Enemy.GetMonsterCount() >= 2 && Duel.LastChainPlayer != 0;
            Logger.DebugWriteLine("===punishment check flag: " + check1 + " " + check2 + " " + check3 + " " + check4);
            if (check1 || check2 || check3 || check4)
            {
                List<ClientCard> checkList = Enemy.GetMonsters().Where(card => card.IsFaceup() && !card.IsShouldNotBeTarget() && !currentDestroyCardList.Contains(card))
                    .OrderByDescending(c => c.Attack).ToList();
                foreach (ClientCard checkTarget in checkList)
                {
                    extraToDiscard = GetExtraToDiscard(checkTarget.Attack, checkTarget);
                    if (extraToDiscard != null)
                    {
                        targetCard = checkTarget;
                        break;
                    }
                }
            }
        }

        if (targetCard != null && extraToDiscard != null)
        {
            AI.SelectCard(targetCard);
            AI.SelectNextCard(extraToDiscard);
            currentDestroyCardList.Add(targetCard);
            discardExtraThisTurn.Add(extraToDiscard?.Id ?? 0);
            activatedCardIdList.Add(Card.Id);
            UpdateBanSpSummonFromExTurn(2);
            return true;
        }

        return false;
    }
}
