namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private int GetDropletCostPriority(ClientCard card)
    {
        if (!IsDropletCostCandidate(card))
        {
            return 1000;
        }

        bool isActivatingRadiantQuickPlay = IsRadiantQuickPlay(card) &&
            Duel.CurrentChain.Contains(card);
        if (isActivatingRadiantQuickPlay)
        {
            return 0;
        }

        bool isSpentOrActivatingMonster = card.IsMonster() && IsDropletNoFutureValue(card);
        if (isSpentOrActivatingMonster && card.IsCode(CardId.RadiantTyphoonSwen,
                CardId.RadiantTyphoonDachs, CardId.RadiantTyphoonKrosea))
        {
            return 10 + (card.IsCode(CardId.RadiantTyphoonSwen) ? 1 :
                card.IsCode(CardId.RadiantTyphoonDachs) ? 2 : 3);
        }

        if (isSpentOrActivatingMonster)
        {
            return 20 + GetDiscardPriority(card);
        }

        if (card.IsOnField())
        {
            return 30 + GetDiscardPriority(card);
        }

        // Cards still in hand are the final fallback because they retain
        // future summon, search or interruption value whenever possible.
        return 40 + GetDiscardPriority(card);
    }

    private bool IsDropletNoFutureValue(ClientCard card)
    {
        return card != null && (card.IsDisabled() || Duel.CurrentChain.Contains(card) ||
            IsRadiantCard(card) && WasRadiantEffectUsedThisTurn(card.Id));
    }

    private bool IsDropletCostCandidate(ClientCard card)
    {
        // Set cards are legal Droplet costs, but this deck deliberately
        // preserves its Set interaction and the face-up Mandate engine.
        return card != null && card.Controller == 0 &&
            !card.IsCode(CardId.RadiantTyphoonMeghala, CardId.RadiantTyphoonMandate) &&
            !card.IsFacedown();
    }

    private int GetDiscardPriority(ClientCard card)
    {
        if (card == null)
        {
            return 100;
        }
        if (card.IsCode(CardId.RadiantTyphoonMeghala))
        {
            return 1000;
        }
        if (card.Location == CardLocation.MonsterZone)
        {
            if (card.IsDisabled())
            {
                return 0;
            }
            return IsValuableDisruptionMonster(card) ? 50 : GetMaterialPriority(card) + 5;
        }
        if (card.Location == CardLocation.SpellZone)
        {
            if (IsRadiantQuickPlay(card) && Duel.CurrentChain.Contains(card))
            {
                return 0;
            }
            if (card.IsFaceup() && !card.IsCode(CardId.RadiantTyphoonMandate))
            {
                return 2;
            }
            return card.IsCode(CardId.RadiantTyphoonMandate) ? 40 : 12;
        }
        if (card.IsCode(CardId.RadiantTyphoonVaruroonTheVibrantVortex))
        {
            return 0;
        }
        if (card.IsCode(CardId.RadiantTyphoonFonixTheGreatFlame))
        {
            return 1;
        }
        if (Bot.Hand.Count(c => c.IsCode(card.Id)) > 1)
        {
            return 2;
        }
        if (card.IsCode(CardId.TheWorldsGreatestGallantThief, CardId.ShiinaTwinTempestsOfCelestialThunder))
        {
            return 3;
        }
        if (card.IsCode(CardId.DrollLockBird, CardId.MaxxC, CardId.AshBlossomJoyousSpring, CardId.MulcharmyFuwalos))
        {
            return Duel.Player == 0 ? 4 : 8;
        }
        if (IsRadiantQuickPlay(card))
        {
            return 6;
        }
        if (card.IsCode(CardId.MysticalSpaceTyphoon))
        {
            return 20;
        }
        if (IsRadiantCard(card))
        {
            return 15;
        }
        return 10;
    }
}
