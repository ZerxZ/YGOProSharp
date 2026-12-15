namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool HasDuplicateCardInHand()
    {
        return Bot.Hand.Where(c => c != null && c.Id != 0)
            .GroupBy(c => c.Id).Any(group => group.Count() > 1);
    }

    private bool CanActivatePurulia()
    {
        return Bot.HasInHand(CardId.MulcharmyPurulia) &&
            Bot.GetFieldCount() == 0 &&
            !_activatedFirstEffectCardIdsThisTurn.Contains(
                CardId.MulcharmyPurulia);
    }

    private bool CanSearchBlackChaosSupportCard()
    {
        return !HasMindShuffleOnField() &&
            (Bot.HasInDeck(CardId.MindShuffle) ||
                Bot.HasInGraveyard(CardId.MindShuffle)) &&
            !_pendingDeckSearchIds.Contains(CardId.MindShuffle);
    }

    private bool IsSearchTargetUnavailable(int cardId)
    {
        return (cardId == CardId.MindShuffle && HasMindShuffleOnField()) ||
            HasCardInHandOrField(cardId) ||
            _pendingDeckSearchIds.Contains(cardId);
    }

    private bool HasMindShuffleOnField()
    {
        // Scan the actual SpellZone so a face-down copy is also treated
        // as already established, and supplement it with the move-tracked
        // references for the short period in which the local zone array
        // may still contain the pre-resolution view.
        return Bot.HasInSpellZone(CardId.MindShuffle) ||
            _mindShuffleFieldCount > 0;
    }

    private bool ShouldPrioritizeLightAndDarknessRitual()
    {
        return Duel.Player == 0 &&
            Bot.Hand.Any(IsRitualMonster) &&
            !_performedRitualSummonThisTurn &&
            !Bot.HasInHandOrInSpellZone(CardId.LightAndDarknessRitual);
    }

    private bool HasHigherPriorityLightAndDarknessRitualCandidate()
    {
        if (Duel.CurrentChain.Count != 0 || Duel.MainPhase == null)
            return false;

        // A hand/Spell Zone Ritual candidate must resolve before Black
        // Chaos returns a Ritual Monster to the Deck for its own summon.
        // Graveyard recovery is handled by its separate earlier executor.
        return Duel.MainPhase.ActivableCards.Any(c => c != null &&
            c.IsCode(CardId.LightAndDarknessRitual) &&
            (((int)c.Location & (int)(CardLocation.Hand |
                CardLocation.SpellZone)) != 0));
    }

    private bool HasFreeSpellTrapZone()
    {
        // SpellZone[0..4] are the five normal Spell/Trap zones.
        // Field and Pendulum zones cannot be used as ordinary set zones.
        return Bot.GetSpellCountWithoutField() < 5;
    }

    private bool CanSetGriffohSupportCard()
    {
        if (!HasFreeSpellTrapZone())
            return false;

        if (HasPendingBlackChaosSupportSearch())
        {
            return Bot.HasInDeck(CardId.SpellShatteringSword) &&
                !IsSearchTargetUnavailable(CardId.SpellShatteringSword);
        }

        // Griffoh sets directly from the Deck. A copy already in hand
        // cannot be activated this turn, so it must not block setting a
        // second copy from the Deck.
        return (Bot.HasInDeck(CardId.MindShuffle) &&
                    !HasMindShuffleOnField() &&
                    !_pendingDeckSearchIds.Contains(CardId.MindShuffle)) ||
            (Bot.HasInDeck(CardId.SpellShatteringSword) &&
                !IsSearchTargetUnavailable(CardId.SpellShatteringSword));
    }

    private bool CanReceiveDamage()
    {
        if (Bot.UnderAttack || Enemy.BattlingMonster != null)
            return true;

        if (Duel.Player == 1 && Duel.Phase >= DuelPhase.BattleStart &&
            Duel.Phase <= DuelPhase.Battle &&
            Enemy.GetMonsters().Any(c => c != null && c.IsAttack() &&
                !c.IsDisabled()))
            return true;

        ChainInfo latest = GetLatestChainInfo();
        if (latest != null && latest.ActivatePlayer == 1 &&
            HasDamageText(CardDatabase.Get(latest.ActivateId)))
            return true;

        ClientCard latestCard = GetCurrentOpponentChainCard();
        return latestCard != null && HasDamageText(latestCard.Data);
    }

    private bool HasDamageText(NamedCard card)
    {
        if (card == null || String.IsNullOrEmpty(card.Description))
            return false;

        return card.Description.IndexOf("傷害", StringComparison.Ordinal) >= 0 ||
            card.Description.IndexOf("伤害", StringComparison.Ordinal) >= 0 ||
            card.Description.IndexOf("damage", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private bool HasCardInHandOrField(int cardId)
    {
        return Bot.Hand.Any(c => c != null && c.IsCode(cardId)) ||
            Bot.GetSpells().Any(c => c != null && c.IsCode(cardId)) ||
            Bot.GetMonsters().Any(c => c != null && c.IsCode(cardId));
    }

    private bool CanUseBlackSkullDragonHandSpecialSummon()
    {
        return Bot.Hand.Any(c => c != null &&
                c.IsCode(CardId.LightAndDarknessRitual)) ||
            Bot.Hand.Any(IsDuplicateSpellInHand) ||
            (Bot.Hand.Any(c => c != null && c.IsCode(CardId.SpatialTrunade)) &&
                !CanUseSpatialTrunadeOnEnemyField()) ||
            Bot.Hand.Any(c => IsBlackSkullDiscardSpell(c) &&
                WasCardActivatedThisTurn(c));
    }

    private bool CanUseSpatialTrunadeOnEnemyField()
    {
        List<ClientCard> enemyCards = Enemy.GetMonsters().Concat(Enemy.GetSpells())
            .Where(c => c != null && !IsOpponentTargetReserved(c)).ToList();
        if (enemyCards.Count == 0)
            return false;

        ClientCard problematic = Util.GetProblematicEnemyCard(0, false);
        return enemyCards.Count >= 2 ||
            problematic != null && enemyCards.Contains(problematic) ||
            enemyCards.Any(c => c.IsExtraCard() || c.IsFacedown() ||
                c.IsFaceup() && c.IsFloodgate());
    }
}
