namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool SinfulSpoilsOfDoom_RcielaActivate()
    {
        // select self target
        ClientCard selfTarget = null;
        bool activateFlag = false;
        List<ClientCard> selfCasterList = Bot.GetMonsters().Where(card => card.IsFaceup() && card.Level >= 7 && card.HasRace(CardRace.SpellCaster))
            .OrderByDescending(card => card.Attack).ThenByDescending(card => card.Level).ToList();
        bool onlyAlbaZoa = selfCasterList.Count() == 1 && selfCasterList[0].IsCode(CardId.DogmatikaAlbaZoa);
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (lastChainCard != null && lastChainCard.Controller == 1 && lastChainCard.IsMonster())
        {
            bool negateFlag = lastChainCard.IsCode(_CardId.EffectVeiler, CardId.GhostMournerMoonlitChill);
            if (Duel.Turn > 1 || !negateFlag)
            {
                foreach (ClientCard chainTarget in Duel.LastChainTargets)
                {
                    if (selfCasterList.Contains(chainTarget) && (!negateFlag || !chainTarget.IsCode(CardId.DiabellstarTheBlackWitch)))
                    {
                        selfTarget = chainTarget;
                        activateFlag = true;
                        break;
                    }
                }
            }
        }
        if (selfTarget == null && !onlyAlbaZoa)
        {
            selfTarget = selfCasterList.FirstOrDefault(card => !card.IsCode(CardId.DogmatikaAlbaZoa));
        }
        if (DefaultOnBecomeTarget() && !onlyAlbaZoa)
        {
            activateFlag = true;
        }

        if (selfTarget != null)
        {
            int targetAttack = selfTarget.Attack;
            // destroy danger monster
            ClientCard dangerCard = GetProblematicEnemyMonster(-1, true, true);
            if (dangerCard != null)
            {
                activateFlag = true;
            }

            // destroy multi monster
            if (!onlyAlbaZoa)
            {
                List<ClientCard> toDestroyMonsterList = Enemy.GetMonsters().Where(card => card.IsFaceup()
                    && card.Attack > 0 && card.Attack <= targetAttack && !currentDestroyCardList.Contains(card)
                    && (Duel.Player == 1 || card != Enemy.BattlingMonster)).ToList();
                if (toDestroyMonsterList.Count() > 1)
                {
                    activateFlag = true;
                    currentDestroyCardList.AddRange(toDestroyMonsterList);
                }
            }

            // decrease attack
            int botWorstPower = Util.GetWorstBotMonster()?.GetDefensePower() ?? 0;
            bool decreaseFlag = Duel.Player == 1 && Enemy.GetMonsters().Any(card => card.Attack >= botWorstPower
                && card.IsMonsterHasPreventActivationEffectInBattle()) && Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2;
            decreaseFlag |= (!onlyAlbaZoa || (Bot.BattlingMonster?.IsCode(CardId.DogmatikaAlbaZoa) ?? false))
                && (Bot.BattlingMonster?.GetDefensePower() ?? 0) <= (Enemy.BattlingMonster?.GetDefensePower() ?? 0)
                && Duel.LastChainPlayer != 0 && (CurrentTiming & hintDamageStep) != 0 && CurrentTiming > 0;
            if (decreaseFlag)
            {
                activateFlag = true;
            }
        }

        if (activateFlag)
        {
            SelectSTPlace(null, true);
            AI.SelectCard(selfTarget);
            return true;
        }

        return false;
    }

    public bool WANTED_SeekerOfSinfulSpoilsActivate()
    {
        if (Card.Location == CardLocation.Hand || (Card.Location == CardLocation.SpellZone && Card.HasPosition(CardPosition.FaceDown)))
        {
            activatedCardIdList.Add(Card.Id);
            SelectSTPlace(null, true);
            return true;
        }

        return true;
    }
}
