namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    private bool AlreadySSFromBanishThisTurn(ClientCard c)
    {
        if (c == null) return false;
        if (c.Controller != 0) return false;

        if (c.IsCode(CardId.MalissP_Dormouse)) return ssDormouse;
        if (c.IsCode(CardId.MalissP_WhiteRabbit)) return ssWhiteRabbit;
        if (c.IsCode(CardId.MalissP_ChessyCat)) return ssChessyCat;

        if (c.IsCode(CardId.MalissQ_RedRansom)) return ssRRThisTurn;
        if (c.IsCode(CardId.MalissQ_HeartsCrypter)) return ssHCThisTurn;
        if (c.IsCode(CardId.MalissQ_WhiteBinder)) return ssWBThisTurn;

        return false;
    }

    private bool ShouldSkipBanishing(ClientCard c)
    {
        if (c == null) return true;
        if (c.Controller != 0) return false;
        if (AlreadySSFromBanishThisTurn(c)) return true;
        if (c.IsCode(CardId.MalissP_MarchHare) && ActiveMarchHare) return true;
        return false;
    }

    private bool DescIs(int cardId, params int[] idx)
    {
        if (ActivateDescription == -1) return true;
        foreach (var i in idx)
            if (ActivateDescription == Util.GetStringId(cardId, i)) return true;
        return false;
    }

    private ClientCard PickMirrorCostCandidate()
    {
        int[] handPref = {
                            CardId.MalissP_WhiteRabbit,
                            CardId.MalissP_ChessyCat,
                            CardId.MalissP_Dormouse,
                            CardId.MalissP_MarchHare
                        };
        foreach (var id in handPref)
        {
            var h = Bot.Hand.GetFirstMatchingCard(c => c != null && c.IsCode(id));
            if (h != null) return h;
        }

        var fieldP = Bot.GetMonsters()
            .Where(c => c != null && c.HasSetcode(0x1bf) && !c.HasType(CardType.Link))
            .OrderBy(c => c.Attack).FirstOrDefault();
        if (fieldP != null) return fieldP;

        int[] avoid = {
                            CardId.MalissQ_HeartsCrypter, CardId.MalissQ_WhiteBinder, CardId.MalissQ_RedRansom
                        };
        var weakLink = Bot.GetMonsters()
            .Where(c => c != null && c.HasSetcode(0x1bf) && c.HasType(CardType.Link) && !avoid.Contains(c.Id))
            .OrderBy(c => c.Attack).FirstOrDefault();
        return weakLink;
    }

    private int[] Mirror_SearchOrderForType(bool isTrap, bool isMon)
    {
        if (isTrap)
            return new[] { CardId.MalissC_GWC06, CardId.MalissC_MTP07 };
        if (isMon)
        {
            if (!Bot.HasInHand(CardId.MalissP_WhiteRabbit) && NSDorMouse)
            {
                return new[] { CardId.MalissP_WhiteRabbit, CardId.MalissP_MarchHare, CardId.MalissP_Dormouse, CardId.MalissP_ChessyCat };
            }
            else
            {
                return new[] { CardId.MalissP_MarchHare, CardId.MalissP_Dormouse, CardId.MalissP_WhiteRabbit, CardId.MalissP_ChessyCat };
            }
        }
        return new[] { CardId.MalissP_MarchHare, CardId.MalissP_Dormouse, CardId.MalissP_WhiteRabbit, CardId.MalissP_ChessyCat };
    }

    private ClientCard PickMirrorGYTargetForSearch()
    {
        if (NSDorMouse && !ssRRThisTurn)
        {
            var rr = Bot.Graveyard.GetFirstMatchingCard(
                c => c != null && c.IsCode(CardId.MalissQ_RedRansom));

            if (rr != null)
                return rr;
        }
        int[] monPref = { CardId.MalissP_MarchHare, CardId.MalissP_Dormouse, CardId.MalissP_WhiteRabbit, CardId.MalissP_ChessyCat };
        foreach (var id in monPref)
        {
            var m = Bot.Graveyard.GetFirstMatchingCard(c => c != null && c.IsCode(id));
            if (m != null && Bot.HasInDeck(id)) return m;
        }
        return null;
    }

    private int PickMTP07SearchId()
    {
        if (Bot.HasInDeck(CardId.MalissP_MarchHare))
            return CardId.MalissP_MarchHare;

        int[] pawnPref = {
                            CardId.MalissP_Dormouse,
                            CardId.MalissP_WhiteRabbit,
                            CardId.MalissP_ChessyCat
                        };
        foreach (var id in pawnPref)
            if (Bot.HasInDeck(id)) return id;

        return 0;
    }
}
