namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool WB_OnSummon_BanishGY()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;

        const int MAX_PICKS = 3;
        var picks = new List<ClientCard>();

        if (Duel.Player == 0)
        {
            int freeMMZ = Math.Max(0, 5 - GetMMZCount());
            int myPawnCount = Bot.Graveyard
                                 .GetMatchingCards(g => IsMalissPawn(g))
                                 .Count;
            bool canUseOwnPawn = myPawnCount > 1;

            if (!ActiveMarchHare && canUseOwnPawn)
            {
                var mh = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissP_MarchHare));
                if (mh != null) picks.Add(mh);
            }

            if (freeMMZ > 0 && !ssRRThisTurn && !Allied_End)
            {
                var rr = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissQ_RedRansom));
                if (rr != null && !picks.Contains(rr) && !ShouldSkipBanishing(rr))
                { picks.Add(rr); freeMMZ--; }
            }

            if (freeMMZ > 0 && !ssHCThisTurn && !Allied_End)
            {
                var hc = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissQ_HeartsCrypter));
                if (hc != null && !picks.Contains(hc) && !ShouldSkipBanishing(hc))
                { picks.Add(hc); freeMMZ--; }
            }

            if (freeMMZ > 0 && !ssWhiteRabbit && !Allied_End && canUseOwnPawn)
            {
                var wr = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissP_WhiteRabbit));
                if (wr != null && !picks.Contains(wr) && !ShouldSkipBanishing(wr))
                { picks.Add(wr); freeMMZ--; }
            }

            if (freeMMZ > 0 && !ssDormouse && !Allied_End && canUseOwnPawn)
            {
                var dm = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissP_Dormouse));
                if (dm != null && !picks.Contains(dm) && !ShouldSkipBanishing(dm))
                { picks.Add(dm); freeMMZ--; }
            }

            if (freeMMZ > 0 && !ssChessyCat && !Allied_End && canUseOwnPawn)
            {
                var cc = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissP_ChessyCat));
                if (cc != null && !picks.Contains(cc) && !ShouldSkipBanishing(cc))
                { picks.Add(cc); freeMMZ--; }
            }

            if (freeMMZ >= 0 && canUseOwnPawn)
            {
                var target = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissP_ChessyCat) || g.IsCode(CardId.MalissP_Dormouse));
                picks.Add(target);
            }

            picks = picks.Where(c => c != null).Distinct().Take(MAX_PICKS).ToList();

            var threats = PickEnemyGYThreats(MAX_PICKS - picks.Count);
            foreach (var t in threats)
            {
                if (picks.Count >= MAX_PICKS) break;
                if (!picks.Contains(t)) picks.Add(t);
            }
        }
        else
        {
            int freeMMZ = Math.Max(0, 5 - GetMMZCount());

            if (!Bot.HasInSpellZone(CardId.MalissC_MTP07) && freeMMZ > 0 && !ssWhiteRabbit)
            {
                var wr = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissP_WhiteRabbit));
                if (wr != null) { picks.Add(wr); freeMMZ--; }
            }

            if (picks.Count > 0 && !Bot.HasInHand(CardId.MalissP_MarchHare) && !ActiveMarchHare)
            {
                var mh = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissP_MarchHare));
                if (mh != null) picks.Add(mh);
            }

            if (freeMMZ > 0 && !ssRRThisTurn)
            {
                var rr = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissQ_RedRansom));
                if (rr != null && !picks.Contains(rr) && !ShouldSkipBanishing(rr))
                { picks.Add(rr); freeMMZ--; }
            }

            if (freeMMZ > 0 && !ssHCThisTurn)
            {
                var hc = Bot.Graveyard.GetFirstMatchingCard(g => g.IsCode(CardId.MalissQ_HeartsCrypter));
                if (hc != null && !picks.Contains(hc) && !ShouldSkipBanishing(hc))
                { picks.Add(hc); freeMMZ--; }
            }

            var threats = PickEnemyGYThreats(MAX_PICKS - picks.Count);
            foreach (var t in threats)
            {
                if (picks.Count >= MAX_PICKS) break;
                if (!picks.Contains(t)) picks.Add(t);
            }
        }

        if (picks.Count == 0) return false;

        if (picks.Count > MAX_PICKS) picks = picks.Take(MAX_PICKS).ToList();
        if (picks.Count < MAX_PICKS)
        {
            var more = PickEnemyGYThreats(MAX_PICKS - picks.Count);
            foreach (var t in more)
                if (!picks.Contains(t)) picks.Add(t);
        }
        AI.SelectCard(picks);
        return true;
    }

    private bool IsMalissPawn(ClientCard c)
    {
        return c != null && (
            c.IsCode(CardId.MalissP_ChessyCat) ||
            c.IsCode(CardId.MalissP_WhiteRabbit) ||
            c.IsCode(CardId.MalissP_Dormouse) ||
            c.IsCode(CardId.MalissP_MarchHare)
        );
    }

    private List<ClientCard> PickEnemyGYThreats(int need)
    {
        var result = new List<ClientCard>();
        if (need <= 0) return result;

        var danger = GetDangerousCardinEnemyGrave(false);
        foreach (var c in danger)
        {
            if (result.Count >= need) break;
            if (!result.Contains(c)) result.Add(c);
        }

        if (result.Count < need)
        {
            for (int i = Enemy.Graveyard.Count - 1; i >= 0 && result.Count < need; i--)
            {
                var c = Enemy.Graveyard[i];
                if (c == null) continue;
                if (!result.Contains(c)) result.Add(c);
            }
        }

        if (result.Count < need)
        {
            foreach (var c in Enemy.Graveyard)
            {
                if (result.Count >= need) break;
                if (!result.Contains(c)) result.Add(c);
            }
        }

        return result;
    }

    private bool WB_OnBanished_SelfSS()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Location != CardLocation.Removed) return false;
        if (GetMMZCount() >= 5) return false;
        if (Bot.LifePoints <= 900)
        {
            return false;
        }
        AI.SelectYesNo(true);
        ssWBThisTurn = true;
        return true;
    }

    private int PickMalissTrapForWB()
    {
        if (Bot.HasInDeck(CardId.MalissC_GWC06) || Bot.HasInGraveyard(CardId.MalissC_GWC06))
            return CardId.MalissC_GWC06;

        if (Bot.HasInDeck(CardId.MalissC_MTP07) || Bot.HasInGraveyard(CardId.MalissC_MTP07))
            return CardId.MalissC_MTP07;

        return 0;
    }

    private bool WB_SetMalissTrap()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (ActivateDescription != Util.GetStringId(CardId.MalissQ_WhiteBinder, 1)) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;

        SelectSafeSTZoneAwayFromImperm();
        return true;
    }
}
