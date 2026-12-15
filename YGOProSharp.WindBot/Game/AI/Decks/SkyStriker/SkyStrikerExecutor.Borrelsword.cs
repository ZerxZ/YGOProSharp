namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool IsBorrelswordPositionTarget(ClientCard target)
    {
        return target != null && target.IsFaceup() && target.IsAttack() &&
            IsBorrelswordTargetableMonster(target);
    }

    private bool IsBorrelswordTargetableMonster(ClientCard target)
    {
        return target != null && !target.HasType(CardType.Link) &&
            !target.IsShouldNotBeTarget() && !target.IsShouldNotBeMonsterTarget();
    }

    private bool CanPrepareBorrelswordTargetWithSharkCannon()
    {
        return HaveThreeSpellsInGrave() &&
            Bot.HasInHandOrInSpellZone(CardId.SharkCannon) &&
            Enemy.GetGraveyardMonsters().Any(card =>
                card.IsCanRevive() && IsBorrelswordTargetableMonster(card));
    }

    private bool BorrelswordDragonSummon()
    {
        if (Util.IsTurn1OrMain2())
            return false;

        bool committedCombo = BorrelswordComboStarted;
        bool canFinishDirectly = Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 3000;
        bool worthwhileBattle = Enemy.GetMonsters().Count(IsBorrelswordPositionTarget) >= 3 ||
            Bot.GetMonsters().Any(IsBorrelswordPositionTarget) ||
            CanPrepareBorrelswordTargetWithSharkCannon();
        if (!committedCombo && !canFinishDirectly && !worthwhileBattle)
            return false;

        ClientCard halqifibrax = Bot.GetMonsters().FirstOrDefault(card =>
            card.IsCode(CardId.CrystronHalqifibrax));
        ClientCard linkuriboh = Bot.GetMonsters().FirstOrDefault(card => card.IsCode(CardId.Linkuriboh));
        ClientCard bulb = Bot.GetMonsters().FirstOrDefault(card => card.IsCode(CardId.GlowUpBulb));
        if (halqifibrax != null && linkuriboh != null && bulb != null)
        {
            List<ClientCard> comboMaterials = new List<ClientCard> { halqifibrax, linkuriboh, bulb };
            if (Util.GetBotAvailZonesFromExtraDeck(comboMaterials) > 0)
            {
                AI.SelectMaterials(comboMaterials);
                return true;
            }
        }

        ClientCard positionTarget = Bot.GetMonsters()
            .Where(IsBorrelswordPositionTarget)
            .OrderBy(card => ControlledEnemyCards.Contains(card) ? 0 : 1)
            .ThenBy(card => card.Attack)
            .FirstOrDefault();
        List<ClientCard> materials = positionTarget == null ? null :
            GetLinkMaterials(4, 3, 4, true, false, positionTarget);
        if (materials == null)
            materials = GetLinkMaterials(4, 3, 4, true, false);
        if (materials == null)
            return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool BorrelswordDragonEffect()
    {
        if (ActivateDescription == -1 ||
            ActivateDescription == Util.GetStringId(CardId.BorrelswordDragon, 1))
        {
            BorrelswordAttackEffectUsed = true;
            return true;
        }

        if (ActivateDescription != Util.GetStringId(CardId.BorrelswordDragon, 0))
            return false;

        ClientCard target = null;
        if (Duel.Player == 0 && Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            target = Bot.GetMonsters().FirstOrDefault(card =>
                card.IsCode(CardId.Raye) && card.IsAttack() && card.Attacked);
            if (target == null)
                target = Bot.GetMonsters().FirstOrDefault(card =>
                    card.IsAttack() && card.Attacked && !card.HasType(CardType.Link));
            if (target == null && Card.Attacked)
                target = Enemy.GetMonsters()
                    .Where(IsBorrelswordPositionTarget)
                    .OrderBy(card => card.Attack)
                    .FirstOrDefault();
        }
        else if (Duel.Player == 1)
        {
            target = Enemy.GetMonsters()
                .Where(IsBorrelswordPositionTarget)
                .OrderByDescending(card => card.Attack)
                .FirstOrDefault();
        }

        if (target == null)
            return false;
        BorrelswordPositionEffectUsed = true;
        AI.SelectCard(target);
        return true;
    }
}
