namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool CanUseGlowUpBulbEffect()
    {
        return !GlowUpBulbEffectUsed &&
            (Bot.HasInDeck(CardId.GlowUpBulb) ||
                Bot.HasInHandOrInGraveyard(CardId.GlowUpBulb));
    }

    private bool ShouldStartBorrelswordCombo(bool hornetWillProvideMaterial)
    {
        if (Duel.Player != 0 || Duel.Turn == 1 || Duel.Phase != DuelPhase.Main1 ||
            NormalSummoned ||
            !Bot.HasInExtra(CardId.CrystronHalqifibrax) ||
            !Bot.HasInExtra(CardId.BorrelswordDragon) ||
            !Bot.Hand.Any(card => card.IsTuner()) ||
            !CanUseGlowUpBulbEffect())
            return false;

        bool canBuildCombo = Bot.GetMonsterCount() >= 2 ||
            Bot.HasInMonstersZone(CardId.Linkuriboh) ||
            Bot.HasInMonstersZone(CardId.Token) && Bot.HasInExtra(CardId.Linkuriboh) ||
            hornetWillProvideMaterial && Bot.HasInExtra(CardId.Linkuriboh);
        if (!canBuildCombo)
            return false;

        ClientCard hayate = Bot.GetMonsters().FirstOrDefault(card => card.IsCode(CardId.Hayate));
        if (hayate != null)
        {
            return !hayate.IsDisabled() && !RayeGraveEffectUsed &&
                Bot.HasInGraveyard(CardId.Raye) &&
                Enemy.GetMonsters().Any(card => IsHayateCrashTarget(hayate, card));
        }

        int enemyPositionTargets = Enemy.GetMonsters().Count(IsBorrelswordPositionTarget);
        bool hasOwnPositionTarget = Bot.GetMonsters().Any(IsBorrelswordPositionTarget);
        return enemyPositionTargets >= 3 || hasOwnPositionTarget ||
            CanPrepareBorrelswordTargetWithSharkCannon();
    }

    private bool ShouldStartTopologicCombo()
    {
        ClientCard material = Bot.GetMonsters().FirstOrDefault(card =>
            card.IsFaceup() && (IsDisposableMonster(card) ||
                card.IsCode(CardId.Raye, CardId.Kagari, CardId.Hayate, CardId.Shizuku)));
        bool hasNormalSummonTuner = Bot.Hand.Any(card => card.IsTuner());
        return Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 &&
            !BorrelswordComboStarted && !TopologicComboStarted && !NormalSummoned &&
            material != null && hasNormalSummonTuner &&
            HasTopologicComboPayoff() &&
            Bot.HasInExtra(CardId.CrystronHalqifibrax) &&
            Bot.HasInExtra(CardId.KnightmareUnicorn) &&
            Bot.HasInExtra(CardId.TopologicBomberDragon) &&
            CanUseGlowUpBulbEffect();
    }

    private bool HasTopologicComboPayoff()
    {
        return (Util.IsTurn1OrMain2() || Enemy.GetMonstersInMainZone().Count >= 2) &&
            Bot.HasInHandOrInSpellZone(CardId.HornetDrones);
    }

    private bool IsTopologicComboLinkSummonReady()
    {
        if (!TopologicComboStarted || !HasTopologicComboPayoff())
            return false;
        ClientCard halqifibrax = Bot.GetMonsters().FirstOrDefault(card =>
            card.IsCode(CardId.CrystronHalqifibrax));
        bool canSummonUnicorn = halqifibrax != null &&
            Bot.GetMonsters().Any(card => card != halqifibrax && card.IsTuner() && card.IsFaceup()) &&
            Bot.HasInExtra(CardId.KnightmareUnicorn);
        bool canSummonTopologic = Bot.HasInMonstersZone(CardId.KnightmareUnicorn) &&
            Bot.HasInMonstersZone(CardId.GlowUpBulb) &&
            Bot.HasInExtra(CardId.TopologicBomberDragon);
        return canSummonUnicorn || canSummonTopologic;
    }

    private bool TopologicBomberDragonSummon()
    {
        if (TopologicComboStarted && HasTopologicComboPayoff())
        {
            ClientCard unicorn = Bot.GetMonsters().FirstOrDefault(card =>
                card.IsCode(CardId.KnightmareUnicorn));
            ClientCard bulb = Bot.GetMonsters().FirstOrDefault(card =>
                card.IsCode(CardId.GlowUpBulb));
            if (unicorn != null && bulb != null)
            {
                List<ClientCard> comboMaterials = new List<ClientCard> { unicorn, bulb };
                if (Util.GetBotAvailZonesFromExtraDeck(comboMaterials) != 0)
                {
                    AI.SelectMaterials(comboMaterials);
                    return true;
                }
            }
        }

        if (Bot.HasInMonstersZone(CardId.Shizuku) ||
            Bot.HasInExtra(CardId.Shizuku) && Bot.GetMonsters().Any(card =>
                card.IsCode(CardId.Raye, CardId.Kagari, CardId.Hayate)))
            return false;
        List<ClientCard> materials = GetLinkMaterials(4, 2, 4, true, false);
        if (materials == null)
            return false;
        AI.SelectMaterials(materials);
        return true;
    }
}
