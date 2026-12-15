namespace WindBot.Game.AI.Decks;

public partial class BlueEyesMaxDragonExecutor
{
    private bool SpellSet()
    {
        if (Card.IsCode(CardId.InfiniteImpermanence))
            return !Bot.IsFieldEmpty();
        if (Card.IsCode(CardId.RecklessGreed))
            return true;
        if (Card.IsCode(CardId.Scapegoat))
            return true;
        return false;
    }

    private bool RecklessGreedeff()
    {
        int count = 0;
        foreach (ClientCard card in Bot.GetSpells())
        {
            if (card.IsCode(CardId.RecklessGreed))
                count++;
        }
        if (DefaultOnBecomeTarget()) return true;
        if (Duel.Player == 0 && Duel.Phase >= DuelPhase.Main1)
        {
            if (Bot.LifePoints <= 4000 || count >= 2)
                return true;
        }
        return false;
    }

    private bool Scapegoateff()
    {
        if (Duel.Player == 0) return false;
        if (Duel.Phase == DuelPhase.End) return true;
        if (Duel.LastChainPlayer == 1 && DefaultOnBecomeTarget()) return true;
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            int total_atk = 0;
            List<ClientCard> enemy_monster = Enemy.GetMonsters();
            foreach (ClientCard m in enemy_monster)
            {
                if (m.IsAttack() && !m.Attacked) total_atk += m.Attack;
            }
            if (total_atk >= Bot.LifePoints) return true;
        }
        return false;
    }

    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders) =>
        attackers.FirstOrDefault(c => c.IsCode(CardId.BlueEyesChaosMaxDragon)) ?? base.OnSelectAttacker(attackers, defenders);

    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
    {
        if (attacker.IsCode(CardId.BlueEyesChaosMaxDragon) && !attacker.IsDisabled() &&
            Enemy.HasInMonstersZone(new[] { CardId.DeviritualTalismandra, CardId.DevirrtualCandoll }))
        {
            for (int i = 0; i < defenders.Count; i++)
            {
                ClientCard defender = defenders[i];
                attacker.RealPower = attacker.GetAttackPower();
                defender.RealPower = defender.GetDefensePower();
                if (!OnPreBattleBetween(attacker, defender))
                    continue;
                if (defender.IsCode(CardId.DevirrtualCandoll, CardId.DeviritualTalismandra))
                {
                    return AI.Attack(attacker, defender);
                }
            }
        }
        return base.OnSelectAttackTarget(attacker, defenders);
    }

    public override bool OnSelectHand()
    {
        return false;
    }
}
