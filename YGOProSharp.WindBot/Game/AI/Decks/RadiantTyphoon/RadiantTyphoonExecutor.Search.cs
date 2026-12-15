namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool IsRadiantCard(ClientCard card)
    {
        return card != null && card.HasSetcode(SetcodeRadiantTyphoon);
    }

    private bool IsRadiantMonster(ClientCard card)
    {
        return IsRadiantCard(card) && card.IsMonster() && card.IsFaceup();
    }

    private bool IsRadiantQuickPlay(ClientCard card)
    {
        return card != null && card.IsCode(CardId.RadiantTyphoonVision,
            CardId.RadiantTyphoonAscendance, CardId.RadiantTyphoonChant);
    }

    private bool HasAccessible(int cardId)
    {
        return Bot.Hand.Any(c => c.IsCode(cardId)) ||
            Bot.GetMonsters().Any(c => c.IsCode(cardId)) ||
            Bot.GetSpells().Any(c => c.IsCode(cardId)) ||
            Bot.Graveyard.Any(c => c.IsCode(cardId));
    }

    private List<int> BuildSearchPriority(params int[] ids)
    {
        List<int> priority = new List<int>();
        AddSearchPriorityPass(priority, ids, true, true);
        AddSearchPriorityPass(priority, ids, true, false);
        AddSearchPriorityPass(priority, ids, false, true);
        AddSearchPriorityPass(priority, ids, false, false);
        return priority;
    }

    private List<int> BuildSearchPriorityWithoutFieldMeghala(params int[] ids)
    {
        if (Bot.GetMonsters().Any(c => c.IsCode(CardId.RadiantTyphoonMeghala)))
        {
            ids = ids.Where(id => id != CardId.RadiantTyphoonMeghala).ToArray();
        }
        return BuildSearchPriority(ids);
    }

    private void AddSearchPriorityPass(List<int> priority, int[] ids, bool requireUnused, bool requireNotInHand)
    {
        foreach (int id in ids)
        {
            if (priority.Contains(id))
            {
                continue;
            }

            bool unused = id == CardId.RadiantTyphoonMeghala
                ? !WasRadiantHandEffectUsedThisTurn(id) ||
                    !WasRadiantFieldEffectUsedThisTurn(id)
                : !WasRadiantEffectUsedThisTurn(id);
            bool notInHand = !Bot.HasInHand(id);
            if ((!requireUnused || unused) && (!requireNotInHand || notInHand))
            {
                priority.Add(id);
            }
        }
    }

    private bool HasRadiantQuickPlayAvailable()
    {
        return Bot.Hand.Concat(Bot.GetSpells()).Any(IsRadiantQuickPlay);
    }

    private bool HasRadiantQuickPlayInHand()
    {
        return Bot.Hand.Any(IsRadiantQuickPlay);
    }

    private bool HasRadiantSpellInHand()
    {
        return Bot.Hand.Any(c => IsRadiantCard(c) && c.IsSpell());
    }

    private bool ShouldPreferKroseaAscendanceSearch(IList<ClientCard> cards)
    {
        return cards.Any(c => c.IsCode(CardId.RadiantTyphoonAscendance)) &&
            WasRadiantEffectUsedThisTurn(CardId.RadiantTyphoonSwen) &&
            WasRadiantEffectUsedThisTurn(CardId.RadiantTyphoonDachs) &&
            WasRadiantEffectUsedThisTurn(CardId.RadiantTyphoonChant) &&
            !HasRadiantSpellInHand() &&
            !Bot.HasInHand(new[] { CardId.RadiantTyphoonAscendance, CardId.RadiantTyphoonMeghala }) &&
            !WasRadiantEffectUsedThisTurn(CardId.RadiantTyphoonAscendance) &&
            !_usedMeghalaDeckSummon && !_usedMeghalaHandSummon;
    }

    private bool CanUseAsKroseaTribute(ClientCard card)
    {
        return card != null && card.Controller == 0 &&
            card.Location == CardLocation.MonsterZone && card.IsMonster() &&
            !card.HasType(CardType.Link) && !card.HasType(CardType.Xyz);
    }

    private bool CanUsePreferredKroseaTribute()
    {
        List<ClientCard> genericCandidates = Bot.GetMonsters().Where(c => c != null && c.IsMonster())
            .OrderBy(c => c.Attack).ToList();
        ClientCard preferredChoice = Bot.GetMonsters().Where(CanUseAsKroseaTribute)
            .OrderBy(c => c.IsCode(CardId.RadiantTyphoonDachs) ? 0 :
                c.IsCode(CardId.RadiantTyphoonSwen) ? 1 : 2)
            .ThenBy(c => c.Attack).FirstOrDefault();
        if (genericCandidates.Count == 0 || preferredChoice == null)
        {
            return false;
        }

        int lowestAttack = genericCandidates[0].Attack;
        List<ClientCard> lowestAttackCandidates = genericCandidates.Where(c => c.Attack == lowestAttack).ToList();
        return lowestAttackCandidates.Count == 1 && lowestAttackCandidates[0] == preferredChoice;
    }

    private bool WasRadiantEffectUsedThisTurn(int cardId)
    {
        if (cardId == CardId.RadiantTyphoonSwen)
        {
            return _usedSwenSearch;
        }
        if (cardId == CardId.RadiantTyphoonDachs)
        {
            return _usedDachsSearch;
        }
        if (cardId == CardId.RadiantTyphoonKrosea)
        {
            return _usedKroseaSearch;
        }
        if (cardId == CardId.RadiantTyphoonMeghala)
        {
            // Callers that care about one of Meghala's independent effects
            // use the hand/field helpers instead of this combined result.
            return WasRadiantHandEffectUsedThisTurn(cardId) ||
                WasRadiantFieldEffectUsedThisTurn(cardId);
        }
        if (cardId == CardId.RadiantTyphoonFonixTheGreatFlame)
        {
            return _usedFonixHandSummon ||
                _activatedRadiantCardsThisTurn.Contains(cardId);
        }
        if (cardId == CardId.RadiantTyphoonVaruroonTheVibrantVortex)
        {
            return _usedVortexHandSummon ||
                _activatedRadiantCardsThisTurn.Contains(cardId);
        }
        return _activatedRadiantCardsThisTurn.Contains(cardId);
    }

    private bool HasRadiantReviveTarget()
    {
        return Bot.Graveyard.Any(c => IsRadiantCard(c) && c.IsMonster() && c.Level <= 6);
    }

    private bool CanUseAscendanceReviveNow()
    {
        if (Bot.GetMonsterCount() >= 5 || ShouldStopRadiantSpecialSummon(CardLocation.Grave))
        {
            return false;
        }

        return Bot.Graveyard.Any(c => IsRadiantCard(c) && c.IsMonster() && c.Level <= 6 &&
            !(c.IsCode(CardId.RadiantTyphoonMeghala)
                ? WasRadiantFieldEffectUsedThisTurn(c.Id)
                : WasRadiantEffectUsedThisTurn(c.Id)) &&
            !Bot.HasInHand(c.Id));
    }

    private bool NeedRadiantStarter()
    {
        return !HasAccessible(CardId.RadiantTyphoonSwen) ||
            !HasAccessible(CardId.RadiantTyphoonDachs) ||
            Bot.GetMonsterCount() == 0;
    }

    private bool ShouldWaitForRadiantTrigger(ClientCard card)
    {
        if (card == null || card.IsDisabled() || _enemyDrollResolved ||
            !IsCurrentRadiantTriggerCandidate(card))
        {
            return false;
        }
        if (card.IsCode(CardId.RadiantTyphoonSwen))
        {
            return !_usedSwenSearch;
        }
        if (card.IsCode(CardId.RadiantTyphoonDachs))
        {
            return !_usedDachsSearch;
        }
        if (card.IsCode(CardId.RadiantTyphoonKrosea))
        {
            return !_usedKroseaSearch;
        }
        if (card.IsCode(CardId.RadiantTyphoonMeghala))
        {
            return !_usedMeghalaDeckSummon && HasRadiantQuickPlayAvailable();
        }
        return false;
    }

    private bool IsCurrentSpecialSummonCandidate(int cardId)
    {
        if (Duel.MainPhase == null || Duel.CurrentChain.Count != 0)
        {
            return false;
        }
        return Duel.MainPhase.SpecialSummonableCards.Any(c => c != null && c.IsCode(cardId));
    }

    private bool IsCurrentRadiantTriggerCandidate(ClientCard card)
    {
        if (Duel.MainPhase == null || Duel.CurrentChain.Count != 0)
        {
            return false;
        }
        return Duel.MainPhase.ActivableCards.Any(c => AreSameVisibleCard(c, card));
    }
}
