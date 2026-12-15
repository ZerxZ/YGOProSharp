namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool DracobackTheDragonSteedBounce()
    {
        if (Card.Location != CardLocation.SpellZone)
            return false;
        ClientCard target = Util.GetProblematicEnemyCard(canBeTarget: true) ?? Util.GetBestEnemyCard(canBeTarget: true);
        if (target == null)
            return false;
        AI.SelectCard(target);
        return true;
    }

    private bool DracobackTheDragonSteedEquip()
    {
        if (Card.Location == CardLocation.SpellZone)
            return false;
        if (Card.Location == CardLocation.Grave)
            return true;
        if (Bot.HasInMonstersZone(CardId.BraveToken, faceUp: true))
        {
            AI.SelectCard(CardId.BraveToken);
            return true;
        }
        return false;
    }

    private bool RiteofAramesiaEffect()
    {
        AI.SelectYesNo(true);
        return true;
    }

    private bool WanderingGryphonRiderSummon()
    {
        if (Card.Location != CardLocation.Hand)
            return false;
        return Bot.HasInMonstersZone(CardId.BraveToken) || (Duel.Player == 0 && (Duel.LastChainPlayer == -1 || Bot.HasInSpellZone(CardId.JourneyOfDestiny)));
    }

    private bool JourneyOfDestinyActivate()
    {
        return Card.Location == CardLocation.Hand;
    }

    private bool JourneyOfDestinyEffect()
    {
        if (Card.Location == CardLocation.Hand)
            return false;
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.JourneyOfDestiny, 1))
        {
            // search equip to hand
            AI.SelectOption(0);
            return true;
        }

        bool searchRider = Bot.HasInDeck(CardId.WanderingGryphonRider) && Bot.GetHandCount() > 0 &&
            Bot.HasInMonstersZone(CardId.BraveToken);
        AI.SelectCard(searchRider ? CardId.WanderingGryphonRider : CardId.AquamancerOfTheSanctuary);
        if (!searchRider && Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.AquamancerOfTheSanctuary))
            AI.SelectNextCard(CardId.AquamancerOfTheSanctuary);
        else
            AI.SelectNextCard(GetHandCost());
        return true;
    }

    private bool AquamancerOfTheSanctuarySearchEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.Grave)
        {
            AI.SelectCard(CardLocation.Deck);
            return true;
        }
        if (ActivateDescription == Util.GetStringId(CardId.AquamancerOfTheSanctuary, 0))
        {
            // summon
            return false;
        }
        else
        {
            // search
            return !Bot.HasInHand(CardId.RiteofAramesia) && !Bot.HasInMonstersZone(CardId.BraveToken);
        }
    }

    private bool AquamancerOfTheSanctuarySummonEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.AquamancerOfTheSanctuary, 0))
        {
            // summon
            return Bot.GetMonsterCount() <= 3;
        }
        return false;
    }
}
