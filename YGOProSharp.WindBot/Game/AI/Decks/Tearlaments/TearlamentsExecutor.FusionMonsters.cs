namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    private bool TearlamentsKaleidoHeartEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            activate_TearlamentsKaleidoHeart_1 = true;
            return DestroyEnemyCard();
        }
        else
        {
            activate_TearlamentsKaleidoHeart_2 = true;
            return true;
        }
    }

    private bool TearlamentsRulkallosEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            activate_TearlamentsRulkallos_2 = true;
            SetSpSummon();
            return true;
        }
        else
        {
            if (Card.IsDisabled()) return false;
            return true;
        }
    }

    private bool TearlamentsKitkallosEffect_2()
    {
        if (Bot.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true)) return TearlamentsKitkallosEffect();
        return false;
    }

    private bool TearlamentsKitkallosEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.TearlamentsKitkallos, 1))
        {
            if (Card.IsDisabled()) return false;
            if (AllActivated() && !Bot.HasInGraveyard(CardId.TearlamentsKaleidoHeart)
                && !Bot.HasInGraveyard(CardId.TearlamentsRulkallos) && !Bot.HasInGraveyard(CardId.TearlamentsKitkallos))
                return false;
            SelectKitkallosFieldTarget();
            SelectKitkallosSummon();
            activate_TearlamentsKitkallos_2 = true;
            SetSpSummon();
            return true;
        }
        if (Card.Location == CardLocation.Grave)
        {
            if (AllActivated()) return false;
            activate_TearlamentsKitkallos_3 = true;
            return true;
        }
        if (Card.IsDisabled()) return false;
        if (!isYgoPro) pendingKitkallosSearch = true;
        activate_TearlamentsKitkallos_1 = true;
        return true;
    }

    private void SelectKitkallosFieldTarget()
    {
        if (Bot.HasInMonstersZone(CardId.ElShaddollWinda, true, false, true))
            AI.SelectCard(CardId.ElShaddollWinda);
        else if (Bot.HasInMonstersZone(CardId.TearlamentsKitkallos) && !activate_TearlamentsKitkallos_3 && !AllActivated())
            AI.SelectCard(CardId.TearlamentsKitkallos);
        else if (!activate_TearlamentsScheiren_2 && Bot.HasInMonstersZone(CardId.TearlamentsScheiren) && CanPlanFusion())
            AI.SelectCard(CardId.TearlamentsScheiren);
        else if (!activate_TearlamentsMerrli_2 && Bot.HasInMonstersZone(CardId.TearlamentsMerrli) && CanPlanFusion())
            AI.SelectCard(CardId.TearlamentsMerrli);
        else if (!activate_TearlamentsHavnis_2 && Bot.HasInMonstersZone(CardId.TearlamentsHavnis) && CanPlanFusion())
            AI.SelectCard(CardId.TearlamentsHavnis);
        else if (Bot.HasInMonstersZone(CardId.TearlamentsReinoheart) && !activate_TearlamentsReinoheart_1 && !AllActivated())
            AI.SelectCard(CardId.TearlamentsReinoheart);
        else if (Bot.HasInMonstersZone(CardId.Eva) && Bot.Graveyard.Count(card => card != null && card.HasAttribute(CardAttribute.Light) && card.HasRace(CardRace.Fairy)) > 0
            && (Bot.HasInDeck(CardId.HeraldofGreenLight) || Bot.HasInDeck(CardId.HeraldofOrangeLight)))
            AI.SelectCard(CardId.Eva);
        else if ((Bot.HasInExtra(CardId.TearlamentsRulkallos) && !Bot.HasInGraveyard(CardId.TearlamentsKitkallos))
            || (Bot.HasInExtra(CardId.PredaplantDragostapelia) && Bot.Graveyard.Count(card => card != null && card.HasType(CardType.Fusion)) <= 0))
            AI.SelectCard(CardId.TearlamentsKitkallos);
        else if (Bot.HasInMonstersZone(CardId.ShaddollDragon) && Enemy.GetSpellCount() > 0)
            AI.SelectCard(CardId.ShaddollDragon);
        else
        {
            List<ClientCard> mcards = GetZoneCards(CardLocation.MonsterZone, Bot);
            mcards.Sort(CardContainer.CompareCardAttack);
            AI.SelectCard(mcards);
        }
    }

    private void SelectKitkallosSummon()
    {
        if (!activate_TearlamentsKitkallos_1 && Bot.HasInGraveyard(CardId.TearlamentsKitkallos))
            AI.SelectNextCard(Bot.Graveyard.Where(c => c?.Id == CardId.TearlamentsKitkallos).ToList());
        if (!AllActivated())
        {
            if (!activate_TearlamentsMerrli_1 && TrySelectKitkallosStarter(CardId.TearlamentsMerrli)) return;
            if (!activate_TearlamentsReinoheart_1 && TrySelectKitkallosStarter(CardId.TearlamentsReinoheart)) return;
        }
        AI.SelectNextCard(CardId.TearlamentsKaleidoHeart, CardId.TearlamentsRulkallos, CardId.TearlamentsKitkallos);
    }

    private bool TrySelectKitkallosStarter(int id)
    {
        var zone = Bot.HasInGraveyard(id) ? Bot.Graveyard : Bot.HasInHand(id) ? Bot.Hand : null;
        if (zone == null) return false;
        AI.SelectNextCard(zone.Where(c => c?.Id == id).ToList());
        return true;
    }
}
