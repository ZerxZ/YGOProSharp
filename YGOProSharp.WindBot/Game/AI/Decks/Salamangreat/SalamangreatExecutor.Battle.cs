namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    public bool Borrelsword_ss()
    {
        if (Duel.Phase != DuelPhase.Main1) return false;
        if (Duel.Turn == 1) return false;
        if (wasStallioActivated) return false;

        List<ClientCard> materials = Util.GetLinkMaterials(WeakestFirst(), 4, 3, 4,
            card => card.HasType(CardType.Effect) && (!card.HasType(CardType.Link) || card.LinkCount < 3)).FirstOrDefault();
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    public bool Borrelsword_eff()
    {
        if (ActivateDescription == -1) return true;
        if (!(Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2) && !Util.IsChainTarget(Card))
            return false;

        static bool CanChangePosition(ClientCard c) => c.IsAttack() && !c.HasType(CardType.Link);
        var target = Enemy.GetMonsters().Where(CanChangePosition).MaxBy(c => c.Attack)
            ?? Bot.GetMonsters().Where(c => CanChangePosition(c) && c.Attacked).MinBy(c => c.Attack);
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
    {
        foreach (ClientCard defender in defenders)
        {
            attacker.RealPower = attacker.GetAttackPower();
            defender.RealPower = defender.GetDefensePower();
            if (attacker.IsCode(CardId.Borrelsword) && !attacker.IsDisabled())
                return AI.Attack(attacker, defender);
            if (!OnPreBattleBetween(attacker, defender))
                continue;

            if (attacker.RealPower > defender.RealPower || (attacker.RealPower >= defender.RealPower && attacker.IsLastAttacker && defender.IsAttack()))
                return AI.Attack(attacker, defender);
        }

        if (attacker.CanDirectAttack)
            return AI.Attack(attacker, null);

        return null;
    }
}
