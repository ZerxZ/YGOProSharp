namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    private IList<ClientCard> SelectChickenSearch(IList<ClientCard> cards, int min, int max)
    {
        // Blue ② must still have a continuous to place. Otherwise skip Blue.
        bool blueGreen = Bot.HasInDeck(CardId.GreenField)
            && !activatedCardIdList.Contains(CardId.GreenField);
        bool blueArt = Bot.HasInDeck(CardId.InnocentArt)
            && Bot.HasInDeck(CardId.MediusTheInnocent)
            && !activatedCardIdList.Contains(CardId.MediusTheInnocent)
            && CheckWhetherCanSummon();
        bool pickBlue = blueGreen || blueArt;
        List<int> order;
        // Fuwalos short line ends on Yellow placing Red Field. Do not search Blue
        // just because Green Field is still in deck (that would resume the full axis).
        if (IsFuwalosOnlyOpeningCompromise())
            return PreferCards(cards, new List<int> { CardId.ElvenotesYellow, CardId.ElvenotesWind, CardId.ElvenotesRed, CardId.ElvenotesBlue }, min, max);
        if (pickBlue)
            order = new List<int> { CardId.ElvenotesBlue, CardId.ElvenotesYellow, CardId.ElvenotesWind, CardId.ElvenotesRed };
        else
            order = new List<int> { CardId.ElvenotesYellow, CardId.ElvenotesWind, CardId.ElvenotesRed, CardId.ElvenotesBlue };
        if (!DefaultCheckWhetherBotCanSearch())
        {
            if (pickBlue)
                order = new List<int> { CardId.ElvenotesBlue, CardId.ElvenotesYellow, CardId.ElvenotesWind };
            else
                order = new List<int> { CardId.ElvenotesYellow, CardId.ElvenotesWind, CardId.ElvenotesBlue };
        }
        else if (Bot.HasInHand(CardId.ElvenotesBlue) || Bot.HasInMonstersZone(CardId.ElvenotesBlue) || activatedCardIdList.Contains(CardId.ElvenotesBlue))
            order = new List<int> { CardId.ElvenotesYellow, CardId.ElvenotesWind, CardId.ElvenotesRed, CardId.ElvenotesBlue };
        if (pickBlue && DefaultCheckWhetherBotCanSearch() && Bot.HasInSpellZone(CardId.RedField))
        {
            if (!Bot.HasInHand(CardId.ElvenotesBlue) && !Bot.HasInMonstersZone(CardId.ElvenotesBlue))
                order = new List<int> { CardId.ElvenotesBlue, CardId.ElvenotesWind, CardId.ElvenotesRed };
        }
        return PreferCards(cards, order, min, max);
    }

    private IList<ClientCard> SelectMediusOperation(IList<ClientCard> cards, int min, int max)
    {
        bool maxx = enemyResolvedEffectIdList.Contains(_CardId.MaxxC);
        bool noZone = Bot.GetMonstersInMainZone().Count >= 4;
        bool mixedPUsed = activatedCardIdList.Contains(CardId.MixedHellGod);
        if (ShouldFuwalosMediusSsChickenFromDeck())
            return PreferCards(cards, new List<int> { CardId.JailChicken, CardId.MixedHellGod, CardId.WhitePendulum }, min, max);
        if (!DefaultCheckWhetherBotCanSearch())
            return PreferCards(cards, new List<int> { CardId.JailChicken }, min, max);
        if (!mixedPUsed && (maxx || noZone))
            return PreferCards(cards, new List<int> { CardId.MixedHellGod, CardId.WhitePendulum, CardId.JailChicken }, min, max);
        if (mixedPUsed && (maxx || Bot.GetMonstersInMainZone().Count >= 5))
            return PreferCards(cards, new List<int> { CardId.WhitePendulum, CardId.JailChicken, CardId.MixedHellGod }, min, max);
        if (Bot.HasInGraveyard(CardId.JailChicken) && !mixedPUsed)
            return PreferCards(cards, new List<int> { CardId.MixedHellGod, CardId.WhitePendulum, CardId.JailChicken }, min, max);
        if (!Bot.HasInGraveyard(CardId.JailChicken) && Bot.HasInExtra(CardId.SuperLibrarian) && !noZone)
            return PreferCards(cards, new List<int> { CardId.JailChicken, CardId.MixedHellGod, CardId.WhitePendulum }, min, max);
        if (NeedPendulumScale() && !mixedPUsed)
            return PreferCards(cards, new List<int> { CardId.WhitePendulum, CardId.JailChicken, CardId.MixedHellGod }, min, max);
        return PreferCards(cards, new List<int> { CardId.JailChicken, CardId.MixedHellGod, CardId.WhitePendulum }, min, max);
    }

    private IList<ClientCard> SelectWhitePendulumSearch(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> ranked = new List<ClientCard>();
        ClientCard green = cards.FirstOrDefault(c => c != null && c.IsCode(CardId.GreenField) && c.Location == CardLocation.Grave);
        if (green != null && !Bot.HasInHand(CardId.GreenField) && !Bot.HasInSpellZone(CardId.GreenField))
            ranked.Add(green);
        ClientCard unusedRed = cards.FirstOrDefault(c => c != null && c.IsCode(CardId.ElvenotesRed) && c.Location == CardLocation.Grave && CanElvenotesRedSearch());
        ClientCard unusedYellow = cards.FirstOrDefault(c => c != null && c.IsCode(CardId.ElvenotesYellow) && c.Location == CardLocation.Grave && !activatedCardIdList.Contains(CardId.ElvenotesYellow));
        if (unusedRed != null) ranked.Add(unusedRed);
        if (unusedYellow != null) ranked.Add(unusedYellow);
        ClientCard field = cards.FirstOrDefault(c => c != null && (c.IsCode(CardId.RedField) || c.IsCode(CardId.GreenField)));
        if (field != null && !ranked.Contains(field)) ranked.Add(field);
        bool mixedPUsedThisTurn = activatedCardIdList.Contains(CardId.MixedHellGod);
        List<ClientCard> usedMixed = new List<ClientCard>();
        foreach (ClientCard card in cards)
        {
            if (card == null || !card.IsCode(CardId.MixedHellGod) || ranked.Contains(card)) continue;
            // Extra Mixed after this turn's pendulum is the spent copy; GY mill / leftover Extra is still unused.
            if (mixedPUsedThisTurn && card.Location == CardLocation.Extra)
                usedMixed.Add(card);
            else
                ranked.Add(card);
        }
        bool keepChickenForWhite7 = White7StillWantsGyChicken();
        List<ClientCard> remaining = new List<ClientCard>();
        List<ClientCard> extraMonsters = new List<ClientCard>();
        foreach (ClientCard card in cards)
        {
            if (card == null || ranked.Contains(card) || usedMixed.Contains(card)) continue;
            if (card.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz | CardType.Link))
            {
                extraMonsters.Add(card);
                continue;
            }
            if (keepChickenForWhite7 && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Grave)
                continue;
            remaining.Add(card);
        }
        if (keepChickenForWhite7)
        {
            foreach (ClientCard card in cards)
            {
                if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Grave
                    && !ranked.Contains(card))
                    ranked.Add(card);
            }
        }
        foreach (ClientCard mixed in usedMixed)
        {
            if (!ranked.Contains(mixed))
                ranked.Add(mixed);
        }
        foreach (ClientCard card in remaining)
        {
            if (!ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard extra in extraMonsters)
        {
            if (!ranked.Contains(extra))
                ranked.Add(extra);
        }
        if (ranked.Count > 0)
            ElfnoteLog("White P recycle pick " + CardStr(ranked[0])
                + " order=" + string.Join(" > ", ranked.ConvertAll(CardStr).ToArray())
                + (keepChickenForWhite7 ? " keepGyChickenForWhite7" : ""));
        return Util.CheckSelectCount(ranked, cards, min, max);
    }

    private IList<ClientCard> SelectAccelRevival(IList<ClientCard> cards, int min, int max)
    {
        if (cards.Any(c => c != null && c.IsCode(CardId.JailChicken) && c.Location == CardLocation.Grave))
            return PreferCards(cards, new List<int> { CardId.JailChicken }, min, max);
        if (cards.Any(c => c != null && c.IsCode(CardId.StardustDragon)))
            return PreferCards(cards, new List<int> { CardId.StardustDragon, CardId.AncientFishDragon, CardId.ThousandSpearDragon }, min, max);
        // Second extra pick (Stardust already on field). Do not pick Black Rose here;
        // idle wipe still uses ShouldBlackRoseWipe (floodgate / invincible exceptions unchanged).
        List<int> secondOrder = new List<int>();
        if (CanAccelSecondSynchroUseWindForSeven())
        {
            bool hasFormula = cards.Any(c => c != null && c.IsCode(CardId.FormulaAthleteLightning));
            bool hasWhite7 = White7EffectStillAvailable()
                && cards.Any(c => c != null && c.IsCode(CardId.White7));
            if (hasFormula || hasWhite7)
            {
                if (hasFormula)
                    secondOrder.Add(CardId.FormulaAthleteLightning);
                else
                    secondOrder.Add(CardId.White7);
                accel2PreferWindChicken = true;
                ElfnoteLog("Accel ② second synchro Wind ③ " + (hasFormula ? "Formula" : "White7"));
                return PreferCards(cards, secondOrder, min, max);
            }
        }
        if (CheckThousandSpearGoingFirstLine() || CheckThousandSpearGoingSecondLine())
        {
            if (SelectSynchroMaterials(9, true))
                ElfnoteLog("Accel ② second synchro 9-star mats queued");
            else
                ElfnoteLog("Accel ② second synchro 9-star no mats");
            secondOrder.Add(CardId.ThousandSpearDragon);
            secondOrder.Add(CardId.AncientFishDragon);
            return PreferCards(cards, secondOrder, min, max);
        }
        if (SelectSynchroMaterials(9, true))
            ElfnoteLog("Accel ② second synchro 9-star mats queued");
        secondOrder.Add(CardId.AncientFishDragon);
        secondOrder.Add(CardId.ThousandSpearDragon);
        secondOrder.Add(CardId.StardustDragon);
        return PreferCards(cards, secondOrder, min, max);
    }
}
