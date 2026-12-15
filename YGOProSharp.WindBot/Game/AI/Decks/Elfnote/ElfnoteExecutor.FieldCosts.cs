namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    private IList<ClientCard> SelectWindCost(ClientCard activating, IList<ClientCard> cards, int min, int max, int hint)
    {
        ClientCard dodge = GetWindDodgeTarget();
        ClientCard cost = GetWindCostCard(activating);
        string candStr = "";
        if (cards != null)
        {
            foreach (ClientCard card in cards)
            {
                if (card == null) continue;
                if (candStr.Length > 0) candStr += ",";
                candStr += CardStr(card);
            }
        }
        ClientCard matched = null;
        ClientCard want = dodge != null ? dodge : cost;
        if (want != null && cards != null)
        {
            foreach (ClientCard card in cards)
            {
                if (SameFieldCard(card, want))
                {
                    matched = card;
                    break;
                }
            }
            if (matched == null && dodge != null)
            {
                foreach (ClientCard card in cards)
                {
                    if (card == null || card.Controller != 0) continue;
                    if (card.Location != CardLocation.MonsterZone) continue;
                    if (!card.IsCode(dodge.Id)) continue;
                    matched = card;
                    break;
                }
            }
        }
        bool containsCost = cost != null && cards != null && cards.Contains(cost);
        ElfnoteLog("Wind cost hint=" + hint
            + " dodge=" + CardStr(dodge)
            + " getCost=" + CardStr(cost)
            + " contains=" + containsCost
            + " pick=" + CardStr(matched)
            + " candidates=" + candStr);
        if (matched != null)
            return Util.CheckSelectCount(new List<ClientCard> { matched }, cards, min, max);
        if (dodge != null)
        {
            ElfnoteLog("Wind cost dodge not in candidates, cancel if possible");
            if (min == 0)
                return new List<ClientCard>();
            return null;
        }
        List<ClientCard> fallback = cards.Where(c => c != null && !IsPendulumZoneCard(c)
            && c.HasSetcode(SetcodeElvenotes) && !c.HasType(CardType.Synchro)
            && !c.IsCode(CardId.JailChicken, CardId.RedField)
            && !CheckWhetherBotWillBeBanished(c)
            && !(c.IsFacedown() && (c.Location == CardLocation.SpellZone || c.Location == CardLocation.MonsterZone)))
            .ToList();
        ClientCard green = fallback.FirstOrDefault(c => c.IsCode(CardId.GreenField));
        if (green != null)
            return Util.CheckSelectCount(new List<ClientCard> { green }, cards, min, max);
        if (fallback.Count > 0)
            return Util.CheckSelectCount(fallback, cards, min, max);
        ElfnoteLog("Wind cost: no legal card in candidates, cancel if possible");
        if (min == 0)
            return new List<ClientCard>();
        return null;
    }

    private IList<ClientCard> SelectFieldSpellCost(ClientCard activating, IList<ClientCard> cards, int min, int max, int hint)
    {
        string candStr = "";
        if (cards != null)
        {
            foreach (ClientCard card in cards)
            {
                if (card == null) continue;
                if (candStr.Length > 0) candStr += ",";
                candStr += CardStr(card);
            }
        }
        if (activating.IsCode(CardId.GreenField) && ShouldFuwalosGreenFieldSummonRed() && !IsCenterEmpty())
        {
            ClientCard centerRed = GetCenterMonster();
            if (centerRed != null && cards.Contains(centerRed) && centerRed.IsCode(CardId.ElvenotesBlue)
                && IsGreenFieldAcceptableCost(centerRed, CardAttribute.Fire))
            {
                ElfnoteLog("Green Field cost Fuwalos center Blue " + CardStr(centerRed)
                    + " hint=" + hint + " min=" + min + " max=" + max + " candidates=" + candStr);
                return Util.CheckSelectCount(new List<ClientCard> { centerRed }, cards, min, max);
            }
        }
        if (activating.IsCode(CardId.GreenField) && WantGreenFieldSummonWind() && !IsCenterEmpty())
        {
            ClientCard center = GetCenterMonster();
            // Spec: send used Blue / used Red fodder so Wind can enter z2. Do not dump Yellow that just placed Red Field.
            if (center != null && cards.Contains(center) && CanGreenFieldSendCenterForWind(center))
            {
                ElfnoteLog("Green Field cost center " + CardStr(center)
                    + " hint=" + hint + " min=" + min + " max=" + max + " candidates=" + candStr);
                return Util.CheckSelectCount(new List<ClientCard> { center }, cards, min, max);
            }
        }
        bool canWhite7 = activating.IsCode(CardId.RedField) && Bot.HasInGraveyard(CardId.White7);
        bool canWhite10 = activating.IsCode(CardId.RedField) && Bot.HasInGraveyard(CardId.White10);
        bool preferSpear = Duel.Player == 1 && Bot.HasInMonstersZone(CardId.ThousandSpearDragon) && EnemyHasWorthNegate();
        bool forNegate = activating.IsCode(CardId.RedField) && Duel.Player == 1 && EnemyHasWorthNegate();
        CardAttribute avoidAttr = 0;
        if (activating.IsCode(CardId.GreenField))
        {
            if (WantGreenFieldSummonWind())
                avoidAttr = CardAttribute.Wind;
            else if (Bot.HasInDeck(CardId.JailChicken))
                avoidAttr = CardAttribute.Fire;
        }
        if (activating.IsCode(CardId.GreenField))
        {
            ClientCard greenCost = GetGreenFieldCostMonster(avoidAttr);
            ElfnoteLog("Green Field cost activatePick=" + CardStr(greenCost)
                + " hint=" + hint + " min=" + min + " max=" + max
                + " avoidAttr=" + avoidAttr + " candidates=" + candStr);
            if (greenCost != null && cards.Contains(greenCost))
            {
                ElfnoteLog("Green Field cost " + CardStr(greenCost));
                return Util.CheckSelectCount(new List<ClientCard> { greenCost }, cards, min, max);
            }
            ClientCard legal = null;
            foreach (ClientCard card in cards)
            {
                if (IsGreenFieldAcceptableCost(card, avoidAttr))
                {
                    legal = card;
                    break;
                }
            }
            if (legal != null)
            {
                ElfnoteLog("Green Field cost fallback legal " + CardStr(legal));
                return Util.CheckSelectCount(new List<ClientCard> { legal }, cards, min, max);
            }
            ElfnoteLog("Green Field cost no legal candidate, skip synchro pad");
            if (min == 0)
                return new List<ClientCard>();
            List<ClientCard> nonEnd = new List<ClientCard>();
            foreach (ClientCard card in cards)
            {
                if (card != null && !IsGreenFieldEndBoardCost(card))
                    nonEnd.Add(card);
            }
            if (nonEnd.Count > 0)
                return Util.CheckSelectCount(nonEnd, cards, min, max);
            return Util.CheckSelectCount(cards, cards, min, max);
        }
        ClientCard cost = GetRedFieldCostMonster(canWhite7, canWhite10, preferSpear, forNegate, avoidAttr);
        if (cost == null || !cards.Contains(cost))
            cost = GetRedFieldCostMonster(canWhite7, canWhite10, preferSpear, forNegate, 0);
        if (cost != null && cards.Contains(cost))
        {
            ElfnoteLog("Red Field cost " + CardStr(cost));
            return Util.CheckSelectCount(new List<ClientCard> { cost }, cards, min, max);
        }
        List<int> order = new List<int> { CardId.MediusTheInnocent, _CardId.MulcharmyFuwalos, _CardId.MulcharmyPurulia, CardId.GreatRighteousThief, CardId.ElvenotesWind, CardId.ElvenotesBlue, CardId.ElvenotesYellow };
        return PreferCards(cards, order, min, max);
    }

    private IList<ClientCard> SelectRedFieldRevival(IList<ClientCard> cards, int min, int max)
    {
        bool chickenOnField = Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.JailChicken) && c.IsFaceup());
        if (Duel.Player == 1)
        {
            // White 10 then White 7. Yellow ② cannot place another Red Field while this
            // effect is resolving; do not rank it above Wind / Red / Blue.
            List<int> order = new List<int> { CardId.White10, CardId.White7 };
            if (!chickenOnField)
                order.Add(CardId.JailChicken);
            order.Add(CardId.ElvenotesWind);
            order.Add(CardId.ElvenotesRed);
            order.Add(CardId.ElvenotesBlue);
            order.Add(CardId.ElvenotesYellow);
            if (chickenOnField)
                order.Add(CardId.JailChicken);
            IList<ClientCard> enemyPick = PreferCards(cards, order, min, max);
            if (enemyPick != null && enemyPick.Count > 0)
                ElfnoteLog("Red Field GY SS enemyTurn " + CardStr(enemyPick[0])
                    + " chickenOnField=" + chickenOnField);
            return enemyPick;
        }
        bool canEight = Bot.HasInExtra(CardId.CrystalWing) || Bot.HasInExtra(CardId.AccelSynchroStardust);
        bool gyWhite7 = cards.Any(c => c != null && c.IsCode(CardId.White7) && c.Location == CardLocation.Grave);
        bool hasSixSelect = Bot.GetMonsters().Any(c => c != null && IsElvenotesSixStar(c) && c.IsFaceup());
        bool preferWhite7Select = ShouldPreferRedFieldGyWhite7();
        ElfnoteLog("Red Field GY SS select hasSix=" + hasSixSelect
            + " chickenOnField=" + chickenOnField
            + " chickenEnables=" + RedFieldChickenEnablesSynchro()
            + " preferWhite7=" + preferWhite7Select
            + " center=" + CardStr(GetCenterMonster()));
        // Empty field / no synchro from chicken: SS White 7, then White 7 ② SS other Elvenotes.
        // Tuner already on field: SS White 7 for 7+1 instead of a second chicken.
        if (gyWhite7 && preferWhite7Select)
        {
            ElfnoteLog("Red Field GY SS White7 chickenOnField=" + chickenOnField + " canEight=" + canEight
                + " chickenEnables=" + RedFieldChickenEnablesSynchro());
            List<int> white7First = new List<int> { CardId.White7, CardId.White10, CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesBlue };
            return PreferCards(cards, white7First, min, max);
        }
        List<int> selfOrder = new List<int> { CardId.JailChicken, CardId.White10, CardId.White7, CardId.ElvenotesYellow, CardId.ElvenotesBlue };
        return PreferCards(cards, selfOrder, min, max);
    }
}
