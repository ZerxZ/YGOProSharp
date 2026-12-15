namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private IList<ClientCard> SelectVision(IList<ClientCard> cards, int min, int max, int hint)
    {
        if (IsRadiantResolutionEffect(CardId.RadiantTyphoonVision, 3))
        {
            return SelectMstForHand(cards, min, max);
        }
        bool isVisionHandDiscard = min == 1 && max == 1 && cards.Count > 0 &&
            cards.All(c => c != null && c.Controller == 0 && c.Location == CardLocation.Hand);
        if (isVisionHandDiscard &&
            (hint == HintMsg.Discard || hint == HintMsg.ToGrave || hint == 0))
        {
            return SelectVisionDiscard(cards, min, max);
        }
        if (cards.Any(c => c.IsCode(CardId.MysticalSpaceTyphoon)))
        {
            return SelectByIds(cards, min, max, 1,
                BuildSearchPriorityWithoutFieldMeghala(CardId.MysticalSpaceTyphoon).ToArray());
        }
        return null;
    }

    private IList<ClientCard> SelectChantSearch(IList<ClientCard> cards, int min, int max)
    {
        if (IsRadiantResolutionEffect(CardId.RadiantTyphoonChant, 3))
        {
            return SelectMstForHand(cards, min, max);
        }
        if (!IsRadiantResolutionEffect(CardId.RadiantTyphoonChant, 2) &&
            (ShouldUseChantMstSearch() || cards.All(c => c.IsCode(CardId.MysticalSpaceTyphoon))) &&
            cards.Any(c => c.IsCode(CardId.MysticalSpaceTyphoon)))
        {
            return SelectMstForHand(cards, min, max);
        }

        bool hasRadiantMonsterInHand = Bot.Hand.Any(c => c != null &&
            IsRadiantCard(c) && c.IsMonster());
        bool hasOtherRadiantQuickPlayInHand = Bot.Hand.Any(IsRadiantQuickPlay);
        if (Bot.GetMonsterCount() == 0 && !hasRadiantMonsterInHand)
        {
            List<int> emptyFieldPriority;
            if (hasOtherRadiantQuickPlayInHand)
            {
                emptyFieldPriority = BuildSearchPriorityWithoutFieldMeghala(
                    CardId.RadiantTyphoonDachs,
                    CardId.RadiantTyphoonMeghala,
                    CardId.RadiantTyphoonSwen,
                    CardId.MysticalSpaceTyphoon);
            }
            else
            {
                emptyFieldPriority = BuildSearchPriorityWithoutFieldMeghala(
                    CardId.RadiantTyphoonDachs,
                    CardId.RadiantTyphoonSwen,
                    CardId.RadiantTyphoonMeghala,
                    CardId.MysticalSpaceTyphoon);
            }
            return SelectByIds(cards, min, max, 1, emptyFieldPriority.ToArray());
        }

        List<int> priority = BuildSearchPriorityWithoutFieldMeghala(
            CardId.RadiantTyphoonSwen,
            CardId.RadiantTyphoonDachs,
            CardId.RadiantTyphoonMeghala,
            CardId.MysticalSpaceTyphoon);
        return SelectByIds(cards, min, max, 1, priority.ToArray());
    }

    private IList<ClientCard> SelectAscendance(IList<ClientCard> cards, int min, int max)
    {
        if (IsRadiantResolutionEffect(CardId.RadiantTyphoonAscendance, 3))
        {
            return SelectMstForHand(cards, min, max);
        }

        List<ClientCard> reviveTargets = cards.Where(c => c != null && IsRadiantCard(c) &&
                c.IsMonster() && c.Level <= 6 &&
                (Duel.Player != 0 || (!(c.IsCode(CardId.RadiantTyphoonMeghala)
                    ? WasRadiantFieldEffectUsedThisTurn(c.Id)
                    : WasRadiantEffectUsedThisTurn(c.Id)) &&
                    !Bot.HasInHand(c.Id))))
            .OrderBy(GetAscendanceRevivePriority)
            .ThenBy(GetMaterialPriority)
            .ToList();
        if (reviveTargets.Count > 0)
        {
            return SelectCount(reviveTargets, cards, min, max, 1);
        }

        List<ClientCard> fallbackTargets = cards.Where(c => c != null && IsRadiantCard(c) &&
                c.IsMonster() && c.Level <= 6)
            .OrderBy(GetAscendanceRevivePriority)
            .ThenBy(GetMaterialPriority)
            .ToList();
        if (fallbackTargets.Count > 0)
        {
            return SelectCount(fallbackTargets, cards, min, max, 1);
        }
        return SelectMstForHand(cards, min, max);
    }

    private int GetAscendanceRevivePriority(ClientCard card)
    {
        if (card == null)
        {
            return 100;
        }

        int priority;
        if (card.IsCode(CardId.RadiantTyphoonSwen))
        {
            priority = 2;
        }
        else if (card.IsCode(CardId.RadiantTyphoonDachs))
        {
            priority = 1;
        }
        else if (card.IsCode(CardId.RadiantTyphoonKrosea))
        {
            priority = 0;
        }
        else if (card.IsCode(CardId.RadiantTyphoonMeghala))
        {
            priority = 3;
        }
        else
        {
            priority = 4;
        }

        // A card that already activated an effect this turn, or whose
        // same-name copy is already in hand, is still legal to revive but
        // should be kept behind a fresh target whenever possible.
        if (WasRadiantEffectUsedThisTurn(card.Id) || Bot.HasInHand(card.Id))
        {
            priority += 100;
        }
        return priority;
    }

    private IList<ClientCard> SelectVisionDiscard(IList<ClientCard> cards, int min, int max)
    {
        // Vision draws two cards and then asks for one discard. Some server
        // builds expose this hand selection as Discard, ToGrave, or without
        // a select hint, so the caller also verifies the exact one-card
        // hand-candidate shape before using this ranking.
        List<ClientCard> priority = cards.OrderBy(GetVisionDiscardPriority)
            .ThenBy(c => c.Id)
            .ToList();
        return SelectCount(priority, cards, min, max, Math.Max(min, 1));
    }

    private int GetVisionDiscardPriority(ClientCard card)
    {
        if (card == null)
        {
            return 1000;
        }

        // Mandate is always the first discard candidate, even before a
        // card whose effect has already been used this turn.
        if (card.IsCode(CardId.RadiantTyphoonMandate))
        {
            return 0;
        }

        // A card already used this turn is the next discard candidate.
        // Meghala remains useful while either its hand summon or field
        // trigger is still available, so spend it only after both are used.
        bool effectSpent = card.IsCode(CardId.RadiantTyphoonMeghala)
            ? WasRadiantHandEffectUsedThisTurn(card.Id) &&
                WasRadiantFieldEffectUsedThisTurn(card.Id)
            : WasRadiantEffectUsedThisTurn(card.Id);
        if (effectSpent)
        {
            return 10;
        }
        if (card.IsCode(CardId.MysticalSpaceTyphoon))
        {
            return 20;
        }
        if (card.IsCode(CardId.RadiantTyphoonVision))
        {
            return 30;
        }
        if (card.IsCode(CardId.RadiantTyphoonFonixTheGreatFlame))
        {
            return 40;
        }
        if (card.IsCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex))
        {
            return 50;
        }
        if (card.HasType(CardType.QuickPlay))
        {
            return 60;
        }
        if (IsRadiantCard(card) && card.IsSpell())
        {
            return 70;
        }
        if (IsRadiantCard(card) && card.IsMonster())
        {
            return 80;
        }
        return 90;
    }

    private IList<ClientCard> SelectMandateRecycle(IList<ClientCard> cards, int min, int max)
    {
        List<ClientCard> recyclable = GetMandateRecycleCandidates(cards);
        List<ClientCard> priority = new List<ClientCard>();
        priority.AddRange(recyclable.Where(IsRadiantQuickPlay));
        priority.AddRange(recyclable.Where(c => c.IsCode(CardId.TheFallenTheVirtuous)));
        priority.AddRange(recyclable.Where(c => c.IsCode(CardId.SuperPolymerization)));
        priority.AddRange(recyclable.Where(c => c.IsCode(CardId.ForbiddenDroplet)));
        priority.AddRange(recyclable.Where(c => !c.IsCode(CardId.MysticalSpaceTyphoon) &&
            !priority.Contains(c)));
        // MST is always recycled last. Selecting exactly three naturally keeps
        // at least one in the graveyard whenever enough alternatives exist.
        priority.AddRange(recyclable.Where(c => c.IsCode(CardId.MysticalSpaceTyphoon)));
        return SelectCount(priority, cards, min, max, Math.Max(min, 3));
    }

    private List<ClientCard> GetMandateRecycleCandidates(IEnumerable<ClientCard> cards)
    {
        return cards.Where(c => c != null && c.HasType(CardType.QuickPlay) &&
            !IsCurrentChainRadiantQuickPlay(c)).ToList();
    }

    private bool IsCurrentChainRadiantQuickPlay(ClientCard card)
    {
        if (card == null || !IsRadiantQuickPlay(card))
        {
            return false;
        }

        return Duel.CurrentChain.Any(chainCard => chainCard != null &&
            chainCard.Controller == 0 && IsRadiantQuickPlay(chainCard) &&
            AreSameVisibleCard(chainCard, card));
    }

    private IList<ClientCard> SelectMstForHand(IList<ClientCard> cards, int min, int max)
    {
        ClientCard mst = GetPreferredMst(cards, true);
        if (mst == null)
        {
            return null;
        }
        return SelectCount(new List<ClientCard> { mst }, cards, min, max, 1);
    }

    private ClientCard GetPreferredMst(IEnumerable<ClientCard> cards, bool allowLastGraveCopy)
    {
        ClientCard nonGraveMst = cards.FirstOrDefault(c =>
            c.IsCode(CardId.MysticalSpaceTyphoon) && c.Location != CardLocation.Grave);
        if (nonGraveMst != null)
        {
            return nonGraveMst;
        }

        List<ClientCard> graveMsts = cards.Where(c =>
            c.IsCode(CardId.MysticalSpaceTyphoon) && c.Location == CardLocation.Grave).ToList();
        if (graveMsts.Count > 1 || allowLastGraveCopy)
        {
            return graveMsts.FirstOrDefault();
        }
        return null;
    }
}
