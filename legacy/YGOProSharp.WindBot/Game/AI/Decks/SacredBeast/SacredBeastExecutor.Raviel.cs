namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool ThunderDragonColossusSummon()
    {
        if (!useHamonSearchEffectAlready) return false;
        if (!useOchestFromField) return false;

        ClientCard orchest = Bot.GetMonsters()
            .FirstOrDefault(c => c != null
                && c.IsFaceup()
                && c.IsCode(CardId.TheOrchestratorOfTheSacredBeasts));

        if (orchest == null) return false;

        resolvingColossusSummon = true;

        AI.SelectMaterials(new List<ClientCard> { orchest });
        return true;
    }

    private bool Raviel_Hand_SearchUria()
    {
        if (useRaviel) return false;
        if (Card.Location != CardLocation.Hand) return false;
        if (!Bot.HasInHand(CardId.UriaSacredBeastOfCataclysmicFire) &&
            Bot.HasInDeck(CardId.UriaSacredBeastOfCataclysmicFire) &&
            useHamonSearchEffectAlready
            )
        {
            AI.SelectCard(CardId.UriaSacredBeastOfCataclysmicFire);
            AI.SelectNextCard(CardId.RavielSacredBeastOfEndlessEternity);
            useRaviel = true;
            return true;
        }
        else if (!Bot.HasInHand(CardId.HamonSacredBeastOfSinfulCatastrophe) &&
            Bot.HasInDeck(CardId.HamonSacredBeastOfSinfulCatastrophe) &&
            !useHamonSearchEffectAlready
            )
        {
            AI.SelectCard(CardId.HamonSacredBeastOfSinfulCatastrophe);
            AI.SelectNextCard(CardId.RavielSacredBeastOfEndlessEternity);
            useRaviel = true;
            return true;
        }
        else if (useHamonSearchEffectAlready &&
                  !normalSummon &&
                  !Bot.HasInHand(CardId.MartyrOfTheSacredBeasts) &&
                  Bot.HasInDeck(CardId.MartyrOfTheSacredBeasts) &&
                  HasOtherSacredBeastInHandForRavielCost())
        {
            AI.SelectCard(CardId.MartyrOfTheSacredBeasts);
            AI.SelectNextCard(CardId.RavielSacredBeastOfEndlessEternity);
            useRaviel = true;
            return true;
        }
        else
        {
            return false;
        }
    }

    private bool HasOtherSacredBeastInHandForRavielCost()
    {
        return Bot.Hand.Any(c => c != null
            && !ReferenceEquals(c, Card)
            && (
                c.IsCode(CardId.RavielSacredBeastOfEndlessEternity)
                || c.IsCode(CardId.HamonSacredBeastOfSinfulCatastrophe)
                || c.IsCode(CardId.UriaSacredBeastOfCataclysmicFire)
            ));
    }

    private bool Raviel_Field_BoardWipeOnlyWithMartyr2()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (CheckWhetherNegated(true, false, CardType.Monster)) return false;

        int wipeDesc = Util.GetStringId(CardId.RavielSacredBeastOfEndlessEternity, 1);
        if (ActivateDescription != wipeDesc && ActivateDescription != -1) return false;

        if (Enemy.GetMonsterCount() <= 0) return false;

        if (CountFaceupMartyrOnField() < 2) return false;

        return true;
    }

    private bool Martyr_GY_EndPhaseRecovery()
    {
        if (Card.Location != CardLocation.Grave) return false;
        if (Duel.Player != 1 || Duel.Phase != DuelPhase.End) return false;
        return true;
    }

    private bool Uria_Hand_SearchDestructionChant()
    {
        if (Card.Location != CardLocation.Hand) return false;
        if (!Bot.HasInDeck(CardId.DestructionChantOfTheSacredBeast)) return false;

        ClientCard discard = GetBestDiscardCost(new int[]
        {
            CardId.UriaSacredBeastOfCataclysmicFire,
            CardId.DestructionChantOfTheSacredBeast
        });
        if (discard == null) return false;

        AI.SelectCard(CardId.DestructionChantOfTheSacredBeast);
        AI.SelectNextCard(discard);
        return true;
    }

    private bool Martyr_Field_SummonTwoMartyr()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (CheckWhetherNegated()) return false;

        if (ActivateDescription != Util.GetStringId(CardId.MartyrOfTheSacredBeasts, 1)) return false;
        if (Bot.GetMonstersInMainZone().Count(c => c != null) >= 3) return false;
        if (Bot.GetCardCountInDeck(CardId.MartyrOfTheSacredBeasts) + Bot.Graveyard.Count(c => c != null && c.IsCode(CardId.MartyrOfTheSacredBeasts)) < 2) return false;

        AI.SelectCard(new[] { CardId.MartyrOfTheSacredBeasts, CardId.MartyrOfTheSacredBeasts });
        Martyrx3 = true;
        return true;
    }

    private bool Skyfire_Hand_ActivateCardOnly()
    {
        if (Card.Location != CardLocation.Hand) return false;
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Bot.HasInSpellZone(CardId.SkyfireOfTheSacredBeast, true)) return false;
        if (PickSkyfireRevealTarget() == 0) return false;

        SelectSTPlace(null, true);
        return true;
    }
}
