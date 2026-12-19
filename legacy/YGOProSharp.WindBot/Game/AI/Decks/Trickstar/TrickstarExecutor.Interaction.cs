namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Abyss_eff()
    {
        // tuner ss
        if (ActivateDescription == -1)
        {
            AI.SelectCard(CardId.Ghost, CardId.TG, CardId.Tuner, CardId.Urara, CardId.BF);
            return true;
        }
        ;
        // counter
        if (!Enemy.HasInMonstersZone(CardId.Ghost) || Enemy.GetHandCount() <= 1)
        {
            ClientCard tosolve = Util.GetProblematicEnemyCard();
            if (tosolve == null)
            {
                if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard() != null)
                {
                    ClientCard target = Util.GetLastChainCard();
                    if (target.HasPosition(CardPosition.FaceUp) && (target.Location == CardLocation.MonsterZone || target.Location == CardLocation.SpellZone)) tosolve = target;
                }
            }
            if (tosolve != null)
            {
                AI.SelectCard(tosolve);
                return true;
            }
        }
        return false;
    }

    public bool Pot_Act()
    {
        if (!spell_trap_activate()) return false;
        if (Bot.Deck.Count > 15)
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
            return true;
        }
        return false;
    }

    public bool Hand_act_eff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.IsCode(CardId.Urara) && Util.GetLastChainCard().HasSetcode(0x11e) && Util.GetLastChainCard().Location == CardLocation.Hand) // Danger! archtype hand effect
            return false;
        if (Card.IsCode(CardId.Urara) && Bot.HasInHand(CardId.LockBird) && Bot.HasInSpellZone(CardId.Re)) return false;
        if (Card.IsCode(CardId.Ghost) && Card.Location == CardLocation.Hand && Bot.HasInMonstersZone(CardId.Ghost)) return false;
        return (Duel.LastChainPlayer == 1);
    }

    public bool Exterio_counter()
    {
        if (Duel.LastChainPlayer == 1)
        {
            AI.SelectCard(Useless_List());
            return true;
        }
        return false;
    }

    public bool G_act()
    {
        return Duel.Player == 1 && !DefaultCheckWhetherCardIsNegated(Card);
    }

    public bool LockBird_act()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Duel.Player == 0 || lockbird_used) return false;
        lockbird_useful = true;
        if (Bot.HasInSpellZone(CardId.Re))
        {
            if (Util.ChainContainsCard(CardId.Re)) lockbird_used = true;
            return Util.ChainContainsCard(CardId.Re);
        }
        lockbird_used = true;
        return true;
    }

    public bool Reincarnation()
    {
        if (Card.Location == CardLocation.Grave) return Ts_reborn();
        if (!spell_trap_activate()) return false;
        if (Bot.HasInHand(CardId.LockBird))
        {
            if (lockbird_useful || Util.IsChainTarget(Card) || (Duel.Player == 1 && Util.ChainContainsCard(CardId.Feather)))
            {
                lockbird_useful = false;
                return true;
            }
            return false;
        }
        return true;
    }

    public bool Ring_act()
    {
        if (Duel.LastChainPlayer == 0 && Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(CardId.Ghost)) return false;
        if (!spell_trap_activate()) return false;
        ClientCard target = Util.GetProblematicEnemyMonster();
        if (target == null && Util.IsChainTarget(Card))
        {
            target = Util.GetBestEnemyMonster();
        }
        if (target != null)
        {
            if (Bot.LifePoints <= target.Attack) return false;
            AI.SelectCard(target);
            return true;
        }
        return false;
    }

    // unfinished.
    public bool GraveCall_eff()
    {
        if (!spell_trap_activate()) return false;
        if (Duel.LastChainPlayer == 1)
        {
            if (Util.GetLastChainCard().IsMonster())
            {
                int code = Util.GetLastChainCard().GetOriginCode();
                if (CheckWhetherNegated(code)) return false;
                ClientCard target = Enemy.Graveyard.GetFirstMatchingCard(c => c.GetOriginCode() == code);
                if (target != null)
                {
                    currentNegatingIdList.Add(code);
                    AI.SelectCard(target);
                    return true;
                }
            }
        }
        return false;
    }

    public bool DarkHole_eff()
    {
        if (!spell_trap_activate()) return false;
        if (Bot.GetMonsterCount() == 0)
        {
            int bestPower = -1;
            foreach (ClientCard hand in Bot.Hand)
            {
                if (hand.IsMonster() && hand.Attack > bestPower) bestPower = hand.Attack;
            }
            int bestenemy = -1;
            foreach (ClientCard enemy in Enemy.GetMonsters())
            {
                if (enemy.IsMonsterDangerous())
                {
                    AI.SelectPlace(SelectSTPlace(Card, true));
                    return true;
                }
                if (enemy.IsFaceup() && (enemy.GetDefensePower() > bestenemy)) bestenemy = enemy.GetDefensePower();
            }
            if (bestPower <= bestenemy)
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
                return true;
            }
        }
        return false;
    }
}
