namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool BorreloadSavageDragonSummon() =>
        SelectSynchroMaterials(2, CardId.CupidPitch, CardId.MechaPhantomBeastToken, CardId.AquamancerOfTheSanctuary);

    private bool BorreloadSavageDragonEffect()
    {
        if (ActivateDescription == -1)
            AI.SelectCard(CardId.MechaPhantomBeastAuroradon, CardId.CrystronHalqifibrax, CardId.PredaplantVerteAnaconda);
        return true;
    }

    private bool TGHyperLibrarianSummon() =>
        SelectSynchroMaterials(3, CardId.MechaPhantomBeastOLion, CardId.MechaPhantomBeastToken, CardId.AquamancerOfTheSanctuary);
    private bool CupidPitchSummon() =>
        SelectSynchroMaterials(3, CardId.JetSynchron, CardId.EffectVeiler, CardId.MechaPhantomBeastToken,
            CardId.AquamancerOfTheSanctuary, CardId.Sangan, CardId.TGHyperLibrarian, CardId.BraveToken);

    private bool CupidPitchEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            AI.SelectOption(1); // level up
        }
        else
        {
            AI.SelectCard(CardId.NemesesCorridor);
        }
        return true;
    }

    private bool BaronessDeFleurSummon()
    {
        if (SelectSynchroMaterials(2, CardId.CupidPitch, CardId.TGWonderMagician, CardId.TGHyperLibrarian))
            return true;
        if (!Bot.HasInMonstersZone(CardId.BraveToken) &&
            SelectSynchroMaterials(2, CardId.AshBlossomJoyousSpring, CardId.CrusadiaArboria, CardId.WanderingGryphonRider))
            return true;
        return (!Bot.HasInMonstersZone(CardId.WanderingGryphonRider) || Bot.HasInHand(CardId.RiteofAramesia)) &&
            SelectSynchroMaterials(2, CardId.CoralDragon, CardId.BraveToken);
    }

    private bool BaronessDeFleurEffect()
    {
        if (Duel.LastChainPlayer == 0)
        {
            return false;
        }
        if (Duel.LastChainPlayer == 1)
        {
            BaronessDeFleurUsed = true;
            return true;
        }
        if (Duel.Phase == DuelPhase.Standby && BaronessDeFleurUsed)
        {
            BaronessDeFleurUsed = false;
            return true;
        }
        if (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)
        {
            ClientCard target = Util.GetProblematicEnemyCard(canBeTarget: true);
            if (target == null)
                target = Util.GetBestEnemyCard(canBeTarget: true);
            if (target != null)
            {
                AI.SelectCard(target);
                return true;
            }
        }
        return false;
    }

    private bool VirtualWorldKyubiShenshenSummon()
    {
        if (Bot.HasInMonstersZone(CardId.DestinyHeroDestroyPhoenixEnforcer))
            return false;

        if (SelectSynchroMaterials(2, CardId.CoralDragon, CardId.AquamancerOfTheSanctuary, CardId.Sangan))
            return true;
        return !Bot.HasInMonstersZone(CardId.BraveToken) &&
            SelectSynchroMaterials(2, CardId.MechaPhantomBeastOLion, CardId.WanderingGryphonRider);
    }

    private bool SelectSynchroMaterials(int requiredOnField, params int[] priorities)
    {
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(priorities)) < requiredOnField)
            return false;
        AI.SelectMaterials(priorities);
        return true;
    }

    private bool VirtualWorldKyubiShenshenEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.MonsterZone && Bot.HasInBanished(CardId.AquamancerOfTheSanctuary))
        {
            AI.SelectCard(CardId.AquamancerOfTheSanctuary);
            return true;
        }
        else
        {
            int[] costs = new[] {
                CardId.NemesesCorridor,
                CardId.Sangan,
                CardId.CrusadiaArboria,
                CardId.AshBlossomJoyousSpring,
                CardId.MechaPhantomBeastOLion,
                CardId.MaxxC,
                CardId.EffectVeiler,
                CardId.ThunderDragonColossus,
                CardId.BorreloadSavageDragon,
                CardId.CoralDragon,
                CardId.TGHyperLibrarian,
                CardId.TGWonderMagician,
                CardId.CupidPitch,
                CardId.CrystronHalqifibrax,
                CardId.PredaplantVerteAnaconda,
                CardId.LinkSpider,
                CardId.SalamangreatAlmiraj
            };
            AI.SelectCard(costs);
            AI.SelectNextCard(costs);
            return true;
        }
    }

    private bool CoralDragonEffect()
    {
        if (Card.Location == CardLocation.Grave)
            return true;
        ClientCard target = Util.GetProblematicEnemyCard(canBeTarget: true);
        if (target != null)
        {
            AI.SelectCard(target);
            return true;
        }
        return false;
    }
}
