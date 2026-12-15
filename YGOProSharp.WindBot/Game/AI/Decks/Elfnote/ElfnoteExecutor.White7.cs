namespace WindBot.Game.AI.Decks;

public partial class ElfnoteExecutor
{
    public IList<ClientCard> SelectWhite7SpSummon(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> ranked = new List<ClientCard>();
        bool canEight = HasEightSynchroInExtra();
        List<int> sixStars = new List<int> { CardId.ElvenotesBlue, CardId.ElvenotesRed, CardId.ElvenotesWind, CardId.ElvenotesYellow };
        // Opponent turn: Wind → RBY swap → chicken synchro → hand RBY → MainEnd body.
        if (Duel.Player == 1)
        {
            bool centerFilled = GetCenterMonster() != null;
            // 1. GY Wind for ②
            if (IsCenterEmpty() && !activatedCardIdList.Contains(CardId.ElvenotesWind + 1)
                && (WantWindEnemyTurnSsChicken() || DeckHasRbySwapTarget()))
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(CardId.ElvenotesWind) && card.Location == CardLocation.Grave
                        && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            // 2. GY Red-Blue-Yellow that can swap (need center filled). Skip a name whose
            // face-up copy will already spend the once-per-turn ③.
            if (centerFilled)
            {
                List<int> rbyOrder = new List<int> { CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow };
                foreach (int id in rbyOrder)
                {
                    if (!GyRbyWorthWhite7Pull(id)) continue;
                    foreach (ClientCard card in cards)
                    {
                        if (card != null && card.IsCode(id) && card.Location == CardLocation.Grave && !ranked.Contains(card))
                            ranked.Add(card);
                    }
                }
            }
            // 3. GY chicken for synchro follow-up
            if (!activatedCardIdList.Contains(CardId.JailChicken + 1)
                && (canEight || White10EffectStillAvailable()))
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Grave
                        && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            // 4. Hand RBY only (not chicken, not Wind) when GY had no hit
            if (ranked.Count == 0 && centerFilled)
            {
                List<int> rbyOrder = new List<int> { CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow };
                foreach (int id in rbyOrder)
                {
                    if (!CanRbySwapNow(id, true) || HasFaceupRbyReadyToSwap(id)) continue;
                    foreach (ClientCard card in cards)
                    {
                        if (card != null && card.IsCode(id) && card.Location == CardLocation.Hand && !ranked.Contains(card))
                            ranked.Add(card);
                    }
                }
            }
            // 5. MainEnd fallback: chicken if safe for next 7+1, else highest ATK GY
            if (ranked.Count == 0 && (CurrentTiming & HintTimingMainEnd) != 0)
            {
                bool main2End = Duel.Phase == DuelPhase.Main2;
                bool pullChicken = canEight && (main2End || !EnemyHasMonsterThatBeatsChicken());
                if (pullChicken)
                {
                    foreach (ClientCard card in cards)
                    {
                        if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Grave
                            && !ranked.Contains(card))
                            ranked.Add(card);
                    }
                }
                List<ClientCard> gyBodies = cards.Where(c => c != null && c.Location == CardLocation.Grave
                    && c.HasSetcode(SetcodeElvenotes) && c.Level <= 6 && !ranked.Contains(c))
                    .OrderByDescending(c => c.Attack).ToList();
                ranked.AddRange(gyBodies);
            }
            // Never pad hand Wind / hand chicken. Spec: hand is RBY only, and only if GY missed.
            foreach (ClientCard card in cards)
            {
                if (card == null || ranked.Contains(card)) continue;
                if (card.Location != CardLocation.Grave) continue;
                if (!card.HasSetcode(SetcodeElvenotes) || card.Level > 6) continue;
                if (card.IsCode(CardId.ElvenotesWind)) continue;
                ranked.Add(card);
            }
            if (ranked.Count > 0)
                ElfnoteLog("White7 SS pick enemyTurn " + CardStr(ranked[0]));
            else
                ElfnoteLog("White7 SS pick enemyTurn empty ranked, CheckSelectCount will pad");
            return Util.CheckSelectCount(ranked, cards, min, max);
        }
        // Own turn: No leftover 8-star → SS a GY 6-star to continue ②, not a chicken that cannot 7+1.
        if (!canEight)
        {
            foreach (int id in sixStars)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(id) && card.Location == CardLocation.Grave && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            foreach (int id in sixStars)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(id) && card.Location == CardLocation.Hand && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Grave && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Location == CardLocation.Grave && card.Level <= 1 && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.IsCode(CardId.JailChicken) && card.Location == CardLocation.Hand && !ranked.Contains(card))
                ranked.Add(card);
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && card.Location == CardLocation.Hand && card.Level <= 1 && !ranked.Contains(card))
                ranked.Add(card);
        }
        if (canEight)
        {
            foreach (int id in sixStars)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(id) && card.Location == CardLocation.Grave && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            foreach (int id in sixStars)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(id) && card.Location == CardLocation.Hand && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
        }
        foreach (ClientCard card in cards)
        {
            if (card != null && !ranked.Contains(card))
                ranked.Add(card);
        }
        if (ranked.Count > 0)
            ElfnoteLog("White7 SS pick " + CardStr(ranked[0]) + " canEight=" + canEight);
        return Util.CheckSelectCount(ranked, cards, min, max);
    }

    /// <summary>
    /// Wind ② SS from deck. Own turn: if there is no tuner, always call Chicken for 6+1 White 7.
    /// Do not call a second Blue after Blue ② is already used (once per turn).
    /// If Blue is already face-up and ② is still free, that Blue will place the Continuous —
    /// call Chicken instead of a second Blue that cannot place.
    /// Yellow is for placing Red Field face-up; a copy in hand is still a trap and cannot be activated.
    /// With a tuner and Red Field already on the field, unused Red ② is the extender.
    /// Opponent turn: chicken for White 10 line → Red-Blue-Yellow that passes ③ → highest ATK.
    /// </summary>
    public IList<ClientCard> SelectWindDeckSpSummon(IList<ClientCard> cards, int min, int max)
    {
        if (Duel.Player == 1)
        {
            List<ClientCard> ranked = new List<ClientCard>();
            bool wantChicken = WantWindEnemyTurnSsChicken();
            bool w10Avail = White10EffectStillAvailable();
            bool w10Used = activatedCardIdList.Contains(CardId.White10);
            bool redSwap = CanRbySwapNow(CardId.ElvenotesRed, true);
            bool blueSwap = CanRbySwapNow(CardId.ElvenotesBlue, true);
            bool yellowSwap = CanRbySwapNow(CardId.ElvenotesYellow, true);
            if (wantChicken)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(CardId.JailChicken) && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            // 4-body Wind line stored the missing color; pull it even if ③ has no target yet.
            if (_white10.MissingWindTarget != 0)
            {
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(_white10.MissingWindTarget) && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            List<int> rbyOrder = new List<int> { CardId.ElvenotesRed, CardId.ElvenotesBlue, CardId.ElvenotesYellow };
            foreach (int id in rbyOrder)
            {
                if (!CanRbySwapNow(id, true)) continue;
                foreach (ClientCard card in cards)
                {
                    if (card != null && card.IsCode(id) && !ranked.Contains(card))
                        ranked.Add(card);
                }
            }
            // After White 10 ②, unused ③ RBY still sit as disruption even with no current target.
            if (w10Used)
            {
                foreach (int id in rbyOrder)
                {
                    if (id == CardId.ElvenotesRed && activatedCardIdList.Contains(CardId.ElvenotesRed + 3))
                        continue;
                    if (id == CardId.ElvenotesBlue && activatedCardIdList.Contains(CardId.ElvenotesBlue + 3))
                        continue;
                    if (id == CardId.ElvenotesYellow && activatedCardIdList.Contains(CardId.ElvenotesYellow + 3))
                        continue;
                    if (HasFaceupRbyReadyToSwap(id)) continue;
                    foreach (ClientCard card in cards)
                    {
                        if (card != null && card.IsCode(id) && !ranked.Contains(card))
                            ranked.Add(card);
                    }
                }
            }
            // Fallback: highest ATK among remaining Elvenotes (exclude Wind copy).
            List<ClientCard> byAtk = cards.Where(c => c != null && c.HasSetcode(SetcodeElvenotes)
                && !c.IsCode(CardId.ElvenotesWind) && !ranked.Contains(c))
                .OrderByDescending(c => c.Attack).ToList();
            ranked.AddRange(byAtk);
            foreach (ClientCard card in cards)
            {
                if (card != null && !ranked.Contains(card))
                    ranked.Add(card);
            }
            if (ranked.Count > 0)
                ElfnoteLog("Wind SS enemyTurn first=" + CardStr(ranked[0])
                    + " wantChicken=" + wantChicken
                    + " w10Avail=" + w10Avail
                    + " w10Used=" + w10Used
                    + " missingDeck=" + _white10.MissingWindTarget
                    + " redSwap=" + redSwap
                    + " blueSwap=" + blueSwap
                    + " yellowSwap=" + yellowSwap);
            return Util.CheckSelectCount(ranked, cards, min, max);
        }

        bool hasTuner = Bot.GetMonsters().Any(c => c != null && c.IsFaceup() && c.IsTuner());
        bool blue2Used = activatedCardIdList.Contains(CardId.ElvenotesBlue);
        bool blueOnFieldFor2 = !blue2Used
            && Bot.GetMonsters().Any(c => c != null && c.IsCode(CardId.ElvenotesBlue) && c.IsFaceup());
        bool red2Unused = CanElvenotesRedSearch();
        bool needYellowForRed = !Bot.HasInSpellZone(CardId.RedField)
            && (Bot.HasInDeck(CardId.RedField) || Bot.HasInHand(CardId.RedField))
            && !Bot.HasInHand(CardId.ElvenotesYellow) && !Bot.HasInMonstersZone(CardId.ElvenotesYellow);
        List<int> order;
        // After Crystal Wing, Red opening step 6: Wind ② SS Yellow to place Red Field, then Red Field
        // revives GY chicken for White 10. Do not grab a second deck chicken just because
        // there is no tuner — GY chicken is the tuner.
        if (IsFuwalosOnlyOpeningCompromise() && !hasTuner)
            order = new List<int> { CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.ElvenotesRed };
        else if (needYellowForRed && HasEightSynchroOnField() && Bot.HasInGraveyard(CardId.JailChicken))
            order = new List<int> { CardId.ElvenotesYellow, CardId.JailChicken, CardId.ElvenotesBlue, CardId.ElvenotesRed };
        else if (!hasTuner)
            order = new List<int> { CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.ElvenotesRed };
        else if (needYellowForRed)
            order = new List<int> { CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.JailChicken, CardId.ElvenotesRed };
        else if (red2Unused)
            order = new List<int> { CardId.ElvenotesRed, CardId.JailChicken, CardId.ElvenotesBlue, CardId.ElvenotesYellow };
        else if (!blue2Used && !blueOnFieldFor2)
            order = new List<int> { CardId.ElvenotesBlue, CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesRed };
        else
            order = new List<int> { CardId.JailChicken, CardId.ElvenotesYellow, CardId.ElvenotesBlue, CardId.ElvenotesRed };
        ElfnoteLog("Wind SS hasTuner=" + hasTuner + " blue2Used=" + blue2Used
            + " blueOnField=" + blueOnFieldFor2 + " red2Unused=" + red2Unused + " needYellow=" + needYellowForRed);
        return PreferCards(cards, order, min, max);
    }
}
