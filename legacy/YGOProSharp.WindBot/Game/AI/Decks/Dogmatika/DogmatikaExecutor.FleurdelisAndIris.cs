namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    public bool DogmatikaAlbaZoaActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Enemy.GetMonsters().Any(card => card != null && card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
            && Duel.Phase == DuelPhase.Main1 && Enemy.ExtraDeck.Count() > 1)
        {
            return false;
        }
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    public bool ThesIrisSwordsoulActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Card.Location == CardLocation.Hand)
        {
            if (CheckShouldNoMoreSpSummon(CardLocation.Hand))
            {
                return false;
            }
            return true;
        }
        if (enemySpSummonFromDeck || enemySpSummonFromExtra) return true;

        return false;
    }

    public bool ClearIrisFlag()
    {
        enemySpSummonFromDeck = false;
        enemySpSummonFromExtra = false;

        return false;
    }

    public bool DogmatikaFleurdelisActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Card.Location == CardLocation.Hand)
        {
            bool canNegate = Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeDogmatika)) && Enemy.GetMonsters().Any(card => card.IsFaceup());
            if (canNegate)
            {
                // for negate effect
                List<ClientCard> shouldNegateList = GetMonsterListForTargetNegate(true);
                if (shouldNegateList.Count() > 0)
                {
                    ClientCard target = shouldNegateList[0];
                    currentNegateMonsterList.Add(target);
                    AI.SelectYesNo(true);
                    AI.SelectCard(target);
                    activatedCardIdList.Add(CardId.DogmatikaFleurdelis);
                    return true;
                }
                // for iris
                if (Bot.HasInHand(CardId.ThesIrisSwordsoul))
                {
                    ClientCard target = GetProblematicEnemyMonster(canBeTarget: true);
                    if (target != null)
                    {
                        AI.SelectYesNo(true);
                        AI.SelectCard(target);
                    }
                    else
                    {
                        List<ClientCard> enemyTargetList = Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFaceup() && !card.IsDisabled()).ToList());
                        if (enemyTargetList.Count() > 0)
                        {
                            AI.SelectYesNo(true);
                            AI.SelectCard(enemyTargetList);
                        }
                        else AI.SelectYesNo(false);
                    }
                    activatedCardIdList.Add(CardId.DogmatikaFleurdelis);
                    return true;
                }
            }
            // for total attack
            if (Duel.Player == 0 && Enemy.GetMonsterCount() == 0)
            {
                int totalAttack = Util.GetTotalAttackingMonsterAttack(0);
                if (totalAttack < Enemy.LifePoints)
                {
                    totalAttack += Bot.GetMonsters().Where(card => card.HasSetcode(SetcodeDogmatika)).Count() * 500 + 3000;
                    if (totalAttack >= Enemy.LifePoints)
                    {
                        activatedCardIdList.Add(CardId.DogmatikaFleurdelis);
                        AI.SelectYesNo(false);
                        return true;
                    }
                }
            }
            // for avoid lose
            if (Duel.Player == 1 && Bot.GetMonsterCount() == 0 && Util.GetTotalAttackingMonsterAttack(1) >= Bot.LifePoints
                && Duel.Phase == DuelPhase.Main1 && (CurrentTiming & hintTimingMainEnd) != 0 && Duel.Turn > 1)
            {
                activatedCardIdList.Add(CardId.DogmatikaFleurdelis);
                List<ClientCard> enemyTargetList = Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFaceup() && !card.IsDisabled()).ToList());
                if (enemyTargetList.Count() > 0)
                {
                    AI.SelectYesNo(true);
                    AI.SelectCard(enemyTargetList);
                }
                else
                {
                    AI.SelectYesNo(false);
                }
                return true;
            }
        }
        if (Card.Location == CardLocation.MonsterZone)
        {
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }

    public bool DogmatikaFleurdelisDelayActivate()
    {
        if (CheckWhetherNegated()) return false;
        if (Card.Location == CardLocation.Hand)
        {
            bool checkFlag = false;
            bool notQuickTiming = Duel.LastChainPlayer == -1 && CurrentTiming <= 0;
            if (Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 && notQuickTiming && Duel.Turn > 1)
            {
                Logger.DebugWriteLine("=== timing: " + CurrentTiming.ToString());
                int attack = Util.GetBestAttack(Bot);
                List<ClientCard> currentBetterList = Enemy.MonsterZone.GetMonsters().Where(card => card.GetDefensePower() >= attack).ToList();
                List<ClientCard> newBetterList = Enemy.MonsterZone.GetMonsters().Where(card => card.GetDefensePower() >= 3000).ToList();
                if (currentBetterList.Count() > newBetterList.Count()) checkFlag = true;
            }
            if ((Bot.HasInHandOrInSpellZone(CardId.SinfulSpoilsOfDoom_Rciela) && Duel.Player == 0 && notQuickTiming)
                || Bot.GetSpells().Any(card => card.IsCode(CardId.SinfulSpoilsOfDoom_Rciela) && card.IsFacedown()))
            {
                if (!Bot.GetMonsters().Any(card => card.IsFaceup() && card.Level >= 7 && card.HasRace(CardRace.SpellCaster))) checkFlag = true;
            }
            if (checkFlag)
            {
                List<ClientCard> enemyTargetList = Util.ShuffleList(Enemy.GetMonsters().Where(card => card.IsFaceup() && !card.IsDisabled()).ToList());
                if (enemyTargetList.Count() > 0)
                {
                    AI.SelectYesNo(true);
                    AI.SelectCard(enemyTargetList);
                }
                else AI.SelectYesNo(false);
                activatedCardIdList.Add(CardId.DogmatikaFleurdelis);
                return true;
            }
        }
        return false;
    }
}
