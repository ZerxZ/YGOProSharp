namespace WindBot.Game.AI.Decks;

public partial class PumpkingExecutor
{
    public override IList<ClientCard> OnSelectXyzMaterial(
        IList<ClientCard> cards, int min, int max)
    {
        if (selectedHublotXyzId != 0)
        {
            if ((changshiHandRescueRouteActive || IsVampireGraceRouteLive())
                && (selectedHublotXyzId == CardId.PumpkingTheGreatGhostKing
                    || selectedHublotXyzId == CardId.OfficiatorOfDoomSamuel))
            {
                List<ClientCard> roleMaterials =
                    GetChangshiRescueRank6Materials(cards);
                if (roleMaterials.Count == 2)
                {
                    DebugRoute("XYZ rescue materials: "
                        + (GetCallLinkedLevel6(roleMaterials) != null
                            ? "linked Level 6 + Level 6"
                            : "Level 6 + Level 6"));
                    return Util.CheckSelectCount(roleMaterials, cards, min, max);
                }
            }

            List<ClientCard> selected = new List<ClientCard>();
            ClientCard hublot = cards.FirstOrDefault(IsHublot);

            if (selectedHublotXyzId == CardId.OfficiatorOfDoomSamuel)
            {

                ClientCard pumpking = cards.FirstOrDefault(c =>
                    c.IsCode(CardId.PumpkingTheKingOfGraveGhosts));
                if (pumpking != null)
                    selected.Add(pumpking);
                if (hublot != null && !selected.Contains(hublot))
                    selected.Add(hublot);
            }
            else if (selectedHublotXyzId == CardId.PumpkingTheGreatGhostKing)
            {
                if (hublot != null)
                    selected.Add(hublot);

                ClientCard second = cards
                    .Where(c => c != hublot)
                    .OrderBy(c => c.IsCode(samuelRevivedCardId) ? 0 : 1)
                    .ThenBy(c => c.IsCode(CardId.PumpkingTheKingOfGraveGhosts)
                        && HasPumpkingInGrave() ? 100 : GetMaterialValue(c))
                    .ThenBy(c => c.Attack)
                    .FirstOrDefault();
                if (second != null)
                    selected.Add(second);
            }
            else
            {
                if (hublot != null)
                    selected.Add(hublot);
                selected.AddRange(cards
                    .Where(c => !selected.Contains(c))
                    .OrderBy(GetMaterialValue)
                    .ThenBy(c => c.Attack)
                    .Take(Math.Max(0, max - selected.Count)));
            }

            if (selected.Count < max)
            {
                selected.AddRange(cards
                    .Where(c => !selected.Contains(c))
                    .OrderBy(GetMaterialValue)
                    .ThenBy(c => c.Attack)
                    .Take(max - selected.Count));
            }

            return Util.CheckSelectCount(selected, cards, min, max);
        }

        return base.OnSelectXyzMaterial(cards, min, max);
    }

    public override IList<ClientCard> OnSelectLinkMaterial(
        IList<ClientCard> cards, int min, int max)
    {
        ClientCard liveUndying = cards.FirstOrDefault(c =>
            c.IsCode(CardId.TheUndyingLegion)
            && c.Overlays != null && c.Overlays.Count > 0);
        if (liveUndying != null)
        {
            List<ClientCard> safeMaterials = cards
                .Where(c => c != liveUndying)
                .OrderBy(GetZombieLinkMaterialValue)
                .ThenBy(GetMaterialValue)
                .ThenBy(c => c.Attack)
                .Take(max)
                .ToList();
            if (safeMaterials.Count >= min)
            {
                DebugRoute("LINK MATERIAL SAFETY: preserve live-material Undying");
                return Util.CheckSelectCount(safeMaterials, cards, min, max);
            }
        }

        return base.OnSelectLinkMaterial(cards, min, max);
    }

    public override bool OnSelectHand()
    {
        return true;
    }

    public override int OnSelectOption(IList<int> options)
    {

        int hublotNoTribute = options.IndexOf(
            Util.GetStringId(CardId.Hublot, 0));
        if (Duel.Player == 0 && HasHublotInHand() && hublotNoTribute >= 0)
        {
            DebugRoute("HUBLOT SUMMON OPTION: choose no-Tribute procedure index="
                + hublotNoTribute);
            return hublotNoTribute;
        }

        ChainInfo chain = Duel.GetCurrentSolvingChainInfo();
        if (doomkingOptionPending
            || (chain != null && chain.ActivateController == 0))
        {
            if (doomkingOptionPending
                || (chain != null && chain.ActivateId == CardId.DoomkingBalerdroch))
            {

                int negate = options.IndexOf(Util.GetStringId(CardId.DoomkingBalerdroch, 1));
                int banish = options.IndexOf(Util.GetStringId(CardId.DoomkingBalerdroch, 2));
                DebugRoute("DOOMKING OPTION preferNegate=" + doomkingPreferNegate
                    + " negateIndex=" + negate + " banishIndex=" + banish
                    + " optionCount=" + options.Count);

                int selected = -1;
                if (doomkingPreferNegate)
                {
                    selected = negate >= 0 ? negate : (options.Count > 0 ? 0 : -1);
                }
                else
                {
                    selected = banish >= 0 ? banish
                        : (options.Count > 1 ? 1 : (options.Count > 0 ? 0 : -1));
                }

                doomkingOptionPending = false;
                doomkingPreferNegate = false;
                if (selected >= 0)
                    return selected;
            }

            if (chain != null && chain.ActivateId == CardId.EctoplasmicFortification)
            {
                int search = options.IndexOf(Util.GetStringId(CardId.EctoplasmicFortification, 1));
                int boost = options.IndexOf(Util.GetStringId(CardId.EctoplasmicFortification, 2));
                if (Bot.GetMonsterCount() == 0 && search >= 0)
                    return search;
                if (boost >= 0)
                    return boost;
                if (search >= 0)
                    return search;
                if (options.Count > 0)
                    return 0;
            }
        }

        return base.OnSelectOption(options);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == Util.GetStringId(CardId.DeltaOfInvitation, 3))
        {
            return Bot.HasInDeck(CardId.EldlichTheGoldenLord)
                || Bot.HasInDeck(CardId.DoomkingBalerdroch);
        }

        if (desc == Util.GetStringId(CardId.Hublot, 3))
        {
            return selectedHublotRecover;
        }

        if (desc == Util.GetStringId(CardId.OfficiatorOfDoomSamuel, 2))
        {
            bool negate = samuelOpponentNegatePending
                && samuelNegateTarget != null
                && samuelNegateTarget.Controller == 1
                && samuelNegateTarget.Location == CardLocation.MonsterZone
                && samuelNegateTarget.IsFaceup()
                && !samuelNegateTarget.IsDisabled();
            if (!negate && Duel.Player == 0)
            {

                ClientCard ownTurnTarget = Enemy.GetMonsters()
                    .Where(c => c != null
                        && c.IsFaceup()
                        && !c.IsDisabled()
                        && IsWorthDisablingWithSamuel(c, false))
                    .OrderByDescending(c => ScoreSamuelDisableTarget(c, null))
                    .FirstOrDefault();
                samuelNegateTarget = ownTurnTarget;
                negate = ownTurnTarget != null;
            }
            DebugRoute("Samuel optional negate=" + negate
                + " target=" + (samuelNegateTarget != null
                    ? samuelNegateTarget.Id.ToString() : "0"));
            return negate;
        }

        if (desc == Util.GetStringId(CardId.Varudras, 3))
        {
            bool acceptDestroy = PlanVarudrasPostNegateDestroy();
            DebugRoute("VARUDRAS post-negate destroy=" + acceptDestroy);
            return acceptDestroy;
        }

        return base.OnSelectYesNo(desc);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            List<int> order = new List<int>();

            if (cardId == CardId.TheUndyingLegion)
            {
                if (ShouldContinueEldlichLine())
                    order.AddRange(new[] { 0, 2, 4, 1, 3, 5, 6 });
                else
                    order.AddRange(new[] { 5, 6, 0, 2, 4, 1, 3 });
            }
            else
            {
                order.AddRange(new[] { 0, 2, 4, 1, 3, 5, 6 });
            }

            foreach (int zoneId in order)
            {
                int zone = 1 << zoneId;
                if ((available & zone) != 0 && Bot.MonsterZone[zoneId] == null)
                    return zone;
            }
        }

        return base.OnSelectPlace(cardId, player, location, available);
    }
}
