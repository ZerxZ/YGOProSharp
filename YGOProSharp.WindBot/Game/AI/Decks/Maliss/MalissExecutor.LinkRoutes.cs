namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool Step_SplashToRR()
    {
        if (_didSplashToRR) return false;
        if (Bot.HasInMonstersZone(CardId.LinkDecoder)) return false;

        if (!Bot.HasInExtra(CardId.MalissQ_RedRansom)) return false;

        var mats = PickLinkMatsMinCount(
            targetLink: 2,
            isEligible: m => m.HasType(CardType.Effect),
            minCount: 2,
            maxCount: 2,
            avoidIds: new[] { CardId.CyberseWicckid }
        );
        if (mats.Count == 0)
        {
            return false;
        }

        AI.SelectMaterials(mats);

        _didSplashToRR = true;
        return true;
    }

    private bool Step_SplashToWB()
    {
        if (_didSplashToRR) return false;

        if (!Bot.HasInExtra(CardId.MalissQ_WhiteBinder)) return false;

        var mats = PickLinkMatsMinCount(
            targetLink: 2,
            isEligible: m => m.HasType(CardType.Effect),
            minCount: 2,
            maxCount: 2,
            avoidIds: new[] { CardId.CyberseWicckid }
        );
        if (mats.Count == 0)
        {
            return false;
        }

        AI.SelectMaterials(mats);

        _didSplashToRR = true;
        return true;
    }

    private bool Step_RRtoWicckid()
    {
        if (enemyActivateLancea) return false;
        if (blockWicckid) return true;
        if (!_didSplashToRR || _didRRtoWicckid) return false;
        if (!Bot.HasInExtra(CardId.CyberseWicckid)) return false;

        var rr = Bot.MonsterZone.GetFirstMatchingCard(m => m != null && m.IsCode(CardId.MalissQ_RedRansom));
        if (rr == null) return false;
        var emzOccupant = Bot.GetMonsters().FirstOrDefault(m => m != null && m != rr && IsInEMZ(m));
        var buddy = emzOccupant ?? Bot.MonsterZone.FirstOrDefault(m => m != null && m != rr);
        if (buddy == null) return false;
        bool emzWillBeFree = HasFreeEMZ() || IsInEMZ(rr) || IsInEMZ(buddy);
        if (!emzWillBeFree) return false;
        AI.SelectCard(CardId.CyberseWicckid);
        AI.SelectMaterials(new List<ClientCard> { rr, buddy });
        _preferWicckidArrows = true;
        _didRRtoWicckid = true;
        return true;
    }

    private bool Step2N_RRtoWicckid()
    {
        if (enemyActivateLancea) return false;
        if (blockWicckid) return false;
        var rr = Bot.MonsterZone.GetFirstMatchingCard(m => m != null && m.IsCode(CardId.MalissQ_RedRansom));
        if (rr == null) return false;
        var emzOccupant = Bot.GetMonsters().FirstOrDefault(m => m != null && m != rr && IsInEMZ(m));
        var buddy = emzOccupant ?? Bot.MonsterZone.FirstOrDefault(m => m != null && m != rr);
        if (buddy == null) return false;
        bool emzWillBeFree = HasFreeEMZ() || IsInEMZ(rr) || IsInEMZ(buddy);
        if (!emzWillBeFree) return false;
        AI.SelectCard(CardId.CyberseWicckid);
        AI.SelectMaterials(new List<ClientCard> { rr, buddy });
        _preferWicckidArrows = true;
        _didRRtoWicckid = true;
        return true;
    }

    private bool Step_SummonLinkDecoderToWicckid()
    {
        if (!_didRRtoWicckid || _didSummonToWicckidArrow) return false;

        var wic = GetWicckid();
        if (wic == null) return false;

        var material = Bot.GetMonsters().FirstOrDefault(m => m != null && m != wic
            && m.IsFaceup() && m.HasRace(CardRace.Cyberse) && m.Level <= 4
            && !m.HasType(CardType.Link | CardType.Xyz)
            && Enumerable.Range(0, 5).Any(seq => (GetLinkedMaskFor(wic) & (1 << seq)) != 0
                && (Bot.MonsterZone[seq] == null || Bot.MonsterZone[seq] == m)));
        if (material == null) return false;

        AI.SelectMaterials(new List<ClientCard> { material });
        _preferWicckidArrows = true;
        avoidLinkedZones = false;

        return true;
    }

    private bool Step1_SSLinkDecoder()
    {
        if ((Bot.HasInMonstersZone(CardId.MalissP_Dormouse) ||
            Bot.HasInMonstersZone(CardId.MalissP_WhiteRabbit) ||
            Bot.HasInMonstersZone(CardId.MalissP_ChessyCat) ||
            Bot.HasInMonstersZone(CardId.BackupIgnister)) && Bot.GetMonsterCount() == 1 && Bot.HasInHand(CardId.MalissP_MarchHare))
        {
            return true;
        }
        return false;
    }

    private bool IsMalissMonster(ClientCard c) => c != null && c.IsMonster() && c.HasSetcode(0x1bf);

    private bool CanMakeLinkNWithFlexibleTwo(ClientCard a, ClientCard b, int target)
    {
        int a1 = 1, aL = (a != null && a.HasType(CardType.Link)) ? Math.Max(1, a.LinkCount) : 1;
        int b1 = 1, bL = (b != null && b.HasType(CardType.Link)) ? Math.Max(1, b.LinkCount) : 1;
        return (a1 + b1 == target) || (a1 + bL == target) || (aL + b1 == target) || (aL + bL == target);
    }

    private bool Step_WicckidPlusOneToWB()
    {
        const int WB_LINK = 3;
        if (!Bot.HasInExtra(CardId.MalissQ_WhiteBinder)) return false;

        var wic = GetWicckid();
        if (wic != null)
        {
            var partners = Bot.GetMonsters()
                .Where(m => m != null && m.IsFaceup() && m != wic && m.HasType(CardType.Effect))
                .ToList();

            Func<ClientCard, bool> okPair = p => (IsMalissMonster(p) || IsMalissMonster(wic)) && CanMakeLinkNWithFlexibleTwo(wic, p, WB_LINK);

            var p2 = partners.FirstOrDefault(p => !p.IsCode(CardId.MalissQ_RedRansom) && okPair(p))
                                                  ?? partners.FirstOrDefault(p => p.IsCode(CardId.MalissQ_RedRansom) && okPair(p));

            if (p2 != null)
            {
                AI.SelectMaterials(new List<ClientCard> { wic, p2 });
                //EnsureFinishPlanAfterWB();
                return true;
            }
        }

        var mats = PickLinkMatsMinCount(
                                            targetLink: WB_LINK,
                                            isEligible: m => m.HasType(CardType.Effect),
                                            minCount: 2,
                                            maxCount: 3,
                                            avoidIds: new[] { CardId.Apollousa, CardId.FirewallDragon, CardId.AlliedCodeTalkerIgnister },
                                            requireMaliss: true
                                        );
        if (mats.Count == 0) return false;

        AI.SelectMaterials(mats);
        //EnsureFinishPlanAfterWB();
        return true;
    }
}
