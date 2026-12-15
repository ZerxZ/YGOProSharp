namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // activate of Unveiling
    public bool UnveilingActivate()
    {
        if (Card.Location == CardLocation.Grave) return false;
        if (NegatedCheck(true)) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Hand)) return false;

        // LightningStorm check
        if (Bot.HasInHandOrInSpellZone(_CardId.LightningStorm))
        {
            int faceup_count = Bot.SpellZone.GetMatchingCardsCount(card => card.IsFaceup());
            faceup_count += Bot.MonsterZone.GetMatchingCardsCount(card => card.IsFaceup());
            if (faceup_count == 0 && LightningStormActivate())
            {
                return false;
            }
        }

        if (Bot.HasInHand(important_witchcraft))
        {
            AI.SelectCard(important_witchcraft);
            SelectSTPlace(null, true);
            ActivatedCards.Add(CardId.Unveiling);
            return true;
        }
        return false;
    }

    // activate of Scroll
    public bool ScrollActivate()
    {
        if (SpellNegatable() || Card.Location == CardLocation.Grave || Duel.Phase == DuelPhase.Main2)
        {
            return false;
        }
        if (Bot.MonsterZone.GetFirstMatchingCard(card => card.HasRace(CardRace.SpellCaster)) == null)
        {
            return false;
        }
        SelectSTPlace(null, true);
        return true;
    }

    // activate of MagiciansRestage
    public bool MagiciansRestageActivate()
    {
        // search
        if (Card.Location == CardLocation.Grave)
        {
            if (Enemy.SpellZone.GetFirstMatchingCard(card => card.IsFacedown()) != null)
            {
                AI.SelectCard(CardId.MagiciansLeftHand, CardId.MagicianRightHand);
            }
            else
            {
                AI.SelectCard(CardId.MagicianRightHand, CardId.MagiciansLeftHand);
            }
            return true;
        }

        if (SpellNegatable())
        {
            return false;
        }

        // find target
        if (CheckDiscardableSpellCount(Card) < 1) return false;
        int target = 0;
        int[] target_list = { CardId.Genni, CardId.Pittore, CardId.Potterie };
        foreach (int cardid in target_list)
        {
            if (!UseSSEffect.Contains(cardid) && Bot.HasInGraveyard(cardid))
            {
                target = cardid;
                break;
            }
        }
        if (target == 0) return false;
        if (CheckShouldNoMoreSpSummon(CardLocation.Grave)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            SelectSTPlace(null, true);
            return true;
        }
        AI.SelectCard(target);
        return true;
    }

    // activate of WitchcrafterBystreet
    public bool WitchcrafterBystreetActivate()
    {
        if (SpellNegatable() || Card.Location == CardLocation.Grave)
        {
            return false;
        }
        if (Bot.HasInSpellZone(CardId.WitchcrafterBystreet, true) || Bot.MonsterZone.GetFirstMatchingCard(card => card.HasSetcode(Witchcraft_setcode) && card.IsFaceup()) == null)
        {
            return false;
        }
        SelectSTPlace(null, true);
        return true;
    }
}
