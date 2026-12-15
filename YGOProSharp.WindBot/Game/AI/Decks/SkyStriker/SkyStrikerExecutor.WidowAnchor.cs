namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool WidowAnchorEffectFirst()
    {
        if (Duel.Player != 0 || Duel.CurrentChain.Count > 0)
            return false;

        ClientCard target = GetEnemyMonsterTarget(true);
        if (target == null)
            return false;

        bool canTakeControl = CanImmediatelyUseControlledMonster(target,
            Duel.Phase < DuelPhase.Main2);
        bool shouldNegate = target.IsFloodgate() || target.IsMonsterDangerous() ||
            target.IsMonsterInvincible() || target.IsMonsterShouldBeDisabledBeforeItUseEffect();
        if (!shouldNegate && !canTakeControl)
            return false;
        if (!canTakeControl && Bot.HasInHand(CardId.Afterburners))
            return false;

        return SelectWidowAnchorTarget(target, canTakeControl);
    }

    private bool WidowAnchorEffect()
    {
        if (Duel.CurrentChain.Any(card => card.Controller == 0 && card.IsCode(CardId.WidowAnchor)))
            return false;

        if (ShouldStopAttackWithWidowAnchor(Enemy.BattlingMonster))
            return SelectWidowAnchorTarget(Enemy.BattlingMonster, takeControl: true);

        var target = DefaultGetDisableMonsterTarget();
        if (target != null)
            return SelectWidowAnchorTarget(target, CanImmediatelyUseControlledMonster(target,
                Duel.Player == 0 && Duel.Phase < DuelPhase.Main2));

        if (Duel.CurrentChain.Count > 0 || !HaveThreeSpellsInGrave() || Duel.Player != 0 ||
            Duel.Phase < DuelPhase.Main1 || Duel.Phase >= DuelPhase.Main2)
            return false;

        target = GetEnemyMonsterTarget(false);
        if (target == null || target.IsDisabled() || target.HasType(CardType.Normal))
            return false;
        if (!CanImmediatelyUseControlledMonster(target, true))
            return false;
        return SelectWidowAnchorTarget(target, takeControl: true);
    }

    private bool SelectWidowAnchorTarget(ClientCard target, bool takeControl)
    {
        WidowAnchorTarget = target;
        WidowAnchorTakeControl = takeControl;
        MarkCurrentChainHandled(target);
        AI.SelectCard(target);
        return true;
    }

    private bool ShouldStopAttackWithWidowAnchor(ClientCard target)
    {
        if (Duel.CurrentChain.Count != 0 || Duel.Player != 1 || !Bot.UnderAttack ||
            !HaveThreeSpellsInGrave() || target == null || !target.HasType(CardType.Effect) ||
            target.IsDisabled() || target.IsShouldNotBeTarget() || target.IsShouldNotBeSpellTrapTarget())
            return false;

        ClientCard defender = Bot.BattlingMonster;
        int defenderPower = defender == null ? 0 : defender.GetDefensePower();
        bool wouldDestroyDefender = defender != null &&
            (target.Attack > defenderPower || target.Attack == defenderPower && defender.IsAttack());
        int battleDamage = defender == null ? target.Attack :
            defender.IsAttack() ? Math.Max(0, target.Attack - defenderPower) : 0;
        return battleDamage >= 2000 || battleDamage >= Bot.LifePoints ||
            wouldDestroyDefender && !IsDisposableMonster(defender);
    }
}
