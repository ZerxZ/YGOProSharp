namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool CardOfTheSoul_Starter_SearchHamonOrRaviel()
    {
        if (Card.Location != CardLocation.Hand && Card.Location != CardLocation.SpellZone) return false;
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Bot.LifePoints != 8000) return false;

        if (Card.Location == CardLocation.Hand)
        {
            SelectSTPlace(null, true);
        }
        bool hasHamon = Bot.HasInHand(CardId.HamonSacredBeastOfSinfulCatastrophe);
        bool hasRaviel = Bot.HasInHand(CardId.RavielSacredBeastOfEndlessEternity);

        if (!hasHamon && !useHamonSearchEffectAlready && Bot.HasInDeck(CardId.HamonSacredBeastOfSinfulCatastrophe))
        {
            AI.SelectCard(CardId.HamonSacredBeastOfSinfulCatastrophe);
            return true;
        }

        if ((hasHamon || useHamonSearchEffectAlready) && !hasRaviel && Bot.HasInDeck(CardId.RavielSacredBeastOfEndlessEternity))
        {
            AI.SelectCard(CardId.RavielSacredBeastOfEndlessEternity);
            return true;
        }

        return false;
    }

    private bool LightningCrash_Starter_SearchHamon()
    {
        if (Card.Location != CardLocation.Hand && Card.Location != CardLocation.SpellZone) return false;
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;

        bool hasHamon = Bot.HasInHand(CardId.HamonSacredBeastOfSinfulCatastrophe);
        bool hasKaiju = Bot.HasInHand(CardId.ThunderKingTheLightningstrikeKaiju);

        if (!hasHamon && !useHamonSearchEffectAlready && Bot.HasInDeck(CardId.HamonSacredBeastOfSinfulCatastrophe))
        {
            AI.SelectCard(CardId.HamonSacredBeastOfSinfulCatastrophe);
            SelectSTPlace(null, true);
            useLightningCrash = true;
            return true;
        }

        if (Enemy.GetMonsterCount() > 0 && !hasKaiju && Bot.HasInDeck(CardId.ThunderKingTheLightningstrikeKaiju))
        {
            AI.SelectCard(CardId.ThunderKingTheLightningstrikeKaiju);
            SelectSTPlace(null, true);
            useLightningCrash = true;
            return true;
        }
        return false;
    }

    private bool Hamon_Hand_SearchSpell()
    {
        if (Card.Location != CardLocation.Hand) return false;
        if (useHamonSearchEffectAlready) return false;

        int searchTarget = PickHamonSpellSearchTarget();
        if (searchTarget == 0) return false;

        if (IsMartyrNegatedOrInterrupted())
        {
            AI.SelectCard(searchTarget);
            AI.SelectNextCard(CardId.HamonSacredBeastOfSinfulCatastrophe);
            useHamonSearchEffectAlready = true;
            return true;
        }

        bool result = QueueSearchThenDiscard(searchTarget, CardId.HamonSacredBeastOfSinfulCatastrophe, CardId.UriaSacredBeastOfCataclysmicFire);
        if (result) useHamonSearchEffectAlready = true;
        return result;
    }

    private int PickHamonSpellSearchTarget()
    {
        if (!HasCardAccessible(CardId.UnleashingTheSacredBeasts)
            && Bot.HasInDeck(CardId.UnleashingTheSacredBeasts))
            return CardId.UnleashingTheSacredBeasts;

        if (!HasCardAccessible(CardId.SkyfireOfTheSacredBeast)
            && Bot.HasInDeck(CardId.SkyfireOfTheSacredBeast))
            return CardId.SkyfireOfTheSacredBeast;

        if (!HasCardAccessible(CardId.FallenParadiseOfTheSacredBeasts)
            && Bot.HasInDeck(CardId.FallenParadiseOfTheSacredBeasts))
            return CardId.FallenParadiseOfTheSacredBeasts;

        if (Bot.HasInDeck(CardId.UnleashingTheSacredBeasts))
            return CardId.UnleashingTheSacredBeasts;

        if (Bot.HasInDeck(CardId.SkyfireOfTheSacredBeast))
            return CardId.SkyfireOfTheSacredBeast;

        if (Bot.HasInDeck(CardId.FallenParadiseOfTheSacredBeasts))
            return CardId.FallenParadiseOfTheSacredBeasts;

        return 0;
    }

    private bool QueueSearchThenDiscard(int searchTarget, params int[] protectedIds)
    {
        if (searchTarget == 0) return false;

        ClientCard discard = GetBestDiscardCost(protectedIds.Concat(new int[] { searchTarget }));
        if (discard == null) return false;

        AI.SelectCard(searchTarget);
        AI.SelectNextCard(discard);
        return true;
    }

    private ClientCard GetBestDiscardCost(IEnumerable<int> protectedIds = null, bool preferHamon = false, bool preferOrchestrator = false)
    {
        HashSet<int> protectedSet = protectedIds == null
            ? new HashSet<int>()
            : new HashSet<int>(protectedIds);

        return Bot.Hand
            .Where(c => c != null)
            .OrderBy(c => DiscardScore(c, protectedSet, preferHamon, preferOrchestrator))
            .FirstOrDefault(c => DiscardScore(c, protectedSet, preferHamon, preferOrchestrator) < 9999);
    }

    private int DiscardScore(ClientCard card, HashSet<int> protectedIds, bool preferHamon = false, bool preferOrchestrator = false)
    {
        if (card == null) return 9999;
        if (IsNeverDiscard(card.Id)) return 9999;
        if (protectedIds != null && protectedIds.Contains(card.Id)) return 9999;

        if (preferHamon && card.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe)) return -90;
        if (preferOrchestrator && card.IsCode(CardId.TheOrchestratorOfTheSacredBeasts)) return -100;

        bool duplicate = Bot.Hand.Count(c => c != null && c.Id == card.Id) >= 2;
        if (duplicate) return 0;

        if (card.IsCode(CardId.DivineAbyssOfTheSacredBeast)) return 1; // brick in hand
        if (card.IsCode(CardId.CardOfTheSoul) && Bot.LifePoints != 8000) return 2;
        if (card.IsCode(CardId.HeavyPolymerization) && Enemy.GetMonsterCount() == 0) return 3;
        if (card.IsCode(CardId.ThunderKingTheLightningstrikeKaiju) && Enemy.GetMonsterCount() == 0) return 4;
        if (card.IsCode(CardId.MulcharmyFuwalos) && Duel.Player == 0) return 5;
        if (card.IsCode(CardId.SkyfireOfTheSacredBeast) && CountFaceupSpellTrap(CardId.SkyfireOfTheSacredBeast) >= 2) return 6;
        if (card.IsCode(CardId.LightningCrash) && useLightningCrash) return 7;
        if (card.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe, CardId.RavielSacredBeastOfEndlessEternity)) return 50;
        if (card.IsCode(CardId.AshBlossom, CardId.MaxxC, CardId.CalledByTheGrave)) return 70;
        return 20;
    }

    private int ExtraDeckSendScore(ClientCard card)
    {
        // TODO(foohyfooh): Account for conditions regarding the remaining count of cards or existing board such as
        // - keep 3 copies of Level 10 with 0 ATK if bot has The Chaotic Phantasmal Sacred Beasts still and Heavy Polymerization in hand
        // - Dimensional Barrier or Grisaille Prison preventing specific summon
        if (card.IsCode(CardId.SuperVehicroidMobileBase)) return 1;
        if (card.IsCode(CardId.SaintAzamina)) return 2;
        if (card.IsCode(CardId.SuperdreadnoughtRailCannonGustavRocket)) return 3;
        if (card.IsCode(CardId.SuperdreadnoughtRailCannonGustavMax)) return 4;
        if (card.IsCode(CardId.ThunderDragonColossus)) return 5;
        if (card.IsCode(CardId.VarudrasTheFinalBringer)) return 6;
        if (card.IsCode(CardId.Linkuriboh)) return 7;
        if (card.IsCode(CardId.SPLittleKnight)) return 8;
        if (card.IsCode(CardId.PhantasmalSacredBeastsOfChaos)) return int.MaxValue;
        // Send unknown cards first
        return 0;
    }

    private bool IsNeverDiscard(int id)
    {
        if (id == CardId.UriaSacredBeastOfCataclysmicFire) return true;

        return id == CardId.PhantasmalSacredBeastsOfChaos
            || id == CardId.ThunderDragonColossus
            || id == CardId.VarudrasTheFinalBringer
            || id == CardId.SPLittleKnight
            || id == CardId.SuperdreadnoughtRailCannonGustavRocket
            || id == CardId.SuperdreadnoughtRailCannonGustavMax;
    }

    private bool Unleashing_Main_Search3Discard2()
    {
        if (Card.Location != CardLocation.Hand && Card.Location != CardLocation.SpellZone) return false;
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;

        unleashingHamonLinePlan = useHamonSearchEffectAlready;

        return true;
    }

    private bool Unleashing_GY_Recovery()
    {
        if (Card.Location != CardLocation.Grave) return false;

        if (!Bot.HasInHand(CardId.HamonSacredBeastOfSinfulCatastrophe)
            && Bot.HasInDeck(CardId.HamonSacredBeastOfSinfulCatastrophe)
            && Bot.HasInDeck(CardId.UnleashingTheSacredBeasts))
        {
            AI.SelectCard(CardId.HamonSacredBeastOfSinfulCatastrophe);
            return true;
        }

        foreach (int id in SacredBeastMonsterSearchPriority())
        {
            if (Bot.HasInHand(id)) continue;

            AI.SelectCard(id);
            return true;
        }

        return false;
    }

    private int[] SacredBeastMonsterSearchPriority()
    {
        return new int[]
        {
            CardId.HamonSacredBeastOfSinfulCatastrophe,
            CardId.RavielSacredBeastOfEndlessEternity,
            CardId.UriaSacredBeastOfCataclysmicFire
        };
    }
}
