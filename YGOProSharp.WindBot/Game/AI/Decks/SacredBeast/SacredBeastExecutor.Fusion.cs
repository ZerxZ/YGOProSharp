namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool Orchestrator_Field_ReviveRouteTarget()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (CheckWhetherNegated()) return false;
        if (!HasFreeMonsterZone()) return false;

        int target = 0;
        if (IsMartyrNegatedOrInterrupted() && Bot.Graveyard.Any(c => c != null && c.IsCode(CardId.MartyrOfTheSacredBeasts)))
            target = CardId.MartyrOfTheSacredBeasts;
        else if (Bot.Graveyard.Any(c => c != null && c.IsCode(CardId.RavielSacredBeastOfEndlessEternity)))
            target = CardId.RavielSacredBeastOfEndlessEternity;
        else if (Bot.Graveyard.Any(c => c != null && c.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe)))
            target = CardId.HamonSacredBeastOfSinfulCatastrophe;
        else if (Bot.Graveyard.Any(c => c != null && c.IsCode(CardId.UriaSacredBeastOfCataclysmicFire)))
            target = CardId.UriaSacredBeastOfCataclysmicFire;
        else if (HasSacredBeastInHand())
            target = SacredBeastMonsterPriority().FirstOrDefault(id => Bot.HasInHand(id));

        if (target == 0) return false;

        ClientCard discard = GetBestDiscardCost(new int[] { CardId.UriaSacredBeastOfCataclysmicFire, target });
        if (discard == null) return false;

        AI.SelectCard(discard);
        AI.SelectNextCard(target);
        useOchestFromField = true;
        return true;
    }

    private bool HasSacredBeastInHand()
    {
        return Bot.Hand.Any(IsSacredBeastMonster);
    }

    private bool IsSacredBeastMonster(ClientCard card)
    {
        return card != null && card.HasSetcode(SetcodeSacredBeast);
    }

    private int[] SacredBeastMonsterPriority()
    {
        return new int[]
        {
            CardId.HamonSacredBeastOfSinfulCatastrophe,
            CardId.RavielSacredBeastOfEndlessEternity,
            CardId.UriaSacredBeastOfCataclysmicFire,
            CardId.MartyrOfTheSacredBeasts
        };
    }

    private bool Orchestrator_GY_ReviveLevel10()
    {
        if (Card.Location != CardLocation.Grave) return false;
        if (!HasFreeMonsterZone()) return false;

        if (useHamonSearchEffectAlready)
        {

            if (!Bot.HasInMonstersZone(CardId.RavielSacredBeastOfEndlessEternity) && Bot.Graveyard.Any(c => c != null && c.IsCode(CardId.RavielSacredBeastOfEndlessEternity)))
            {
                AI.SelectCard(CardId.RavielSacredBeastOfEndlessEternity);
                //useOchestFromGY = true;
                return true;
            }

            if (!Bot.HasInMonstersZone(CardId.HamonSacredBeastOfSinfulCatastrophe) && Bot.Graveyard.Any(c => c != null && c.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe)))
            {
                AI.SelectCard(CardId.HamonSacredBeastOfSinfulCatastrophe);
                //useOchestFromGY = true;
                return true;
            }
        }

        return false;
    }

    private bool HeavyPolymerizationActivate()
    {
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;

        int enemyMonsterCount = Enemy.GetMonsterCount();

        if (enemyMonsterCount < 2) return false;

        if (Card.Location == CardLocation.Hand)
        {
            SelectSTPlace(null, true);
        }

        int zeroExtraCount = CountInExtraDeck(CardId.SuperVehicroidMobileBase) + CountInExtraDeck(CardId.SaintAzamina);

        if (zeroExtraCount < 2) return false;

        if (CountInExtraDeck(CardId.PhantasmalSacredBeastsOfChaos) <= 0)
            return false;

        return true;
    }

    private int CountInExtraDeck(int id)
    {
        return Bot.ExtraDeck.Count(c => c != null && c.IsCode(id));
    }

    private int HeavyPolyOwnMaterialScore(ClientCard card)
    {
        if (card == null) return 9999;

        if (card.IsCode(CardId.UriaSacredBeastOfCataclysmicFire)) return 100;
        if (card.IsCode(CardId.RavielSacredBeastOfEndlessEternity)) return 10;
        if (card.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe)) return 20;

        return 50;
    }
}
