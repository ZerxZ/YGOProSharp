namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    private IList<ClientCard> SelectRedSearch(IList<ClientCard> cards, int min, int max)
    {
        bool chickenFirst = !Bot.HasInHand(CardId.JailChicken)
            && !enemyResolvedEffectIdList.Contains(_CardId.LockBird)
            && !Bot.HasInMonstersZone(CardId.JailChicken)
            && CheckWhetherCanSummon();
        bool needYellowForRedField = !chickenFirst
            && !activatedCardIdList.Contains(CardId.ElvenotesYellow)
            && !Bot.HasInSpellZone(CardId.RedField, true, true)
            && (Bot.HasInDeck(CardId.RedField) || Bot.HasInHand(CardId.RedField))
            && !Bot.HasInHand(CardId.ElvenotesYellow)
            && !Bot.HasInMonstersZone(CardId.ElvenotesYellow)
            && !spSummonedCardIdList.Contains(CardId.ElvenotesYellow)
            && IsCenterEmpty();
        bool wantWhiteP = RedSearchWhitePCanTriggerDraw();
        List<int> order = new List<int>();
        if (chickenFirst)
            order.Add(CardId.JailChicken);
        else if (needYellowForRedField)
            order.Add(CardId.ElvenotesYellow);
        if (wantWhiteP)
            order.Add(CardId.WhitePendulum);
        order.Add(CardId.ElvenotesWind);
        order.Add(CardId.ElvenotesBlue);
        order.Add(CardId.ElvenotesYellow);
        if (CountOwnedWhitePendulum() < 2 && !order.Contains(CardId.WhitePendulum))
            order.Add(CardId.WhitePendulum);
        if (!chickenFirst)
            order.Add(CardId.JailChicken);
        if (needYellowForRedField)
            ElfnoteLog("Red search: Yellow to SS and place Red Field");
        if (wantWhiteP)
            ElfnoteLog("Red search: White P can trigger draw");
        bool inWhiteP = false;
        bool inWind = false;
        bool inBlue = false;
        if (cards != null)
        {
            foreach (ClientCard card in cards)
            {
                if (card == null) continue;
                if (card.IsCode(CardId.WhitePendulum)) inWhiteP = true;
                if (card.IsCode(CardId.ElvenotesWind)) inWind = true;
                if (card.IsCode(CardId.ElvenotesBlue)) inBlue = true;
            }
        }
        IList<ClientCard> redPick = PreferCards(cards, order, min, max);
        string pickStr = (redPick != null && redPick.Count > 0) ? CardStr(redPick[0]) : "none";
        ElfnoteLog("Red search pick=" + pickStr
            + " inWhiteP=" + inWhiteP + " inWind=" + inWind + " inBlue=" + inBlue);
        return redPick;
    }

    private IList<ClientCard> SelectBluePlacement(IList<ClientCard> cards, int min, int max)
    {
        if (!DefaultCheckWhetherBotCanSearch())
            return PreferCards(cards, new List<int> { CardId.GreenField, CardId.InnocentArt }, min, max);
        bool greenInDeck = cards.Any(c => c != null && c.IsCode(CardId.GreenField));
        bool artInDeck = cards.Any(c => c != null && c.IsCode(CardId.InnocentArt));
        bool needGreen = greenInDeck && !Bot.HasInSpellZone(CardId.GreenField) && !Bot.HasInHand(CardId.GreenField);
        bool needArt = artInDeck && !Bot.HasInHand(CardId.MediusTheInnocent) && !needGreen;
        ElfnoteLog("Blue place needGreen=" + needGreen + " needArt=" + needArt);
        if (needGreen)
            return PreferCards(cards, new List<int> { CardId.GreenField, CardId.InnocentArt }, min, max);
        if (needArt)
            return PreferCards(cards, new List<int> { CardId.InnocentArt, CardId.GreenField }, min, max);
        if (greenInDeck)
            return PreferCards(cards, new List<int> { CardId.GreenField, CardId.InnocentArt }, min, max);
        return PreferCards(cards, new List<int> { CardId.InnocentArt, CardId.GreenField }, min, max);
    }

    private IList<ClientCard> SelectYellowBounce(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> ranked = new List<ClientCard>();
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Controller == 1 && CanYellowBounceToHand(card)
                && !IsAlreadyMarkedNegate(card) && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card == null || ranked.Contains(card)) continue;
            if (IsAlreadyMarkedNegate(card)) continue;
            if (card.IsCode(CardId.RedField, CardId.GreenField) && card.Controller == 0) continue;
            if (CanYellowBounceToHand(card))
                ranked.Add(card);
        }
        if (ranked.Count > 0)
            ElfnoteLog("Yellow bounce " + CardStr(ranked[0]));
        if (ranked.Count == 0)
            return new List<ClientCard>();
        return Util.CheckSelectCount(ranked, cards, min, max);
    }
}
