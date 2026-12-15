namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        ClientCard hayate = attackers.FirstOrDefault(card => card.IsCode(CardId.Hayate));
        if (hayate != null && GetHayateCrashTarget(hayate, defenders) != null)
            return hayate;

        if (Bot.HasInMonstersZone(CardId.BorrelswordDragon, true))
        {
            ClientCard raye = attackers.FirstOrDefault(card => card.IsCode(CardId.Raye));
            if (raye != null)
                return raye;

            ClientCard borrelsword = attackers.FirstOrDefault(card => card.IsCode(CardId.BorrelswordDragon));
            if (borrelsword != null)
                return borrelsword;
        }
        return base.OnSelectAttacker(attackers, defenders);
    }

    public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        if (defenders.Count == 0 && Bot.HasInMonstersZone(CardId.BorrelswordDragon, true))
        {
            ClientCard raye = attackers.FirstOrDefault(card => card.IsCode(CardId.Raye));
            if (raye != null)
                return AI.Attack(raye, null);
        }
        return base.OnBattle(attackers, defenders);
    }

    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
    {
        if (attacker.IsCode(CardId.Hayate))
        {
            ClientCard target = GetHayateCrashTarget(attacker, defenders);
            if (target != null)
            {
                return AI.Attack(attacker, target);
            }
            if (attacker.CanDirectAttack)
                return AI.Attack(attacker, null);
        }
        return base.OnSelectAttackTarget(attacker, defenders);
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!defender.IsMonsterHasPreventActivationEffectInBattle() &&
            attacker.IsCode(CardId.BorrelswordDragon) && !attacker.IsDisabled() &&
            !BorrelswordAttackEffectUsed && defender.IsFaceup())
        {
            int halfAttack = (defender.Attack + 1) / 2;
            attacker.RealPower += halfAttack;
            if (defender.IsAttack())
                defender.RealPower = halfAttack;
        }
        return base.OnPreBattleBetween(attacker, defender);
    }

    private ClientCard GetHayateCrashTarget(ClientCard hayate, IList<ClientCard> defenders)
    {
        if (Duel.Player != 0 || Duel.Phase <= DuelPhase.Main1 || Duel.Phase >= DuelPhase.Main2)
            return null;
        if (!Bot.HasInMonstersZone(CardId.BorrelswordDragon, true) ||
            RayeGraveEffectUsed || hayate.IsDisabled() ||
            !Bot.HasInGraveyard(CardId.Raye))
            return null;

        return defenders
            .Where(card => IsHayateCrashTarget(hayate, card))
            .OrderBy(card => card.GetDefensePower())
            .FirstOrDefault();
    }

    private bool IsHayateCrashTarget(ClientCard hayate, ClientCard target)
    {
        if (hayate == null || target == null || !target.IsAttack() ||
            target.IsMonsterHasPreventActivationEffectInBattle())
            return false;
        int hayatePower = hayate.GetAttackPower();
        return target.GetDefensePower() >= hayatePower &&
            target.GetDefensePower() - hayatePower < Bot.LifePoints;
    }
}
