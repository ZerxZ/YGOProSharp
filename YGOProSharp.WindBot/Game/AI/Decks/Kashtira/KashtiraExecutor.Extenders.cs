namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private bool isEffectByRemove()
    {
        return activate_DimensionShifter || Bot.HasInMonstersZone(CardId.KashtiraAriseHeart, true, false, true) || Enemy.HasInMonstersZone(CardId.KashtiraAriseHeart, true, false, true);
    }

    private bool NemesesCorridorEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (Bot.GetMonsterCount() <= 0) return true;
            if (onlyXyzSummon || !Bot.HasInExtra(CardId.ThunderDragonColossus)) return false;
            else return true;
        }
        return false;
    }

    private bool KashtiraTearlamentsEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (Duel.Player != 0) return false;
            if (Duel.CurrentChain.Count > 0) return false;
            if (!ActivateLimit(Card.Id)) return false;
            activate_KashtiraTearlaments_1 = true;
            return true;
        }
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (isEffectByRemove() && Enemy.Deck.Count >= 3) return true;
            if (!isEffectByRemove() && Bot.Deck.Count > 10) return true;
            return false;
        }
        if (Card.Location == CardLocation.Grave)
        {
            if (isEffectByRemove()) return false;
            return Bot.Deck.Count > 10;
        }
        return false;
    }

    private bool ActivateLimit(int cardId)
    {
        if (Bot.HasInHand(CardId.PrimePlanetParaisos) && !planetActivated) return false;
        if (Bot.GetMonsterCount() == 0 && ((Bot.HasInHand(CardId.KashtiraFenrir) && !activate_KashtiraFenrir_1)
            || (Bot.HasInHand(CardId.KashtiraUnicorn) && !activate_KashtiraUnicorn_1))) return false;

        var costs = Bot.Graveyard.GetMatchingCards(c => c != null && c.HasSetcode(0x189));
        if (costs.Count == 0)
        {
            var hand = Bot.Hand.GetMatchingCards(c => c != null && c.HasSetcode(0x189));
            var ids = KashtiraHandCosts(cardId, hand);
            if (ids.Count == 0) return false;
            costs = CardsIdToClientCards(ids, hand, uniqueId: false);
        }
        pendingBanishCosts.Clear();
        pendingBanishCosts.AddRange(costs);
        return true;
    }

    private List<int> KashtiraHandCosts(int source, IList<ClientCard> hand)
    {
        List<int> priority = [];
        void Prefer(int id, bool expendable)
        {
            if (hand.Count(c => c.Id == id) > (expendable ? 0 : 1)) priority.Add(id);
        }
        Prefer(CardId.KashtiraBirth, Bot.HasInSpellZone(CardId.KashtiraBirth, true, true));
        Prefer(CardId.KashtiraPapiyas, active_KashtiraPapiyas_1);
        Prefer(CardId.KashtiraFenrir, activate_KashtiraFenrir_1 || summon_KashtiraFenrir);
        Prefer(CardId.KashtiraUnicorn, activate_KashtiraUnicorn_1 || summon_KashtiraUnicorn);
        Prefer(CardId.KashtiraScareclaw, source != CardId.KashtiraScareclaw);
        Prefer(CardId.KashtiraRiseheart, activate_KashtiraRiseheart_2);
        if (source != CardId.KashtiraTearlaments) Prefer(CardId.KashtiraTearlaments, true);
        Prefer(CardId.KashtiraBigBang, true);
        return priority;
    }

    private bool KashtiraScareclawEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (Duel.Player != 0) return false;
            if (Duel.CurrentChain.Count > 0) return false;
            if (!ActivateLimit(Card.Id)) return false;
            activate_KashtiraScareclaw_1 = true;
            return true;
        }
        return false;

    }
}
