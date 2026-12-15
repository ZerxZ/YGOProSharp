namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool Step_LinkSummon_HeartsCrypter()
    {
        if ((Bot.HasInMonstersZone(CardId.MalissQ_WhiteBinder) && Bot.HasInMonstersZone(CardId.MalissQ_RedRansom) &&
            Bot.HasInMonstersZone(CardId.Apollousa) && Bot.GetMonsterCount() < 5)) return false;
        var cand = Bot.GetMonsters()
                      .Where(c => c != null && c.IsFaceup() && c.HasType(CardType.Effect))
                      .ToList();
        if (cand.Count < 3) return false;

        var avoid = new HashSet<int> { CardId.CyberseWicckid, CardId.Apollousa, CardId.AlliedCodeTalkerIgnister, CardId.AccesscodeTalker, CardId.FirewallDragon, CardId.TranscodeTalker };

        var ordered = cand
            .OrderBy(m => avoid.Contains(m.Id) ? 2 : 0)
            .ThenBy(m => m.HasType(CardType.Link) ? 1 : 0)
            .ThenBy(m => m.Attack)
            .ToList();

        List<ClientCard> mats = ordered.Take(3).ToList();
        if (!mats.Any(IsMaliss))
        {
            var maliss = ordered.FirstOrDefault(IsMaliss);
            if (maliss == null) return false;
            mats[2] = maliss;
        }

        if (Util.GetBotAvailZonesFromExtraDeck(mats) == 0) return false;
        AI.SelectMaterials(mats);
        return true;
    }

    private bool HC_Quick_ReturnBanished_AndBanishField()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (ActivateDescription != Util.GetStringId(CardId.MalissQ_HeartsCrypter, 0)) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (CheckWhetherNegated()) return false;

        RefreshNoChainWindows();

        var banishedMaliss = GetBanishedMaliss();
        if (banishedMaliss.Count == 0) return false;
        bool haveReturn = banishedMaliss.Count > 0;

        bool mustNow = GetProblematicEnemyCardList(
                    canBeTarget: true,
                    selfType: CardType.Monster | CardType.Spell | CardType.Trap
               ).Count > 0;

        if (Duel.Player == 0)
        {
            if (!haveReturn && !mustNow) return false;
        }
        else
        {
            if (!mustNow && !IsPreferredRemovalTiming()) return false;
        }

        if (!haveReturn) return false;
        var ret = PickBanishedMalissForHC(banishedMaliss);
        if (ret == null) return false;

        var fieldTargets = GetProblematicEnemyCardList(true, selfType: CardType.Monster | CardType.Spell | CardType.Trap);
        if (fieldTargets.Count == 0)
        {
            var any = GetBestEnemyCard(false, true);
            if (any != null) fieldTargets.Add(any);
        }
        if (fieldTargets.Count == 0) return false;

        AI.SelectCard(ret);
        AI.SelectNextCard(fieldTargets);
        ConsumePreferredWindow();
        return DontSelfNG();
    }

    private List<ClientCard> GetBanishedMaliss()
    {
        return Bot.Banished.GetMatchingCards(c =>
            c != null && c.IsFaceup() && c.HasSetcode(0x1bf)).ToList();
    }

    private ClientCard PickBanishedMalissForHC(List<ClientCard> cand)
    {
        cand = cand
                    .Where(c => !c.IsCode(CardId.MalissQ_WhiteBinder) && !c.IsCode(CardId.MalissQ_RedRansom))
                    .ToList();
        if (cand.Count == 0) return null;

        return cand.OrderByDescending(ScoreForBanishedMaliss).First();
    }

    private bool HC_OnBanished_SpecialSummon()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Location != CardLocation.Removed) return false;

        if (GetMMZCount() >= 5)
        {
            return false;
        }

        if (Bot.LifePoints <= 900)
        {
            return false;
        }

        AI.SelectYesNo(true);
        ssHCThisTurn = true;
        return true;
    }

    private bool HasMalissLinkFaceup()
    {
        return Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.HasSetcode(0x1bf) && c.HasType(CardType.Link));
    }

    private bool CanReachAlliedNow()
    {
        var mats = PickLinkMatsMinCount(
            targetLink: 5,
            isEligible: m => m.HasType(CardType.Effect),
            minCount: 3,
            maxCount: 5,
            avoidIds: new[] { CardId.Apollousa, CardId.FirewallDragon, CardId.AccesscodeTalker }
        );
        return mats.Count > 0;
    }

    private bool Flow3_Link_Allied()
    {
        if (!(Bot.HasInMonstersZoneOrInGraveyard(CardId.MalissQ_RedRansom) && Bot.HasInMonstersZoneOrInGraveyard(CardId.MalissQ_WhiteBinder))) return false;
        var mats = PickLinkMatsMinCount(
            targetLink: 5,
            isEligible: m => m.HasType(CardType.Effect),
            minCount: 3,
            maxCount: 5,
            avoidIds: new[] { CardId.Apollousa, CardId.FirewallDragon, CardId.AccesscodeTalker }
        );
        if (mats.Count == 0)
        {
            return false;
        }

        AI.SelectMaterials(mats);
        Allied_End = true;
        return true;
    }

    private bool Emer_Allied()
    {
        if (!enemyActivateLancea) return false;
        if (!(Bot.HasInMonstersZone(CardId.TranscodeTalker) && Bot.HasInMonstersZone(CardId.SplashMage))) return false;
        var mats = PickLinkMatsMinCount(
            targetLink: 5,
            isEligible: m => m.HasType(CardType.Effect),
            minCount: 3,
            maxCount: 3
        );
        if (mats.Count == 0)
        {
            return false;
        }

        AI.SelectMaterials(mats);
        Allied_End = true;
        return true;
    }

    private bool Emer_Allied2()
    {
        var myMonsters = Bot.GetMonsters().Where(m => m != null).ToList();
        if (myMonsters.Count != 3) return false;

        var link3List = myMonsters
            .Where(m => m.HasType(CardType.Link) && m.LinkCount == 3)
            .ToList();

        if (link3List.Count != 1) return false;

        bool haveKeyInGY =
            Bot.HasInGraveyard(CardId.MalissQ_RedRansom) ||
            Bot.HasInGraveyard(CardId.MalissQ_WhiteBinder) ||
            Bot.HasInGraveyard(CardId.TranscodeTalker);

        if (!haveKeyInGY) return false;

        var mats = PickLinkMatsMinCount(
            targetLink: 5,
            isEligible: m => m.HasType(CardType.Effect),
            minCount: 3,
            maxCount: 3
        );
        if (mats.Count == 0)
        {
            return false;
        }

        AI.SelectMaterials(mats);
        Allied_End = true;
        return true;
    }
}
