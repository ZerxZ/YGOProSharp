namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (AI.HaveSelectedCards())
            return null;

        if (hint == HintMsg.SynchroMaterial || hint == HintMsg.SYNCHRO)
        {
            IList<ClientCard> accelMats = SelectAccel2WindChickenMaterials(cards, min, max);
            if (accelMats != null)
                return accelMats;
            return base.OnSelectCard(cards, min, max, hint, cancelable);
        }

        ClientCard activating = Duel.GetCurrentChainCard();
        ChainInfo solving = Duel.GetCurrentSolvingChainInfo();

        if (hint == HintMsg.Tribute || hint == HintMsg.Release)
            return SelectElfnoteTributes(cards, min, max);

        if (activating != null)
        {
            IList<ClientCard> costPick = SelectForActivatingCard(activating, cards, min, max, hint);
            if (costPick != null) return costPick;
        }

        if (solving != null)
        {
            IList<ClientCard> solvePick = SelectForSolvingCard(solving, cards, min, max, hint);
            if (solvePick != null) return solvePick;
        }

        if (hint == HintMsg.Disable || hint == HintMsg.Target || hint == HintMsg.Destroy || hint == HintMsg.Remove)
        {
            List<ClientCard> problems = GetProblematicEnemyCardList(true, false, 0);
            List<ClientCard> picked = new List<ClientCard>();
            foreach (ClientCard card in problems)
            {
                if (cards.Contains(card) && !currentNegateCardList.Contains(card) && !currentDestroyCardList.Contains(card))
                    picked.Add(card);
            }
            foreach (ClientCard card in cards)
            {
                if (card != null && card.Controller == 1 && !picked.Contains(card)
                    && !currentNegateCardList.Contains(card) && !currentDestroyCardList.Contains(card))
                    picked.Add(card);
            }
            if (picked.Count > 0)
                return Util.CheckSelectCount(picked, cards, min, max);
        }

        if ((hint == HintMsg.Discard || hint == HintMsg.ToGrave)
            && cards != null && cards.Count > 0
            && cards.All(c => c != null && c.Controller == 0 && c.Location == CardLocation.Hand))
        {
            ElfnoteLog("hand discard/overflow by priority min=" + min + " max=" + max);
            return SelectHandDiscard(cards, min, max);
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    public override IList<ClientCard> OnSelectTribute(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        IList<ClientCard> picked = SelectElfnoteTributes(cards, min, max);
        if (picked != null)
            return picked;
        return base.OnSelectTribute(cards, min, max, hint, cancelable);
    }

    public override IList<ClientCard> OnSelectSynchroMaterial(IList<ClientCard> cards,
        IList<ClientCard> mandatoryCards, int sum, int min, int max)
    {
        IList<ClientCard> accelMats = SelectAccel2WindChickenMaterials(cards, min, max);
        if (accelMats != null)
            return accelMats;
        return null;
    }

    public IList<ClientCard> SelectForActivatingCard(ClientCard activating, IList<ClientCard> cards, int min, int max, int hint)
    {
        if (activating.IsCode(CardId.BaronneDeFleur) && (hint == HintMsg.Destroy || hint == HintMsg.Target))
        {
            var result = SelectBaronneTarget(cards, min, max);
            if (result != null) return result;
        }

        if (activating.IsCode(_CardId.EffectVeiler) && (hint == HintMsg.Disable || hint == HintMsg.Target))
        {
            var result = SelectVeilerTarget(activating, cards, min, max);
            if (result != null) return result;
        }

        if (activating.IsCode(CardId.ElvenotesWind) && hint == HintMsg.ToGrave)
            return SelectWindCost(activating, cards, min, max, hint);

        if (activating.IsCode(CardId.GreenField, CardId.RedField) && hint == HintMsg.ToGrave)
            return SelectFieldSpellCost(activating, cards, min, max, hint);

        if (activating.IsCode(CardId.RedField) && (hint == HintMsg.SpSummon || hint == HintMsg.Target))
            return SelectRedFieldRevival(cards, min, max);

        if (activating.IsCode(CardId.ThousandSpearDragon) && hint == HintMsg.Discard)
        {
            List<int> order = new List<int> { _CardId.MulcharmyFuwalos, _CardId.MulcharmyPurulia, CardId.ElvenotesBlue, CardId.GreatRighteousThief };
            return PreferCards(cards, order, min, max);
        }

        if (activating.IsCode(CardId.AncientFishDragon) && hint == HintMsg.Discard)
            return SelectHandDiscard(cards, min, max);

        if (activating.IsCode(CardId.AncientFishDragon) && (hint == HintMsg.Destroy || hint == HintMsg.Target))
        {
            var result = SelectAncientFishTargets(cards, min, max);
            if (result != null) return result;
        }

        if (activating.IsCode(CardId.ThousandSpearDragon) && hint == HintMsg.Remove)
        {
            return SelectThousandSpearBanish(cards, min, max);
        }

        if (activating.IsCode(CardId.JailChicken) && hint == HintMsg.Target)
        {
            ClientCard center = cards.FirstOrDefault(c => c != null && c.Sequence == 2 && c.Controller == 0);
            if (center != null)
                return Util.CheckSelectCount(new List<ClientCard> { center }, cards, min, max);
        }

        if (activating.IsCode(CardId.MediusTheInnocent) && hint == HintMsg.ToDeck)
            return SelectMediusToDeck(cards, min, max);

        if (activating.IsCode(CardId.White7) && hint == HintMsg.SpSummon)
            return SelectWhite7SpSummon(cards, min, max);

        if (activating.Controller == 0 && activating.IsCode(CardId.PSYFramelordOmega)
            && activating.Location == CardLocation.Grave && hint == HintMsg.ToDeck)
            return SelectOmegaGyToDeck(cards, min, max);

        return null;
    }

    public IList<ClientCard> SelectForSolvingCard(ChainInfo solving, IList<ClientCard> cards, int min, int max, int hint)
    {
        if (solving.IsActivateCode(CardId.ElvenotesRed) && hint == HintMsg.AddToHand)
            return SelectRedSearch(cards, min, max);

        if (solving.IsActivateCode(CardId.ElvenotesRed) && hint == HintMsg.ReturnToHand)
            return SelectRedBounceTarget(cards, min, max);

        if (solving.IsActivateCode(CardId.ElvenotesBlue) && hint == HintMsg.ToField)
            return SelectBluePlacement(cards, min, max);

        if (solving.IsActivateCode(CardId.ElvenotesYellow) && hint == HintMsg.ToField)
            return PreferCards(cards, new List<int> { CardId.RedField }, min, max);

        if (solving.IsActivateCode(CardId.ElvenotesYellow) && hint == HintMsg.ReturnToHand)
            return SelectYellowBounce(cards, min, max);

        if (solving.IsActivateCode(CardId.JailChicken) && hint == HintMsg.SpSummon)
        {
            List<int> synchroOrder = new List<int> { CardId.White10 };
            if (chickenDodgeSynchroThisChain && chickenDodgeSynchroCardId == CardId.White7)
                synchroOrder = new List<int> { CardId.White7, CardId.White10 };
            else if (chickenDodgeSynchroThisChain)
                synchroOrder = new List<int> { CardId.White10, CardId.White7 };
            IList<ClientCard> synchroPick = PreferCards(cards, synchroOrder, min, max);
            if (synchroPick != null && synchroPick.Count > 0)
                ElfnoteLog("Chicken synchro pick " + CardStr(synchroPick[0]));
            return synchroPick;
        }

        if (solving.IsActivateCode(CardId.JailChicken) && hint == HintMsg.AddToHand)
            return SelectChickenSearch(cards, min, max);

        if (solving.IsActivateCode(CardId.MediusTheInnocent) && hint == HintMsg.ToDeck)
            return SelectMediusToDeck(cards, min, max);

        if (solving.IsActivateCode(CardId.MediusTheInnocent) && hint == HintMsg.OperateCard)
            return SelectMediusOperation(cards, min, max);

        if (solving.IsActivateCode(CardId.JailGodGate) && hint == HintMsg.ToGrave)
            return SelectJailGateMill(cards, min, max);

        if (solving.IsActivateCode(CardId.JailGodGate) && hint == HintMsg.AddToHand)
        {
            bool hasMedius = Bot.HasInHand(CardId.MediusTheInnocent) || Bot.HasInMonstersZone(CardId.MediusTheInnocent);
            ElfnoteLog("Jail Gate search hasHandMedius=" + Bot.HasInHand(CardId.MediusTheInnocent)
                + " hasFieldMedius=" + Bot.HasInMonstersZone(CardId.MediusTheInnocent)
                + " pick=" + (hasMedius ? "Mixed" : "Medius"));
            if (!hasMedius && cards.Any(c => c != null && c.IsCode(CardId.MediusTheInnocent)))
                return PreferCards(cards, new List<int> { CardId.MediusTheInnocent, CardId.MixedHellGod }, min, max);
            return PreferCards(cards, new List<int> { CardId.MixedHellGod, CardId.MediusTheInnocent }, min, max);
        }

        if (solving.IsActivateCode(CardId.GreenField) && hint == HintMsg.SpSummon)
        {
            List<int> order;
            if (ShouldFuwalosGreenFieldSummonRed())
                order = new List<int> { CardId.ElvenotesRed, CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.ElvenotesWind };
            else if (WantGreenFieldSummonWind())
                order = new List<int> { CardId.ElvenotesWind, CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.ElvenotesRed };
            else if (CountFaceupChickenOnField() == 0)
                order = new List<int> { CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.ElvenotesRed };
            else
                order = new List<int> { CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.ElvenotesRed, CardId.JailChicken };
            IList<ClientCard> picked = PreferCards(cards, order, min, max);
            if (picked != null && picked.Count > 0)
                ElfnoteLog("Green Field SS " + CardStr(picked[0]));
            return picked;
        }

        if (solving.IsActivateCode(CardId.ElvenotesWind) && hint == HintMsg.SpSummon)
        {
            IList<ClientCard> picked = SelectWindDeckSpSummon(cards, min, max);
            if (picked != null && picked.Count > 0)
                ElfnoteLog("Wind SS " + CardStr(picked[0]));
            return picked;
        }

        if (solving.IsActivateCode(CardId.White7) && hint == HintMsg.SpSummon)
            return SelectWhite7SpSummon(cards, min, max);

        if (solving.IsActivateCode(CardId.White10) && hint == HintMsg.SpSummon)
            return SelectWhite10SpSummon(cards, min, max);

        if (solving.ActivatePlayer == 0 && solving.IsActivateCode(CardId.PSYFramelordOmega)
            && hint == HintMsg.ToDeck)
            return SelectOmegaGyToDeck(cards, min, max);

        if (solving.IsActivateCode(CardId.WhitePendulum) && hint == HintMsg.Discard)
        {
            List<int> order = new List<int> { _CardId.MulcharmyFuwalos, _CardId.MulcharmyPurulia, CardId.ElvenotesBlue, CardId.ElvenotesRed };
            return PreferCards(cards, order, min, max);
        }

        if (solving.IsActivateCode(CardId.WhitePendulum) && hint == HintMsg.AddToHand)
            return SelectWhitePendulumSearch(cards, min, max);

        if (solving.IsActivateCode(CardId.InnocentArt) && hint == HintMsg.AddToHand)
            return PreferCards(cards, new List<int> { CardId.MediusTheInnocent }, min, max);

        if (solving.IsActivateCode(CardId.AccelSynchroStardust) && hint == HintMsg.SpSummon)
            return SelectAccelRevival(cards, min, max);

        if (solving.IsActivateCode(CardId.ThousandSpearDragon) && (hint == HintMsg.Remove || hint == HintMsg.ReturnToHand))
            return SelectThousandSpearBanish(cards, min, max);

        if (solving.IsActivateCode(CardId.MixedHellGod) && hint == HintMsg.SpSummon)
        {
            ClientCard gyChicken = cards.FirstOrDefault(c => c != null && c.IsCode(CardId.JailChicken) && c.Location == CardLocation.Grave);
            if (gyChicken != null)
            {
                ElfnoteLog("Mixed SS GY chicken");
                return Util.CheckSelectCount(new List<ClientCard> { gyChicken }, cards, min, max);
            }
            ElfnoteLog("Mixed SS no GY chicken, PreferCards");
            return PreferCards(cards, new List<int> { CardId.JailChicken }, min, max);
        }

        if (solving.IsActivateCode(CardId.MixedHellGod) && hint == HintMsg.AddToHand)
            return SelectMixedHellGodSearch(cards, min, max);

        if (solving.IsActivateCode(CardId.RedField) && hint == HintMsg.Disable)
        {
            List<ClientCard> picked = GetRedFieldDisableOrder(cards);
            if (picked.Count > 0)
            {
                currentNegateCardList.Add(picked[0]);
                ElfnoteLog("Red Field disable " + CardStr(picked[0]));
                return Util.CheckSelectCount(picked, cards, min, max);
            }
        }

        return null;
    }

    public IList<ClientCard> SelectThousandSpearBanish(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> ranked = new List<ClientCard>();
        List<ClientCard> dangerGy = GetDangerousCardinEnemyGrave(false);
        List<ClientCard> problems = GetProblematicEnemyCardList(false, false, 0);
        foreach (ClientCard card in dangerGy)
        {
            if (cards.Contains(card) && !ranked.Contains(card) && !currentNegateCardList.Contains(card) && !currentDestroyCardList.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in problems)
        {
            if (cards.Contains(card) && !ranked.Contains(card) && !currentNegateCardList.Contains(card) && !currentDestroyCardList.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Controller == 1 && !ranked.Contains(card))
                ranked.Add(card);
        }
        return Util.CheckSelectCount(ranked, cards, min, max);
    }

    public bool NeedPendulumScale()
    {
        bool left = Bot.SpellZone[0] != null && Bot.SpellZone[0].HasType(CardType.Pendulum);
        bool right = Bot.SpellZone[4] != null && Bot.SpellZone[4].HasType(CardType.Pendulum);
        return !left || !right;
    }
}
