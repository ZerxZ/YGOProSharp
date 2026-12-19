namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool VarudrasSummon()
    {
        if (Bot.HasInMonstersZone(CardId.VarudrasTheFinalBringer, true))
            return false;

        if (ShouldKeepCurrentBigBoard())
            return false;

        if (!ShouldSummonVarudras())
            return false;

        List<ClientCard> materials = PickRank10Materials();
        if (materials.Count < 2) return false;

        resolvingRank10Summon = true;
        rank10MaterialPlan = materials.Take(2).ToList();

        AI.SelectMaterials(rank10MaterialPlan);
        return true;
    }

    private bool ShouldSummonVarudras()
    {
        if (CountLevel10MonstersOnField() < 2)
            return false;

        if (Bot.HasInMonstersZone(CardId.RavielSacredBeastOfEndlessEternity, true)
            && CountFaceupMartyrOnField() >= 2
            && Enemy.GetMonsterCount() > 0)
            return false;

        if (Duel.Player == 0 && (Enemy.GetMonsterCount() > 0 || Enemy.GetSpellCount() > 0))
            return true;

        if (IsGoingFirstRank10Situation() && !HasComfortableRocketCost())
            return true;

        if (CountLevel10MonstersOnField() >= 3)
            return true;

        return false;
    }

    private bool HasComfortableRocketCost()
    {
        ClientCard cost = GetBestRocketDiscardCost();
        if (cost == null) return false;

        return Bot.Hand.Count(c => c != null) >= 2;
    }

    private bool IsGoingFirstRank10Situation()
    {
        return Duel.Player == 0
            && Enemy.GetMonsterCount() == 0
            && Enemy.GetSpellCount() == 0;
    }

    private bool GustavMaxSummon()
    {
        if (Bot.HasInMonstersZone(CardId.SuperdreadnoughtRailCannonGustavMax, true))
            return false;

        if (ShouldKeepCurrentBigBoard())
            return false;

        if (CountLevel10MonstersOnField() < 2)
            return false;

        bool wantRocket = ShouldMakeGustavRocket();
        if (!wantRocket && Enemy.LifePoints > 2000)
            return false;

        if (ShouldSummonVarudras() && !wantRocket)
            return false;

        List<ClientCard> materials = PickRank10Materials();
        if (materials.Count < 2) return false;

        resolvingRank10Summon = true;
        rank10MaterialPlan = materials.Take(2).ToList();

        AI.SelectMaterials(rank10MaterialPlan);
        return true;
    }

    private List<ClientCard> PickRank10Materials()
    {
        return Bot.GetMonsters()
            .Where(c => c != null && c.IsFaceup() && c.Level == 10)
            .Select(c => new
            {
                Card = c,
                Score = Rank10MaterialScore(c)
            })
            .Where(x => x.Score < 9999)
            .OrderBy(x => x.Score)
            .Select(x => x.Card)
            .Take(2)
            .ToList();
    }

    private int Rank10MaterialScore(ClientCard card)
    {
        if (card == null) return 9999;
        if (!card.IsFaceup()) return 9999;
        if (card.Level != 10) return 9999;

        if (card.IsCode(
            CardId.PhantasmalSacredBeastsOfChaos,
            CardId.VarudrasTheFinalBringer,
            CardId.ThunderDragonColossus,
            CardId.SuperdreadnoughtRailCannonGustavRocket,
            CardId.SuperdreadnoughtRailCannonGustavMax))
            return 9999;

        if (card.IsCode(CardId.RavielSacredBeastOfEndlessEternity)
            && CountFaceupMartyrOnField() >= 2
            && Enemy.GetMonsterCount() > 0)
            return 9999;

        bool duplicate = Bot.GetMonsters()
            .Count(c => c != null && c.IsFaceup() && c.Id == card.Id) >= 2;

        if (duplicate) return 1;

        if (card.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe)) return 10;
        if (card.IsCode(CardId.RavielSacredBeastOfEndlessEternity)) return 20;
        if (card.IsCode(CardId.UriaSacredBeastOfCataclysmicFire)) return 30;

        return 50;
    }

    private bool GustavRocketSummonOnMax()
    {
        if (!Bot.HasInExtra(CardId.SuperdreadnoughtRailCannonGustavRocket))
            return false;

        ClientCard max = Bot.GetMonsters()
            .FirstOrDefault(c => c != null
                && c.IsFaceup()
                && c.IsCode(CardId.SuperdreadnoughtRailCannonGustavMax));

        if (max == null) return false;

        ClientCard discard = GetBestRocketDiscardCost();
        if (discard == null) return false;

        if (!ShouldMakeGustavRocket())
            return false;

        resolvingGustavRocketSummon = true;
        gustavRocketDiscardPlan = discard;
        gustavRocketDiscardSelected = false;
        gustavRocketMaxSelected = false;

        AI.SelectCard(discard);
        AI.SelectMaterials(new List<ClientCard> { max });
        return true;
    }

    private bool ShouldMakeGustavRocket()
    {
        if (!Bot.HasInExtra(CardId.SuperdreadnoughtRailCannonGustavRocket))
            return false;

        if (!HasComfortableRocketCost())
            return false;

        if (IsGoingFirstRank10Situation())
            return true;

        if (Enemy.GetMonsterCount() > 0)
            return true;

        if (Enemy.Graveyard.Any(c => c != null && c.IsMonster()))
            return true;

        return false;
    }

    private ClientCard GetBestRocketDiscardCost()
    {
        HashSet<int> protect = new HashSet<int>
        {
            CardId.UriaSacredBeastOfCataclysmicFire,
            CardId.RavielSacredBeastOfEndlessEternity,
            CardId.HamonSacredBeastOfSinfulCatastrophe,
            CardId.MartyrOfTheSacredBeasts,
            CardId.DestructionChantOfTheSacredBeast,
            CardId.UnleashingTheSacredBeasts
        };

        if (!Bot.HasInSpellZone(CardId.DivineAbyssOfTheSacredBeast, true))
            protect.Add(CardId.DivineAbyssOfTheSacredBeast);

        return Bot.Hand
            .Where(c => c != null)
            .OrderBy(c => DiscardScore(c, protect))
            .FirstOrDefault(c => DiscardScore(c, protect) < 9999);
    }

    private bool GustavRocketActivate()
    {
        if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;

        int negateDesc = Util.GetStringId(CardId.SuperdreadnoughtRailCannonGustavRocket, 1);
        if (ActivateDescription != negateDesc && ActivateDescription != -1)
            return false;

        if (Card.Overlays == null || Card.Overlays.Count == 0)
            return false;

        if (Duel.LastChainPlayer != 1) return false;

        ClientCard last = Util.GetLastChainCard();
        if (last == null) return false;
        if (!last.IsMonster()) return false;

        if (!CheckLastChainShouldNegated()) return false;

        currentNegateCardList.Add(last);
        currentDestroyCardList.Add(last);
        return true;
    }

    private int ChantFusionMaterialScore(ClientCard card)
    {
        if (card == null) return 9999;

        if (card.IsCode(CardId.UriaSacredBeastOfCataclysmicFire)) return 1;

        if (card.IsCode(CardId.RavielSacredBeastOfEndlessEternity)) return 2;

        if (card.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe)) return 3;

        return 50;
    }

    private bool ShouldKeepCurrentBigBoard()
    {
        bool hasRaviel = Bot.HasInMonstersZone(CardId.RavielSacredBeastOfEndlessEternity);
        bool hasHamon = Bot.HasInMonstersZone(CardId.HamonSacredBeastOfSinfulCatastrophe);
        bool hasColossus = Bot.HasInMonstersZone(CardId.ThunderDragonColossus);
        bool hasChant = Bot.HasInHand(CardId.DestructionChantOfTheSacredBeast)
            || Bot.HasInSpellZone(CardId.DestructionChantOfTheSacredBeast);
        bool hasMartyr = Bot.HasInGraveyard(CardId.MartyrOfTheSacredBeasts);
        bool hasUria = Bot.HasInHand(CardId.UriaSacredBeastOfCataclysmicFire);

        return (hasRaviel && hasHamon && hasColossus && hasChant && hasMartyr && hasUria);
    }
}
