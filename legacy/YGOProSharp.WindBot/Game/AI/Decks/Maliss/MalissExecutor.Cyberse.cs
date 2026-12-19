namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool RR_SS_FromBanished()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Id != CardId.MalissQ_RedRansom) return false;
        if (Card.Location != CardLocation.Removed) return false;
        if (GetMMZCount() >= 5) return false;
        if (Bot.LifePoints <= 900)
        {
            return false;
        }

        int pickId = 0;

        int[] pawnOrder = {
                                    CardId.MalissP_ChessyCat,
                                    CardId.MalissP_MarchHare,
                                    CardId.MalissP_WhiteRabbit,
                                    CardId.MalissP_Dormouse
                           };

        foreach (var id in pawnOrder)
        {
            if (Bot.HasInDeck(id) && PawnSelfSS_AvailableId(id))
            {
                pickId = id;
                break;
            }
        }

        bool canBanish = (pickId != 0);
        AI.SelectYesNo(canBanish);
        if (canBanish)
        {
            AI.SelectCard(pickId);
        }
        _rrSelfSSPlacing = true;
        ssRRThisTurn = true;
        return true;
    }

    private bool Wicckid_SearchTuner()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (!Bot.HasInDeck(CardId.BackupIgnister)) return false;
        var cost = PickGYCyberseForWicckidCost_Safe();
        if (cost == null)
        {
            return false;
        }

        AI.SelectCard(cost);
        AI.SelectNextCard(CardId.BackupIgnister);
        avoidLinkedZones = false;
        return true;
    }

    private bool LinkDecoder_ReviveFromGY()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Location != CardLocation.Grave) { return false; }
        if (Allied_End) { return false; }
        return true;
    }

    private bool Transcode_ReviveLink3OrLower()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;

        var prefer = Bot.Graveyard.GetFirstMatchingCard(c => c.IsCode(CardId.CyberseWicckid))
                  ?? Bot.Graveyard.GetFirstMatchingCard(c => c.IsCode(CardId.SplashMage))
                  ?? Bot.Graveyard.GetFirstMatchingCard(c => c.IsCode(CardId.MalissQ_RedRansom))
                  ?? Bot.Graveyard.GetFirstMatchingCard(c => c.IsCode(CardId.MalissQ_WhiteBinder))
                  ?? Bot.Graveyard
                        .GetMatchingCards(c => c.IsMonster() && c.HasType(CardType.Link) && c.LinkCount <= 3 && !c.IsCode(CardId.TranscodeTalker))
                        .OrderByDescending(c => c.Attack).FirstOrDefault();

        if (prefer == null) return false;
        AI.SelectCard(prefer);
        avoidLinkedZones = false;
        return true;
    }

    private bool Allied_NegateBanish()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (CheckWhetherNegated(true) || !CheckLastChainShouldNegated()) return false;
        var allied = Bot.MonsterZone.GetFirstMatchingCard(m => m != null && m.IsCode(CardId.AlliedCodeTalkerIgnister));
        if (allied == null || allied.IsDisabled()) return false;
        bool haveAnyLink = Bot.GetMonsters().Any(m => m != null && m.HasType(CardType.Link) && !m.IsCode(CardId.AlliedCodeTalkerIgnister));
        if (!haveAnyLink) return false;

        var cheapLinks = new List<int> {
                                            CardId.CyberseWicckid,
                                            CardId.MalissQ_WhiteBinder,
                                            CardId.TranscodeTalker,
                                            CardId.MalissQ_RedRansom
                                        };
        AI.SelectCard(cheapLinks.ToArray());
        return true;
    }

    private ClientCard GetWicckid()
    {
        return Bot.MonsterZone.GetFirstMatchingFaceupCard(c => c != null && c.IsCode(CardId.CyberseWicckid));
    }

    private int GetLinkedMaskFor(ClientCard link)
    {
        if (link == null || !link.IsFaceup() || !link.HasType(CardType.Link)) return 0;
        return link.GetLinkedZones() & 0x1F;
    }

    private bool PawnSelfSS_AvailableId(int id)
    {
        if (id == CardId.MalissP_Dormouse) return !ssDormouse;
        if (id == CardId.MalissP_WhiteRabbit) return !ssWhiteRabbit;
        if (id == CardId.MalissP_ChessyCat) return !ssChessyCat;
        if (id == CardId.MalissP_MarchHare) return !ActiveMarchHare;
        return false;
    }

    private bool QueenSelfSS_AvailableId(int id)
    {
        if (id == CardId.MalissQ_HeartsCrypter) return !ssHCThisTurn;
        if (id == CardId.MalissQ_WhiteBinder) return !ssWBThisTurn;
        if (id == CardId.MalissQ_RedRansom) return !ssRRThisTurn;
        return false;
    }

    private bool Dormouse_Banish_Anytime()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        if (Card.Id != CardId.MalissP_Dormouse) return false;
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (enemyActivateLancea) return false;
        if (!HasFreeMMZ()) return false;

        int pick = 0;

        if (Bot.HasInDeck(CardId.MalissP_WhiteRabbit) && PawnSelfSS_AvailableId(CardId.MalissP_WhiteRabbit))
            pick = CardId.MalissP_WhiteRabbit;
        else if (Bot.HasInDeck(CardId.MalissP_ChessyCat) && PawnSelfSS_AvailableId(CardId.MalissP_ChessyCat))
            pick = CardId.MalissP_ChessyCat;

        if (pick == 0) return false;

        AI.SelectCard(pick);
        return true;
    }

    private bool IsCyberse(ClientCard c) => c != null && c.HasType(CardType.Monster) && c.HasRace(CardRace.Cyberse);
    private bool RR_HOPT_Spent_ThisTurn() => ssRRThisTurn;

    private bool RR_CanStillSS_ThisTurn()
    {
        if (RR_HOPT_Spent_ThisTurn()) return false;
        return true;
    }

    private int Score_WicckidCost(ClientCard c)
    {
        if (c == null) return int.MinValue;
        if (c.IsCode(CardId.MalissQ_RedRansom) && RR_HOPT_Spent_ThisTurn()) return -999;
        if (c.IsCode(CardId.MalissQ_RedRansom) && RR_CanStillSS_ThisTurn()) return 1000;

        if (c.IsCode(CardId.Linguriboh) || c.IsCode(CardId.SALAMANGREAT_ALMIRAJ)) return 120;

        if (c.IsCode(CardId.MalissP_Dormouse) && ssDormouse) return 90;
        if (c.IsCode(CardId.MalissP_WhiteRabbit) && ssWhiteRabbit) return 70;
        if (c.IsCode(CardId.MalissP_ChessyCat) && ssChessyCat) return 60;
        if (c.IsCode(CardId.MalissP_MarchHare) && ssMarchHare) return 60;

        if (c.IsCode(CardId.BackupIgnister)) return 20;
        if (c.IsCode(CardId.WizardIgnister)) return 20;
        return 30;
    }

    private ClientCard PickGYCyberseForWicckidCost_Safe()
    {
        var gy = (Bot.Graveyard ?? new List<ClientCard>())
                 .Where(IsCyberse)
                 .ToList();
        if (gy.Count == 0) return null;

        ClientCard best = null;
        int bestScore = int.MinValue;
        foreach (var c in gy)
        {
            int sc = Score_WicckidCost(c);
            if (sc > bestScore) { best = c; bestScore = sc; }
        }
        return best;
    }

    private bool BlockAccesscodeOnT1()
    {
        bool blocked = (Duel.Player == 0 && Duel.Turn == 1);
        return blocked;
    }

    private bool Allied_OnSummonTrigger()
    {
        if (DefaultCheckWhetherCardIdIsNegated(Card.Id)) return false;
        var me = Bot.MonsterZone.GetFirstMatchingCard(m => m != null && m.IsCode(CardId.AlliedCodeTalkerIgnister));
        if (me == null) return false;

        bool has2300 = Bot.Graveyard.Any(c => c != null && c.IsMonster() && c.HasRace(CardRace.Cyberse) && c.Attack == 2300);
        if (!has2300) return false;

        var prefer = new List<int> {
                                        CardId.MalissQ_RedRansom,
                                        CardId.MalissQ_WhiteBinder,
                                        CardId.TranscodeTalker
                                    };
        AI.SelectCard(prefer.ToArray());
        return true;
    }

    private bool ShouldSummonTranscode()
    {
        bool haveSplashGY = Bot.HasInGraveyard(CardId.SplashMage);
        bool haveRR = Bot.HasInMonstersZone(CardId.MalissQ_RedRansom);
        bool haveL1 = Bot.HasInMonstersZone(CardId.LinkDecoder) || Bot.HasInGraveyard(CardId.LinkDecoder);

        return haveSplashGY && (haveRR || haveL1);
    }
}
