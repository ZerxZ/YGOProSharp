namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public void Red_SelectPos(ClientCard return_card = null)
    {
        int self_power = (Bot.HasInHand(CardId.White) && !white_eff_used) ? 3200 : 1600;
        if (Duel.Player == 0)
        {
            List<ClientCard> monster_list = Bot.GetMonsters();
            monster_list.Sort(CardContainer.CompareCardAttack);
            monster_list.Reverse();
            foreach (ClientCard card in monster_list)
            {
                if (IsTrickstar(card) && card != return_card && card.HasPosition(CardPosition.Attack))
                {
                    int this_power = (Bot.HasInHand(CardId.White) && !white_eff_used) ? (card.RealPower + card.Attack) : card.RealPower;
                    if (this_power >= self_power) self_power = this_power;
                }
                else if (card.RealPower >= self_power) self_power = card.RealPower;
            }
        }
        ClientCard bestenemy = Util.GetOneEnemyBetterThanValue(self_power, true);
        if (bestenemy != null) AI.SelectPosition(CardPosition.FaceUpDefence);
        else AI.SelectPosition(CardPosition.FaceUpAttack);
        return;
    }

    public bool Red_ss()
    {
        if ((Util.ChainContainsCard(CardId.DarkHole) || Util.ChainContainsCard(_CardId.InterruptedKaijuSlumber) || Util.ChainContainsCard(_CardId.TorrentialTribute)) && Util.ChainContainsCard(CardId.Red)) return false;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Duel.LastChainPlayer == 0 && Util.GetLastChainCard().IsCode(CardId.Red))
        {
            foreach (ClientCard m in Bot.GetMonsters())
            {
                if (Util.IsChainTarget(m) && IsTrickstar(m))
                {
                    AI.SelectCard(m);
                    Red_SelectPos();
                    return true;
                }
            }
        }
        if (Duel.LastChainPlayer == 1) return true;

        if (Duel.Player == 0 && Util.IsTurn1OrMain2()) return false;
        if (Duel.Phase <= DuelPhase.Main1 || Duel.Phase >= DuelPhase.Main2) return false;
        var threat = Util.GetOneEnemyBetterThanMyBest();
        if (Duel.Player == 0) return TryLycorisAfterAttack(threat);
        if (threat == null) return false;
        var monsters = Bot.GetMonsters();
        monsters.Sort(CardContainer.CompareDefensePower);
        var target = monsters.FirstOrDefault(c => IsTrickstar(c) && !c.IsCode(CardId.Red));
        return target != null && ReturnForLycoris(target);
    }

    private bool TryLycorisAfterAttack(ClientCard threat)
    {
        foreach (var monster in Bot.GetMonsters())
        {
            if (!IsTrickstar(monster) || monster.IsCode(CardId.Red)) continue;
            if (monster.Attacked) return ReturnForLycoris(monster);
            if (monster.IsCode(CardId.Pink)) return false;
            if (threat == null) continue;
            if (Bot.HasInHand(CardId.White))
            {
                if (monster.Attack + monster.BaseAttack < threat.Attack)
                    return ReturnForLycoris(monster, threat.Attack > 3200);
                continue;
            }
            if (threat.Attack <= 3200 && monster.IsCode(CardId.White)) return ReturnForLycoris(monster);
            if (monster.Attack >= threat.Attack) continue;

            int attack = Enemy.GetMonsters().GetLowestAttackMonster()?.Attack ?? 99999;
            int defense = Enemy.GetMonsters().GetLowestDefenseMonster()?.Defense ?? 99999;
            if (monster.Attack > Math.Min(99999, Math.Min(attack, defense))) return false;
            return ReturnForLycoris(monster, threat.Attack > 1600);
        }
        return false;
    }

    private bool ReturnForLycoris(ClientCard target, bool defend = false)
    {
        if (defend) AI.SelectPosition(CardPosition.FaceUpDefence);
        AI.SelectCard(target);
        Red_SelectPos(target);
        return true;
    }
}
