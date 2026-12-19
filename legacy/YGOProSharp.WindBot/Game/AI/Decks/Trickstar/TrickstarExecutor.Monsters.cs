namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Pink_eff()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if ((Enemy.LifePoints <= 1000 && Bot.HasInSpellZone(CardId.Stage))
            || Enemy.LifePoints <= 800
            || (!NormalSummoned && Bot.HasInGraveyard(CardId.Red))
            )
            {
                pink_ss = true;
                return true;
            }
            else if (Enemy.GetMonsterCount() > 0 && (Util.GetBestEnemyMonster().Attack - 800 >= Bot.LifePoints)) return false;
            pink_ss = true;
            return true;
        }
        else if (Card.Location == CardLocation.Onfield)
        {
            if (!NormalSummoned && Bot.HasInGraveyard(CardId.Yellow))
            {
                AI.SelectCard(CardId.Yellow, CardId.Red, CardId.White);
                return true;
            }
            else
            {
                AI.SelectCard(CardId.Red, CardId.Yellow, CardId.White);
                return true;
            }
        }
        return true;
    }

    public bool Yellow_eff()
    {
        if (!Bot.HasInHand(CardId.Stage) && !Bot.HasInSpellZone(CardId.Stage) && Bot.HasInDeck(CardId.Stage))
        {
            AI.SelectCard(CardId.Stage, CardId.Red, CardId.White, CardId.Pink, CardId.Re, CardId.Crown, CardId.Yellow);
            return true;
        }
        if (Enemy.LifePoints <= 1000)
        {
            if (Bot.HasInDeck(CardId.Pink) && !pink_ss)
            {
                AI.SelectCard(CardId.Pink, CardId.Stage, CardId.Red, CardId.White, CardId.Re, CardId.Crown, CardId.Yellow);
                return true;
            }
            else if (Bot.HasInGraveyard(CardId.Pink) && Bot.HasInDeck(CardId.Crown))
            {
                AI.SelectCard(CardId.Crown, CardId.Pink, CardId.Re, CardId.Stage, CardId.Red, CardId.White, CardId.Yellow);
                return true;
            }
        }
        if (Enemy.GetMonsterCount() == 0 && !Util.IsTurn1OrMain2())
        {
            return SearchForDirectAttack();
        }
        if (Util.GetProblematicEnemyMonster() != null)
        {
            int power = Util.GetProblematicEnemyMonster().GetDefensePower();
            if (power >= 1800 && power <= 3600 && Bot.HasInDeck(CardId.White) && !Bot.HasInHand(CardId.White))
            {
                AI.SelectCard(CardId.White, CardId.Red, CardId.Pink, CardId.Re, CardId.Stage, CardId.Crown, CardId.Yellow);
            }
            else
            {
                AI.SelectCard(CardId.Red, CardId.Pink, CardId.Re, CardId.Crown, CardId.Stage, CardId.White, CardId.Yellow);
            }
            return true;
        }
        if ((Bot.HasInHand(CardId.Red) || Bot.HasInHand(CardId.Stage) || Bot.HasInHand(CardId.Yellow)) && Bot.HasInDeck(CardId.Re))
        {
            AI.SelectCard(CardId.Re, CardId.Red, CardId.White, CardId.Crown, CardId.Pink, CardId.Stage, CardId.Yellow);
            return true;
        }
        AI.SelectCard(CardId.Red, CardId.Pink, CardId.Re, CardId.Crown, CardId.Stage, CardId.White, CardId.Yellow);
        return true;
    }

    private bool SearchForDirectAttack()
    {
        if (Bot.HasInGraveyard(CardId.Red) && Bot.HasInDeck(CardId.Pink) && !pink_ss)
        {
            AI.SelectCard(CardId.Pink, CardId.Red, CardId.White, CardId.Re, CardId.Stage, CardId.Crown, CardId.Yellow);
        }
        else if (Bot.HasInGraveyard(CardId.Pink) && Bot.HasInGraveyard(CardId.Red) && Bot.HasInDeck(CardId.Ring))
        {
            AI.SelectCard(CardId.Crown, CardId.Red, CardId.White, CardId.Re, CardId.Stage, CardId.Pink, CardId.Yellow);
        }
        else if (Bot.HasInDeck(CardId.White) && Enemy.LifePoints <= 4000)
        {
            AI.SelectCard(CardId.White, CardId.Red, CardId.Pink, CardId.Re, CardId.Stage, CardId.Crown, CardId.Yellow);
        }
        else if (Bot.HasInGraveyard(CardId.White) && Bot.HasInDeck(CardId.Crown))
        {
            AI.SelectCard(CardId.Crown, CardId.Red, CardId.Pink, CardId.Re, CardId.Stage, CardId.White, CardId.Yellow);
        }
        else
        {
            AI.SelectCard(CardId.Red, CardId.Pink, CardId.Re, CardId.Crown, CardId.Stage, CardId.White, CardId.Yellow);
        }
        return true;
    }

    public bool White_eff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Duel.Phase >= DuelPhase.Main2) return false;
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            if (Bot.BattlingMonster == null || Enemy.BattlingMonster == null || !IsTrickstar(Bot.BattlingMonster) || Bot.BattlingMonster.HasPosition(CardPosition.Defence)) return false;
            if (Bot.BattlingMonster.Attack <= Enemy.BattlingMonster.RealPower && Bot.BattlingMonster.Attack + Bot.BattlingMonster.BaseAttack >= Enemy.BattlingMonster.RealPower)
            {
                white_eff_used = true;
                return true;
            }
            return false;
        }
        else
        {
            if (Enemy.GetMonsterCount() == 0 && !Util.IsTurn1OrMain2())
            {
                white_eff_used = true;
                return true;
            }
            else if (Enemy.GetMonsterCount() != 0)
            {
                ClientCard tosolve = Util.GetBestEnemyMonster(true);
                ClientCard self_card = Bot.GetMonsters().GetHighestAttackMonster();
                if (tosolve == null || self_card == null || (tosolve != null && self_card != null && !IsTrickstar(self_card)))
                {
                    if (Enemy.GetMonsters().GetHighestAttackMonster() == null ||
                        Enemy.GetMonsters().GetHighestDefenseMonster() == null ||
                        Enemy.GetMonsters().GetHighestAttackMonster().GetDefensePower() < 2000 ||
                        Enemy.GetMonsters().GetHighestDefenseMonster().GetDefensePower() < 2000)
                    {
                        white_eff_used = true;
                        return true;
                    }
                    else return false;
                }
                if (tosolve != null && self_card != null && IsTrickstar(self_card) && !tosolve.IsMonsterHasPreventActivationEffectInBattle())
                {
                    int defender_power = tosolve.GetDefensePower();
                    Logger.DebugWriteLine("battle check 0:" + Duel.Phase.ToString());
                    Logger.DebugWriteLine("battle check 1:" + self_card.Attack.ToString());
                    Logger.DebugWriteLine("battle check 2:" + (self_card.Attack + self_card.BaseAttack).ToString());
                    Logger.DebugWriteLine("battle check 3:" + defender_power.ToString());
                    if (self_card.Attack <= defender_power && self_card.Attack + self_card.BaseAttack >= defender_power)
                    {
                        return false;
                    }
                    else if (defender_power <= 2000)
                    {
                        white_eff_used = true;
                        return true;
                    }
                }
            }
            return false;
        }
    }
}
