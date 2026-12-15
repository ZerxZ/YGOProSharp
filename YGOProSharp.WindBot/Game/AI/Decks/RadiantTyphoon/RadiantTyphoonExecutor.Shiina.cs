namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool ShiinaActivate()
    {
        if (IsDisabledOwnFieldMonster())
        {
            return false;
        }

        ChainInfo lastChain = Duel.CurrentChainInfo.LastOrDefault();
        if (lastChain == null || lastChain.ActivatePlayer != 1)
        {
            return false;
        }

        bool opponentActivatedMonster = IsShiinaMonsterActivation(lastChain);
        bool opponentActivatedSpellTrap = IsShiinaSpellTrapActivation(lastChain);
        if (opponentActivatedMonster == opponentActivatedSpellTrap)
        {
            // Do not guess when the protocol does not provide a unique
            // active card type. Shiina's script uses re:IsActiveType(),
            // so a static card type alone is not sufficient for Pendulum
            // or other cards that can act from different zones.
            return false;
        }

        if (opponentActivatedMonster)
        {
            bool enemyHasExtraDeckMonster = Enemy.GetMonsters().Any(c => c.IsFaceup() &&
                c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link));
            bool botHasUnusedXyzMonster = Bot.GetMonsters().Any(c => c.IsFaceup() &&
                !c.IsDisabled() && c.HasType(CardType.Xyz) &&
                !WasRadiantEffectUsedThisTurn(c.Id));
            bool botHasUnusedLinkMonster = Bot.GetMonsters().Any(c => c.IsFaceup() &&
                !c.IsDisabled() && c.HasType(CardType.Link) &&
                !WasRadiantEffectUsedThisTurn(c.Id));
            return enemyHasExtraDeckMonster && !botHasUnusedXyzMonster &&
                !botHasUnusedLinkMonster &&
                CanSafelyReturnOwnCardsWithShiina(true);
        }

        if (Duel.Player == 1 && !CanActivateShiinaSpellTrapEffectOnOpponentTurn())
        {
            return false;
        }
        return Enemy.GetSpellCount() >= 3 && CanSafelyReturnOwnCardsWithShiina(false);
    }

    private bool IsShiinaMonsterActivation(ChainInfo chain)
    {
        if (chain == null)
        {
            return false;
        }
        if (chain.HasLocation(CardLocation.MonsterZone))
        {
            return true;
        }
        if (chain.HasLocation(CardLocation.SpellZone | CardLocation.FieldZone))
        {
            return false;
        }
        return (chain.ActivateType & (int)CardType.Monster) != 0 &&
            (chain.ActivateType & (int)(CardType.Spell | CardType.Trap)) == 0;
    }

    private bool IsShiinaSpellTrapActivation(ChainInfo chain)
    {
        if (chain == null)
        {
            return false;
        }
        if (chain.HasLocation(CardLocation.MonsterZone))
        {
            return false;
        }
        if (chain.HasLocation(CardLocation.SpellZone | CardLocation.FieldZone))
        {
            return true;
        }
        return (chain.ActivateType & (int)(CardType.Spell | CardType.Trap)) != 0 &&
            (chain.ActivateType & (int)CardType.Monster) == 0;
    }

    private bool CanSafelyReturnOwnCardsWithShiina(bool returnsMonsters)
    {
        if (returnsMonsters)
        {
            return Bot.GetMonsters().Where(c => c.IsFaceup())
                .All(IsSafeShiinaOwnMonster);
        }

        return Bot.GetSpells().All(IsSafeShiinaOwnSpellTrap);
    }

    private bool IsSafeShiinaOwnMonster(ClientCard card)
    {
        if (card == null)
        {
            return true;
        }
        if (card.IsCode(CardId.ShiinaTwinTempestsOfCelestialThunder) &&
            card.Location == CardLocation.MonsterZone)
        {
            // Shiina's own script explicitly excludes a Shiina in our
            // Monster Zone from the monster return group.
            return true;
        }

        // A negated monster no longer has the interruption value that the
        // Shiina safety check is intended to preserve.
        if (card.IsDisabled())
        {
            return true;
        }

        // Returning an Extra Deck monster sends it back to the Extra Deck,
        // not to the hand. It is dangerous until that monster has already
        // used its relevant effect this turn.
        if (card.IsExtraCard())
        {
            return WasRadiantEffectUsedThisTurn(card.Id);
        }

        // Non-Radiant Main Deck monsters are not part of this deck's Shiina
        // protection policy. They can be returned without blocking the
        // monster-type activation.
        if (!IsRadiantMonster(card))
        {
            return true;
        }

        // Swen, Dachs and Krosea already resolve their important summon
        // effects when they appear. Their unused status must not prevent
        // Shiina from returning them.
        if (card.IsCode(CardId.RadiantTyphoonSwen, CardId.RadiantTyphoonDachs,
            CardId.RadiantTyphoonKrosea))
        {
            return true;
        }

        // Meghala, Fonix and Vortex are the important Main Deck
        // interruption/resources that should remain on the field until
        // their relevant effect has been used for this turn.
        if (card.IsCode(CardId.RadiantTyphoonMeghala,
            CardId.RadiantTyphoonFonixTheGreatFlame,
            CardId.RadiantTyphoonVaruroonTheVibrantVortex))
        {
            if (card.IsCode(CardId.RadiantTyphoonFonixTheGreatFlame,
                CardId.RadiantTyphoonVaruroonTheVibrantVortex))
            {
                // Returning Fonix/Vortex is safe when their hand effect
                // is still available, because the hand special summon
                // line survives. If that hand effect was already used,
                // the field effect must also have been used first.
                return !WasRadiantHandEffectUsedThisTurn(card.Id) ||
                    WasRadiantFieldEffectUsedThisTurn(card.Id);
            }
            if (card.IsCode(CardId.RadiantTyphoonMeghala))
            {
                // On our turn Meghala is treated like Swen, Dachs and
                // Krosea: its unused field effect does not by itself
                // prevent Shiina from returning the monster.
                if (Duel.Player != 1)
                {
                    return true;
                }

                // On the opponent's turn, keep Meghala on the field only
                // while its field effect is still available and a set
                // Radiant Quick-Play or MST can immediately make that
                // effect valuable. Other facedown non-Radiant Quick-Play
                // Spells do not affect this exception.
                return _usedMeghalaDeckSummon ||
                    !HasFaceDownRadiantOrMstQuickPlaySpell();
            }
            return WasRadiantEffectUsedThisTurn(card.Id);
        }

        // Other Radiant Main Deck monsters are not classified as a Shiina
        // interruption lock. Preserve the explicit important-monster list
        // above without making every archetype monster block the effect.
        return true;
    }

    private bool CanActivateShiinaSpellTrapEffectOnOpponentTurn()
    {
        // On our turn the special facedown restriction does not apply.
        if (Duel.Player != 1)
        {
            return true;
        }

        // The Spell/Trap effect returns every field Spell/Trap. On the
        // opponent's turn this is allowed only when there is no facedown
        // card we would lose, or every facedown card was set from our
        // Graveyard by an effect. Tracking the ClientCard instance avoids
        // treating an unrelated facedown card with the same code as safe.
        return Bot.GetSpells().Where(c => c != null && c.IsFacedown())
            .All(c => _botFacedownSpellsSetFromGrave.Contains(c));
    }

    private bool IsSafeShiinaOwnSpellTrap(ClientCard card)
    {
        if (card == null)
        {
            return true;
        }
        return !card.IsCode(CardId.RadiantTyphoonMandate) || !card.IsFaceup();
    }

    private bool WasRadiantHandEffectUsedThisTurn(int cardId)
    {
        if (cardId == CardId.RadiantTyphoonMeghala)
        {
            return _usedMeghalaHandSummon;
        }
        if (cardId == CardId.RadiantTyphoonFonixTheGreatFlame)
        {
            return _usedFonixHandSummon;
        }
        if (cardId == CardId.RadiantTyphoonVaruroonTheVibrantVortex)
        {
            return _usedVortexHandSummon;
        }
        return false;
    }

    private bool WasRadiantFieldEffectUsedThisTurn(int cardId)
    {
        if (cardId == CardId.RadiantTyphoonMeghala)
        {
            return _usedMeghalaDeckSummon;
        }
        if (cardId == CardId.RadiantTyphoonFonixTheGreatFlame)
        {
            return _usedFonixFieldEffect;
        }
        if (cardId == CardId.RadiantTyphoonVaruroonTheVibrantVortex)
        {
            return _usedVortexFieldEffect;
        }
        return false;
    }

    private bool HasFaceDownRadiantOrMstQuickPlaySpell()
    {
        return Bot.GetSpells().Any(c => c != null && c.IsFacedown() &&
            (IsRadiantQuickPlay(c) || c.IsCode(CardId.MysticalSpaceTyphoon)));
    }
}
