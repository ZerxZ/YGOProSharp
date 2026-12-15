namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // activate of Schmietta
    public bool SchmiettaActivate()
    {
        if (Card.Location != CardLocation.Grave) return false;
        if (NegatedCheck(false)) return false;
        // spell check
        bool can_recycle = !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Deck) && Bot.MonsterZone.GetFirstMatchingCard(
            card => card.IsFaceup() && card.HasSetcode(Witchcraft_setcode) && card.Id != CardId.GolemAruru
            ) != null;
        if (can_recycle)
        {
            int[] spell_checklist = { CardId.WitchcrafterBystreet, CardId.Holiday, CardId.Creation, CardId.Draping, CardId.Scroll, CardId.Unveiling, CardId.Collaboration };
            foreach (int cardid in spell_checklist)
            {
                if (Bot.HasInDeck(cardid) && !Bot.HasInHandOrInSpellZone(cardid) && !Bot.HasInGraveyard(cardid) && !ActivatedCards.Contains(cardid))
                {
                    AI.SelectCard(cardid);
                    ActivatedCards.Add(CardId.Schmietta);
                    return true;
                }
            }
        }

        if (!DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
        {
            bool can_find_Holiday = Bot.HasInHandOrInSpellZone(CardId.Holiday) || (can_recycle && Bot.HasInGraveyard(CardId.Holiday) && !ActivatedCards.Contains(CardId.Holiday));
            // monster check
            if (Bot.HasInHand(important_witchcraft) && !Bot.HasInGraveyard(CardId.Pittore) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand)
                && !ActivatedCards.Contains(CardId.Pittore) && Bot.HasInDeck(CardId.Pittore) && can_find_Holiday)
            {
                AI.SelectCard(CardId.Pittore);
                ActivatedCards.Add(CardId.Schmietta);
                return true;
            }

            // ss check
            if (Bot.HasInHand(CardId.Holiday) && !ActivatedCards.Contains(CardId.Holiday) && !Bot.HasInGraveyard(important_witchcraft))
            {
                AI.SelectCard(important_witchcraft);
                ActivatedCards.Add(CardId.Schmietta);
                return true;
            }
        }

        // copy check
        if (!ActivatedCards.Contains(CardId.Genni))
        {
            int has_Genni = Bot.HasInGraveyard(CardId.Genni) ? 1 : 0;
            int has_Holiday = Bot.HasInGraveyard(CardId.Holiday) ? 1 : 0;
            int has_important = Bot.HasInGraveyard(important_witchcraft) ? 1 : 0;
            // lack one of them
            if (has_Genni + has_Holiday + has_important == 2)
            {
                if (has_Genni == 0 && Bot.HasInDeck(CardId.Genni) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
                {
                    AI.SelectCard(CardId.Genni);
                    ActivatedCards.Add(CardId.Schmietta);
                    return true;
                }
                if (has_Holiday == 0 && Bot.HasInDeck(CardId.Holiday) && !DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Deck))
                {
                    AI.SelectCard(CardId.Holiday);
                    ActivatedCards.Add(CardId.Schmietta);
                    return true;
                }
                if (has_important == 0 && Bot.HasInDeck(important_witchcraft) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
                {
                    AI.SelectCard(important_witchcraft);
                    ActivatedCards.Add(CardId.Schmietta);
                    return true;
                }
            }
        }

        // Pittore check
        if (!ActivatedCards.Contains(CardId.Pittore) && !Bot.HasInGraveyard(CardId.Pittore)
            && Bot.HasInDeck(CardId.Pittore) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Deck))
        {
            if (PittoreActivate())
            {
                AI.SelectCard(CardId.Pittore);
                ActivatedCards.Add(CardId.Schmietta);
                return true;
            }
        }

        // trap check
        if (Bot.GetCardCountInDeck(CardId.Masterpiece) >= 2 && !Bot.HasInGraveyard(CardId.Masterpiece)
            && !DefaultCheckWhetherBotWillBeBanished(CardType.Trap, CardLocation.Deck))
        {
            AI.SelectCard(CardId.Masterpiece);
            ActivatedCards.Add(CardId.Schmietta);
            return true;
        }

        return false;
    }

    // activate of Pittore
    public bool PittoreActivate()
    {
        if (Card.Location != CardLocation.Grave) return false;
        if (NegatedCheck(false)) return false;
        if (Bot.Hand.GetFirstMatchingCard(card => card.HasSetcode(Witchcraft_setcode)) == null) return false;

        // discard advance
        if (Bot.Hand.GetFirstMatchingCard(card => !DefaultCheckWhetherBotWillBeBanished(card) && (card.Id == CardId.MadameVerre || card.Id == CardId.Haine)) != null)
        {
            AI.SelectCard(CardId.MadameVerre, CardId.Haine);
            ActivatedCards.Add(CardId.Pittore);
            return true;
        }

        // spell check
        if (!DefaultCheckWhetherBotWillBeBanished(CardType.Spell, CardLocation.Hand))
        {
            int[] spell_checklist = { CardId.Scroll, CardId.Unveiling, CardId.Collaboration, CardId.Draping, CardId.WitchcrafterBystreet, CardId.Holiday, CardId.Creation };
            foreach (int cardid in spell_checklist)
            {
                if (Bot.HasInHand(cardid) && !ActivatedCards.Contains(cardid))
                {
                    AI.SelectCard(cardid);
                    ActivatedCards.Add(CardId.Pittore);
                    return true;
                }
            }
        }

        // monster check
        if (!DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Hand))
        {
            if ((Bot.HasInHand(CardId.Schmietta) && !ActivatedCards.Contains(CardId.Schmietta))
                || Bot.Hand.GetMatchingCardsCount(card => card.HasSetcode(Witchcraft_setcode) && card.Level <= 4) >= 2)
            {
                int[] monster_checklist = { CardId.Schmietta, CardId.Pittore, CardId.Genni, CardId.Potterie };
                foreach (int cardid in monster_checklist)
                {
                    if (Bot.HasInHand(cardid))
                    {
                        AI.SelectCard(cardid);
                        ActivatedCards.Add(CardId.Pittore);
                        return true;
                    }
                }
            }
        }

        return false;
    }
}
