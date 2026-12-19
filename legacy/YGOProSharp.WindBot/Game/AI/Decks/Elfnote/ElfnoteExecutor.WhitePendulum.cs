namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public IList<ClientCard> PreferCards(IList<ClientCard> cards, IList<int> idOrder, int min, int max)
    {
        List<ClientCard> selected = new List<ClientCard>();
        foreach (int id in idOrder)
        {
            foreach (ClientCard card in cards)
            {
                if (card != null && card.IsCode(id) && !selected.Contains(card))
                {
                    selected.Add(card);
                    if (selected.Count >= max) return Util.CheckSelectCount(selected, cards, min, max);
                }
            }
        }
        // SelectUnselect finish (min=0): keep preferred matches only; do not pad with leftovers.
        if (min == 0)
        {
            if (selected.Count == 0)
                return new List<ClientCard>();
            return Util.CheckSelectCount(selected, cards, min, max);
        }
        foreach (ClientCard card in cards)
        {
            if (!selected.Contains(card))
            {
                selected.Add(card);
                if (selected.Count >= max) break;
            }
        }
        return Util.CheckSelectCount(selected, cards, min, max);
    }

    public bool HasUsableOneStar()
    {
        return Bot.HasInHand(CardId.JailChicken) || Bot.HasInMonstersZone(CardId.JailChicken)
            || Bot.HasInGraveyard(CardId.JailChicken);
    }

    public bool AlreadyHasWhitePendulum()
    {
        return Bot.HasInHand(CardId.WhitePendulum) || Bot.HasInSpellZone(CardId.WhitePendulum);
    }

    /// <summary>
    /// Red ② may search White P only when the draw can fire after placing it, from an
    /// imminent 0x1d8/0x1ce SS that does not depend on this search. Do not use
    /// CanTriggerWhitePendulumThisTurn (that predicts Green Field / Wind ②).
    /// </summary>
    public bool RedSearchWhitePCanTriggerDraw()
    {
        if (!DefaultCheckWhetherBotCanDraw()) return false;
        if (!NeedPendulumScale()) return false;
        if (AlreadyHasWhitePendulum()) return false;

        bool skipHandSs = CheckShouldNoMoreSpSummon(CardLocation.Hand) && CheckHasStopBoard();
        bool skipWhite10 = CheckShouldNoMoreSpSummon(CardLocation.Deck) && CheckHasStopBoard();

        if (White10OnFieldSecondEffectReady() && !skipWhite10)
            return true;
        if (HasChickenAndLevel6OnField() && Bot.HasInExtra(CardId.White7))
            return true;
        bool white7Ready = Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.White7)
            && c.IsFaceup() && !c.IsDisabled())
            && !activatedCardIdList.Contains(CardId.White7)
            && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2);
        if (white7Ready)
        {
            bool hasPull = Bot.Hand.Any(c => c != null && c.HasSetcode(SetcodeElvenotes) && c.Level <= 6)
                || Bot.Graveyard.Any(c => c != null && c.HasSetcode(SetcodeElvenotes) && c.Level <= 6);
            if (hasPull) return true;
        }
        if (!skipHandSs && IsCenterEmpty())
        {
            if (ChickenGySearchWillAddHandSixStar()) return true;
            if (HandHasSixStarWaitingToSs()) return true;
        }
        return false;
    }

    public int CountOwnedWhitePendulum()
    {
        int count = 0;
        foreach (ClientCard card in Bot.Hand)
        {
            if (card != null && card.IsCode(CardId.WhitePendulum))
                count++;
        }
        foreach (ClientCard card in Bot.GetSpells())
        {
            if (card != null && card.IsCode(CardId.WhitePendulum))
                count++;
        }
        return count;
    }

    public bool CanTriggerWhitePendulumThisTurn()
    {
        if (!DefaultCheckWhetherBotCanDraw()) return false;
        if (activatedCardIdList.Contains(CardId.WhitePendulum)) return false;
        if (!NeedPendulumScale() && !Bot.HasInSpellZone(CardId.WhitePendulum) && !Bot.HasInHand(CardId.WhitePendulum))
            return false;

        if (WantGreenFieldSummonWind() && !CheckShouldNoMoreSpSummon(CardLocation.Deck))
        {
            bool haveGreen = Bot.HasInSpellZone(CardId.GreenField) || Bot.HasInHand(CardId.GreenField);
            bool canPlaceGreen = Bot.HasInDeck(CardId.GreenField)
                && (Bot.HasInHand(CardId.ElvenotesBlue) || Bot.HasInMonstersZone(CardId.ElvenotesBlue)
                    || Bot.HasInDeck(CardId.ElvenotesBlue));
            if (haveGreen || canPlaceGreen) return true;
        }
        if (Bot.HasInMonstersZone(CardId.ElvenotesWind) && Bot.HasInDeck(CardId.ElvenotesYellow)
            && !CheckShouldNoMoreSpSummon(CardLocation.Deck))
            return true;
        if (Bot.HasInMonstersZone(CardId.White7))
        {
            if (Bot.HasInHand(CardId.JailChicken) || Bot.HasInGraveyard(CardId.JailChicken))
                return true;
            if (Bot.Hand.Any(c => c != null && c.HasSetcode(SetcodeElvenotes) && c.Level <= 6))
                return true;
            if (Bot.Graveyard.Any(c => c != null && c.HasSetcode(SetcodeElvenotes) && c.Level <= 6))
                return true;
        }
        if (Bot.HasInSpellZone(CardId.RedField, true, true)
            && Bot.Graveyard.Any(c => c != null && (c.HasSetcode(SetcodeElvenotes) || c.IsCode(CardId.JailChicken))))
            return true;
        return false;
    }
}
