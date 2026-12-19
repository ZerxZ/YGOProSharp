namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    private bool MartyrSummon()
    {
        if ((Bot.HasInHand(CardId.HamonSacredBeastOfSinfulCatastrophe) ||
            Bot.HasInHand(CardId.RavielSacredBeastOfEndlessEternity) ||
            Bot.HasInHand(CardId.UriaSacredBeastOfCataclysmicFire))
            && !Bot.HasInMonstersZone(CardId.MartyrOfTheSacredBeasts)
            && Bot.GetMonstersInMainZone().Count <= 2)
        {
            normalSummon = true;
            return true;
        }
        return false;
    }

    private bool Uria_Field_DestroyST()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (CheckWhetherNegated(true, false, CardType.Monster)) return false;
        if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer != 1) return false;

        List<ClientCard> targets = Enemy.GetSpells()
            .Where(c => c != null
                && CheckCanBeTargeted(c, true, CardType.Monster)
                && !currentDestroyCardList.Contains(c)
                && !notToDestroySpellTrap.Contains(c.Id))
            .ToList();

        if (targets.Count == 0) return false;

        ClientCard target =
            targets.FirstOrDefault(c => c.IsFaceup() && c.IsFloodgate())
            ?? targets.FirstOrDefault(c => c.IsFaceup()
                && c.HasType(CardType.Continuous | CardType.Field | CardType.Pendulum | CardType.Equip))
            ?? targets.FirstOrDefault(c => enemyPlaceThisTurn.Contains(c))
            ?? targets.FirstOrDefault(c => c.IsFacedown())
            ?? targets.FirstOrDefault();

        if (target == null) return false;

        AI.SelectCard(target);
        currentDestroyCardList.Add(target);
        return true;
    }

    private bool Martyr_OnSummon_Place()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (CheckWhetherNegated()) return false;

        if (!(ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.MartyrOfTheSacredBeasts, 0)))
            return false;

        if (Bot.GetSpellCount() >= 3) return false;

        int target = 0;

        if (Duel.Player == 1)
        {
            if (!Bot.HasInSpellZone(CardId.DivineAbyssOfTheSacredBeast)
                && Bot.HasInDeck(CardId.DivineAbyssOfTheSacredBeast))
            {
                target = CardId.DivineAbyssOfTheSacredBeast;
            }
        }
        if (target == 0 && Duel.Player == 0)
        {
            if (Bot.HasInDeck(CardId.SkyfireOfTheSacredBeast))
                target = CardId.SkyfireOfTheSacredBeast;
        }

        if (target == 0) return false;

        AI.SelectCard(target);
        return true;
    }

    private bool Skyfire_Field_Place2RevealPlaceParadise()
    {
        if (!Bot.HasInHand(CardId.HamonSacredBeastOfSinfulCatastrophe) &&
            !Bot.HasInHand(CardId.RavielSacredBeastOfEndlessEternity) &&
            !Bot.HasInHand(CardId.UriaSacredBeastOfCataclysmicFire)) return false;
        if (Card.Location != CardLocation.SpellZone) return false;
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;
        if (Duel.Player != 0) return false;
        if (Duel.Phase != DuelPhase.Main1 && Duel.Phase != DuelPhase.Main2) return false;
        int revealTarget = PickSkyfireRevealTarget();
        if (revealTarget == 0) return false;
        if (CountAccessibleSkyfireCopiesForEffect() < 2) return false;

        AI.SelectCard(new[]
        {
            CardId.SkyfireOfTheSacredBeast,
            CardId.SkyfireOfTheSacredBeast
        });
        AI.SelectNextCard(revealTarget);

        if (Bot.HasInDeck(CardId.FallenParadiseOfTheSacredBeasts))
            AI.SelectNextCard(CardId.FallenParadiseOfTheSacredBeasts);

        return true;
    }

    private int CountAccessibleSkyfireCopiesForEffect()
    {
        int count = Bot.GetCardCountInDeck(CardId.SkyfireOfTheSacredBeast);
        count += Bot.Hand.Count(c => c != null && c.IsCode(CardId.SkyfireOfTheSacredBeast));
        count += Bot.Graveyard.Count(c => c != null && c.IsCode(CardId.SkyfireOfTheSacredBeast));
        return count;
    }

    private int PickSkyfireRevealTarget()
    {
        if (Bot.HasInHand(CardId.RavielSacredBeastOfEndlessEternity))
            return CardId.RavielSacredBeastOfEndlessEternity;

        if (Bot.HasInHand(CardId.HamonSacredBeastOfSinfulCatastrophe))
            return CardId.HamonSacredBeastOfSinfulCatastrophe;

        if (Bot.HasInHand(CardId.UriaSacredBeastOfCataclysmicFire))
            return CardId.UriaSacredBeastOfCataclysmicFire;

        return 0;
    }

    private bool Skyfire_GY_EndPhaseRecovery()
    {
        if (Card.Location != CardLocation.Grave) return false;
        if (Duel.Player != 1 || Duel.Phase != DuelPhase.End) return false;
        SelectSTPlace(null, true);
        return true;
    }

    private bool FallenParadise_Field_Draw2AfterSetup()
    {
        if (Card.Location != CardLocation.SpellZone) return false;
        if (CheckWhetherNegated(true, true, CardType.Spell)) return false;

        int drawDesc = Util.GetStringId(CardId.FallenParadiseOfTheSacredBeasts, 1);
        if (ActivateDescription != drawDesc) return false;

        if (!Bot.HasInMonstersZone(CardId.HamonSacredBeastOfSinfulCatastrophe)
            && !Bot.HasInMonstersZone(CardId.RavielSacredBeastOfEndlessEternity)
            && !Bot.HasInMonstersZone(CardId.UriaSacredBeastOfCataclysmicFire))
        {
            return false;
        }

        return true;
    }
}
