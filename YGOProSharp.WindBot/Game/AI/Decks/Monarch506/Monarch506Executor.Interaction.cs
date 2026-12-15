namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool MysticalSpaceTyphoonActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        ClientCard lastChainCard = Util.GetLastChainCard();
        bool equipTargetsSpiritReaper =
            lastChainCard != null &&
            lastChainCard.Controller == 1 &&
            lastChainCard.IsSpell() &&
            lastChainCard.HasType(CardType.Equip) &&
            Duel.LastChainTargets.Any(card =>
                card.IsCode(CardId.SpiritReaper));
        if (equipTargetsSpiritReaper)
            return false;

        ClientCard equipTarget = GetHighPriorityEnemyEquipSpellTarget(false);
        if (equipTarget != null)
        {
            AI.SelectCard(equipTarget);
            return true;
        }

        ClientCard attacker = Duel.Phase == DuelPhase.BattleStep &&
            Bot.UnderAttack
            ? Enemy.BattlingMonster
            : null;
        equipTarget = attacker == null
            ? null
            : attacker.EquipCards.FirstOrDefault(card =>
                card.Controller == 1 &&
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeSpellTrapTarget());
        if (equipTarget != null)
        {
            AI.SelectCard(equipTarget);
            return true;
        }

        List<ClientCard> spells = Enemy.GetSpells();
        ClientCard target = Enemy.SpellZone.GetFloodgate();
        if (target == null && Duel.Player == 0)
            target = spells.FirstOrDefault(card => card.IsFacedown());
        if (target == null && Duel.Player == 1)
            target = spells.FirstOrDefault(card =>
                card.HasType(CardType.Continuous) ||
                card.HasType(CardType.Field));
        if (target == null)
            return false;

        AI.SelectCard(target);
        return true;
    }

    private ClientCard GetHighPriorityEnemyEquipSpellTarget(bool monsterEffect)
    {
        var highPriorityIds = new[]
        {
            CardId.SnatchSteal,
            CardId.PrematureBurial
        };
        ClientCard lastChainCard = Util.GetLastChainCard();
        if (lastChainCard != null &&
            lastChainCard.Controller == 1 &&
            lastChainCard.Location == CardLocation.SpellZone &&
            lastChainCard.IsCode(highPriorityIds) &&
            !lastChainCard.IsShouldNotBeTarget() &&
            (monsterEffect
                ? !lastChainCard.IsShouldNotBeMonsterTarget()
                : !lastChainCard.IsShouldNotBeSpellTrapTarget()))
        {
            return lastChainCard;
        }

        return Enemy.GetSpells().FirstOrDefault(card =>
            card.IsFaceup() &&
            card.IsCode(highPriorityIds) &&
            !card.IsShouldNotBeTarget() &&
            (monsterEffect
                ? !card.IsShouldNotBeMonsterTarget()
                : !card.IsShouldNotBeSpellTrapTarget()));
    }

    private bool BookOfMoonActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        ClientCard attacker = Enemy.BattlingMonster;
        if (ShouldStopAttack(attacker) &&
            attacker.IsFaceup() &&
            !attacker.HasType(CardType.Link) &&
            !IsCardAlreadyHandledInCurrentChain(attacker))
        {
            AI.SelectCard(attacker);
            return true;
        }

        ClientCard threat = Duel.LastSummonedCards
            .FirstOrDefault(card =>
                card.Controller == 1 &&
                card.IsFloodgate() &&
                card.IsFaceup() &&
                !card.HasType(CardType.Link) &&
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeSpellTrapTarget() &&
                !IsCardAlreadyHandledInCurrentChain(card));
        if (threat == null &&
            Duel.Phase > DuelPhase.Main1 &&
            Duel.Phase < DuelPhase.Main2)
        {
            threat = Util.GetProblematicEnemyMonster(0, true);
            if (threat != null &&
                (!threat.IsFaceup() ||
                threat.HasType(CardType.Link) ||
                threat.IsShouldNotBeTarget() ||
                threat.IsShouldNotBeSpellTrapTarget() ||
                IsCardAlreadyHandledInCurrentChain(threat)))
            {
                threat = null;
            }
        }
        if (threat == null)
            return false;

        AI.SelectCard(threat);
        return true;
    }
}
