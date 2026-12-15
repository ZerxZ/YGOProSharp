namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private ClientCard FindGWC06TargetByOrder(params int[] ids)
    {
        foreach (var id in ids)
        {
            var gy = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(id));
            if (gy != null) return gy;

            var ban = Bot.Banished.GetFirstMatchingCard(c => c != null && c.IsCode(id) && c.IsFaceup());
            if (ban != null) return ban;
        }
        return null;
    }

    private int PickGWC06CostCandidateId()
    {
        if (Bot.HasInMonstersZone(CardId.MalissQ_WhiteBinder) && !ssWBThisTurn)
            return CardId.MalissQ_WhiteBinder;
        if (Bot.HasInMonstersZone(CardId.MalissQ_RedRansom) && !ssRRThisTurn)
            return CardId.MalissQ_RedRansom;

        int card = PickTB11CostCandidateId();
        if (card != 0) return card;

        return 0;
    }

    private ClientCard PickGWC06TargetExtend()
    {
        if (Duel.Turn > 2)
        {
            return FindGWC06TargetByOrder(
                CardId.MalissQ_HeartsCrypter,
                CardId.MalissQ_RedRansom,
                CardId.MalissQ_WhiteBinder
            );
        }
        else
        {
            return FindGWC06TargetByOrder(
                CardId.MalissQ_WhiteBinder,
                CardId.MalissQ_RedRansom,
                CardId.MalissQ_HeartsCrypter,
                CardId.MalissP_WhiteRabbit,
                CardId.MalissP_Dormouse,
                CardId.MalissP_ChessyCat,
                CardId.MalissP_MarchHare
            );
        }
    }

    private bool GWC06_MyTurn_Extend()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Duel.Player == 0 &&
            GetMMZCount() >= 4 &&
            Bot.HasInMonstersZone(CardId.FirewallDragon) &&
            (Bot.HasInMonstersZoneOrInGraveyard(CardId.MalissQ_RedRansom) ||
            Bot.HasInMonstersZoneOrInGraveyard(CardId.MalissQ_WhiteBinder) ||
            Bot.HasInMonstersZoneOrInGraveyard(CardId.MalissQ_HeartsCrypter))) return false;
        if (Duel.Player != 0) return false;
        if (!(Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2)) return false;
        if (CheckSpellWillBeNegate()) return false;
        if (GetMMZCount() >= 5) return false;
        if (!Bot.HasInMonstersZone(CardId.MalissQ_WhiteBinder) && !(Bot.HasInMonstersZone(CardId.MalissQ_RedRansom) && Bot.GetMonsterCount() == 1)) return false;
        var target = PickGWC06TargetExtend();
        if (target == null) return false;
        if (gwc06SetThisTurn)
        {
            int costId = PickGWC06CostCandidateId();
            if (costId == 0) return false;
            AI.SelectCard(costId);
            AI.SelectNextCard(target);
            return DontSelfNG();
        }
        AI.SelectCard(target);
        return DontSelfNG();
    }

    private bool GWC06_OppTurn_ReviveWB_HC()
    {
        if (Duel.Player != 1) return false;
        if (!Bot.HasInSpellZone(CardId.MalissC_GWC06)) return false;
        if (CheckSpellWillBeNegate()) return false;
        if (GetMMZCount() >= 5) return false;

        var target = FindGWC06TargetByOrder(
            CardId.MalissQ_WhiteBinder,
            CardId.MalissQ_HeartsCrypter
        );
        if (target == null) return false;

        if (gwc06SetThisTurn)
        {
            int costId = PickGWC06CostCandidateId();
            if (costId == 0) return false;
            AI.SelectCard(costId);
            AI.SelectNextCard(target);
            return DontSelfNG();
        }

        AI.SelectCard(target);
        return DontSelfNG();
    }

    private int PickMTP07CostCandidateId()
    {
        return PickTB11CostCandidateId();
    }

    private ClientCard PickMTP07EnemyRemovalTarget()
    {
        var list = GetProblematicEnemyCardList(canBeTarget: true, ignoreSpells: false, selfType: CardType.Trap);
        if (list.Count > 0) return list[0];

        var m = GetBestEnemyMonster(onlyFaceup: false, canBeTarget: true);
        if (m != null) return m;

        var s = GetBestEnemySpell(onlyFaceup: false, canBeTarget: true);
        if (s != null) return s;

        return Enemy.GetMonsters().FirstOrDefault(c => c != null)
            ?? Enemy.GetSpells().FirstOrDefault(c => c != null);
    }

    private bool MTP07_ForMH()
    {
        if (!(Bot.GetMonsterCount() == 1 && Bot.HasInMonstersZone(CardId.MalissP_WhiteRabbit))) return false;
        if (CheckSpellWillBeNegate()) return false;
        if (CheckWhetherNegated()) return false;

        int searchId = PickMTP07SearchId();
        if (searchId == 0) return false;

        if (mtp07SetThisTurn)
        {
            int costId = PickMTP07CostCandidateId();
            if (costId == 0) return false;
            AI.SelectCard(costId);
        }
        AI.SelectNextCard(searchId);
        return DontSelfNG();
    }

    private bool MTP07_OppTurn_RemoveEnemyOnly()
    {
        if (Duel.Player != 1) return false;
        if (!HasMalissLinkFaceup()) return false;
        if (CheckSpellWillBeNegate()) return false;
        if (CheckWhetherNegated()) return false;
        var urgent = GetProblematicEnemyCardList(canBeTarget: true, ignoreSpells: false, selfType: CardType.Trap);
        if (urgent.Count == 0 && !IsPreferredRemovalTiming()) return false;
        bool preBattle = Duel.Phase == DuelPhase.Main1 && Enemy.GetMonsterCount() > 0;
        if (urgent.Count == 0 && !(IsPreferredRemovalTiming() || preBattle)) return false;
        int searchId = PickMTP07SearchId();
        if (searchId == 0) return false;
        ClientCard target = null;
        if (urgent.Count > 0)
        {
            target = urgent[0];
        }
        else if (preBattle)
        {
            target = Enemy.MonsterZone
                .Where(c => c != null && c.IsFaceup())
                .OrderByDescending(c => c.Attack)
                .FirstOrDefault();
        }
        else
        {
            target = PickMTP07EnemyRemovalTarget();
        }
        if (target == null) return false;
        if (mtp07SetThisTurn)
        {
            int costId = PickMTP07CostCandidateId();
            if (costId == 0) return false;
            AI.SelectCard(costId);
            AI.SelectNextCard(searchId);
            AI.SelectNextCard(target);
            ConsumePreferredWindow();
            return DontSelfNG();
        }
        AI.SelectCard(searchId);
        AI.SelectNextCard(target);
        ConsumePreferredWindow();
        return DontSelfNG();
    }
}
