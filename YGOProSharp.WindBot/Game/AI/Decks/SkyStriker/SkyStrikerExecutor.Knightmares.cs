namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool KnightmarePhoenixSummon()
    {
        if (IsTopologicComboLinkSummonReady())
            return false;
        if (Util.GetProblematicEnemySpell() == null)
            return false;
        return SelectKnightmareLinkMaterials(false);
    }

    private bool KnightmarePhoenixEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        ClientCard target = Util.GetProblematicEnemySpell();
        if (target == null || IsCurrentChainHandled(target) || Bot.Hand.Count == 0)
            return false;
        MarkCurrentChainHandled(target);
        SelectDiscard();
        AI.SelectNextCard(target);
        return true;
    }

    private bool KnightmareCerberusSummon()
    {
        if (IsTopologicComboLinkSummonReady())
            return false;
        if (GetProblematicKnightmareCerberusTarget() == null)
            return false;
        return SelectKnightmareLinkMaterials(false);
    }

    private bool KnightmareCerberusEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        ClientCard target = GetProblematicKnightmareCerberusTarget();
        if (target == null || Bot.Hand.Count == 0)
            return false;
        MarkCurrentChainHandled(target);
        SelectDiscard();
        AI.SelectNextCard(target);
        return true;
    }

    private bool KnightmarePhoenixUnlockSummon()
    {
        if (!ShouldUnlockMainMonsterZones())
            return false;
        if (Util.GetProblematicEnemySpell() == null &&
            GetProblematicKnightmareCerberusTarget() != null)
            return false;
        return SelectKnightmareLinkMaterials(true);
    }

    private bool KnightmareCerberusUnlockSummon()
    {
        return ShouldUnlockMainMonsterZones() && SelectKnightmareLinkMaterials(true);
    }

    private bool ShouldUnlockMainMonsterZones()
    {
        if (Duel.Player != 0 || Duel.CurrentChain.Count > 0 ||
            Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2 ||
            Bot.GetMonsterCount() > 2 || EmptyMainMonsterZone())
            return false;

        return HasUsefulBlockedSkyStrikerSpell() ||
            (Bot.GetMonsters().Any(IsDisposableMonster) && Enemy.GetMonsterCount() > 0);
    }

    private bool SelectKnightmareLinkMaterials(bool requireExtraMonsterZone)
    {
        List<ClientCard> materials;
        if (requireExtraMonsterZone)
        {
            materials = Bot.GetMonsters()
                .Where(card => card.IsFaceup() && !card.IsCode(CardId.BorrelswordDragon))
                .OrderBy(GetLinkMaterialValue)
                .ToList();
            if (materials.Count != 2 || materials.Select(card => card.Id).Distinct().Count() != 2 ||
                !Util.CanMakeLinkRating(materials, 2))
                return false;
        }
        else
        {
            materials = GetLinkMaterials(2, 2, 2, false, true);
        }
        if (materials == null)
            return false;
        int available = Util.GetBotAvailZonesFromExtraDeck(materials);
        if (requireExtraMonsterZone && !Duel.IsNewRule2020 &&
            (available & Zones.ExtraMonsterZones) == 0)
            return false;
        AI.SelectMaterials(materials);
        if (requireExtraMonsterZone)
            AI.SelectPlace(Zones.ExtraMonsterZones);
        return true;
    }

    private ClientCard GetProblematicKnightmareCerberusTarget()
    {
        List<ClientCard> targets = Enemy.GetMonstersInMainZone()
            .Where(card => card.IsSpecialSummoned && !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeMonsterTarget() && !IsCurrentChainHandled(card))
            .ToList();
        ClientCard problematic = Util.GetProblematicEnemyMonster(0, true);
        if (problematic != null && targets.Contains(problematic))
            return problematic;
        return null;
    }

    private bool KnightmareUnicornSummon()
    {
        ClientCard halqifibrax = Bot.GetMonsters().FirstOrDefault(card =>
            card.IsCode(CardId.CrystronHalqifibrax));
        ClientCard tuner = Bot.GetMonsters().FirstOrDefault(card =>
            card != halqifibrax && card.IsTuner() && card.IsFaceup());
        if (halqifibrax != null && tuner != null)
        {
            List<ClientCard> comboMaterials = new List<ClientCard> { halqifibrax, tuner };
            if (Util.GetBotAvailZonesFromExtraDeck(comboMaterials) != 0)
            {
                AI.SelectMaterials(comboMaterials);
                return true;
            }
        }

        if (Util.GetProblematicEnemyCard(0, true) == null)
            return false;
        List<ClientCard> materials = GetLinkMaterials(3, 2, 3, false, true);
        if (materials == null)
            return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool KnightmareUnicornEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        if (TopologicComboStarted && HasTopologicComboPayoff() && Bot.Hand.Count < 2)
            return false;

        ClientCard target = Util.GetProblematicEnemyCard(0, true) ?? Util.GetBestEnemyCard(false, true);
        if (target == null || IsCurrentChainHandled(target) ||
            BorrelswordComboStarted && Enemy.GetMonsterCount() == 1)
            return false;
        MarkCurrentChainHandled(target);
        SelectDiscard();
        AI.SelectNextCard(target);
        return true;
    }
}
