namespace WindBot.Game.AI.Decks;

internal partial class BE2025Executor
{
    private bool FieldSpellFromHandOnly()
    {
        if (Card.Location != CardLocation.Hand)
            return false;
        return true;
    }

    private bool MausoleumOfWhiteEff()
    {
        if (Bot.HasInMonstersZone(CardId.MaidenOfWhite) && Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon))
        {
            AI.SelectCard(CardId.MaidenOfWhite);
            return true;
        }
        else if (Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) && Bot.HasInGraveyard(CardId.MaidenOfWhite) &&
            !Bot.HasInHandOrInGraveyard(CardId.BlueEyesWhiteDragon) && !Bot.HasInHand(CardId.KaibamanTheLegend))
        {
            AI.SelectCard(CardId.SpiritWithEyesOfBlue);
            return true;
        }
        return false;
    }

    private bool TrueLightEff()
    {
        if (!DontSelfNG()) return false;
        bool maidenInGY = Bot.Graveyard.Any(c => c.Id == CardId.MaidenOfWhite);
        bool bewdInHandOrGY = Bot.HasInHand(new[] { CardId.BlueEyesWhiteDragon }) || Bot.Graveyard.Any(c => c.Id == CardId.BlueEyesWhiteDragon);

        if (!Bot.HasInHand(CardId.Wishes) && !useWishes && Duel.Player == 0 && Bot.HasInDeck(CardId.Wishes))
        {
            Logger.DebugWriteLine("TrueLight Search Wishes");
            AI.SelectOption(1);
            SelectSTPlace(null, true);
            AI.SelectCard(CardId.Wishes);
            return true;
        }
        if (useWishes && needBE && Duel.Player == 0 && Bot.HasInDeck(CardId.RoarOfTheBlueEyedDragons))
        {
            Logger.DebugWriteLine("TrueLight Search Roar");
            AI.SelectOption(1);
            SelectSTPlace(null, true);
            AI.SelectCard(CardId.RoarOfTheBlueEyedDragons);
            return true;
        }
        else if (Bot.HasInHandOrInGraveyard(CardId.BlueEyesWhiteDragon) && Bot.HasInMonstersZoneOrInGraveyard(CardId.MaidenOfWhite) &&
            Bot.HasInHand(CardId.SynchroRumble) && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
        {
            Logger.DebugWriteLine("TrueLight SSBE with rumble");
            AI.SelectOption(0);
            return true;
        }
        else if (Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon) && Bot.HasInDeck(CardId.MajestyOfTheWhiteDragons) &&
                 Bot.GetMonsterCount() >= 2 && Bot.HasInGraveyard(CardId.SpiritWithEyesOfBlue))
        {
            Logger.DebugWriteLine("TrueLight Search Majesty");
            AI.SelectOption(1);
            SelectSTPlace(null, true);
            AI.SelectCard(CardId.MajestyOfTheWhiteDragons);
            return true;
        }
        else if (needBE && Bot.HasInHandOrInGraveyard(CardId.BlueEyesWhiteDragon) && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
        {
            Logger.DebugWriteLine("TrueLight SSBE");
            AI.SelectOption(0);
            return true;
        }
        else if (Bot.HasInHandOrInGraveyard(CardId.BlueEyesWhiteDragon) && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) &&
                 Bot.HasInHandOrHasInMonstersZone(CardId.MaidenOfWhite) && !Bot.HasInGraveyard(CardId.MaidenOfWhite) &&
                 !Bot.HasInMonstersZone(CardId.BlueEyesWhiteDragon))
        {
            Logger.DebugWriteLine("TrueLight Emergency SSBE");
            AI.SelectOption(0);
            return true;
        }
        Logger.DebugWriteLine("TrueLight Do Nothing");
        return false;
    }

    private bool WishesEff()
    {
        if (ActivateDescription == Util.GetStringId(CardId.Wishes, 0))
        {
            var discard = PreferDiscard.Select(id => Bot.Hand.FirstOrDefault(c => c != null && c.Id == id)).FirstOrDefault(c => c != null);
            if (discard != null)
            {
                AI.SelectCard(discard); //1 Discard
            }
            //if not then use system default
            int st = 0;
            if (Bot.HasInDeck(CardId.UltimateFusion) && Bot.HasInSpellZone(CardId.TrueLight)) st = CardId.UltimateFusion;
            else if (Bot.HasInDeck(CardId.RoarOfTheBlueEyedDragons)) st = CardId.RoarOfTheBlueEyedDragons;
            else if (Bot.HasInDeck(CardId.MajestyOfTheWhiteDragons)) st = CardId.MajestyOfTheWhiteDragons;
            if (st == 0) return false;
            AI.SelectNextCard(st); //2 Select S/T
            int tuner = 0;
            if (Bot.HasInDeck(CardId.SageWithEyesOfBlue) && !nsSage && !Bot.HasInHand(CardId.SageWithEyesOfBlue)) tuner = CardId.SageWithEyesOfBlue;
            else if (Bot.HasInDeck(CardId.MaidenOfWhite) && !useMaidenSearch && !Bot.HasInHand(CardId.MaidenOfWhite)) tuner = CardId.MaidenOfWhite;
            else if (Bot.HasInDeck(CardId.KaibamanTheLegend) && normalSummon < 2) tuner = CardId.KaibamanTheLegend;
            else if (Bot.HasInDeck(CardId.EffectVeiler)) tuner = CardId.EffectVeiler;
            if (tuner == 0) return false;
            AI.SelectNextCard(tuner);//3 Select Tuner
            SelectSTPlace(null, true);
            useWishes = true;
            return true;
        }
        if (ActivateDescription == Util.GetStringId(CardId.Wishes, 1))
        {
            Logger.DebugWriteLine("Wishes GY");
            if (Card.Location != CardLocation.Grave) return false;
            ClientCard be = Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsFaceup() && c.IsCode(CardId.BlueEyesWhiteDragon));
            if (be == null) return false;
            if (Bot.GetSpellCount() >= 5) return false;
            if (Bot.HasInHandOrInSpellZone(CardId.UltimateFusion) && Bot.HasInExtra(CardId.BlueEyesUltimateDragon) && Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.KaibamanTheLegend))
            {
                Logger.DebugWriteLine("Magia");
                AI.SelectCard(CardId.BlueEyesWhiteDragon);
                AI.SelectNextCard(CardId.BlueEyesUltimateDragon);
            }
            else if (!Bot.HasInHandOrInSpellZone(CardId.UltimateFusion) && Bot.HasInExtra(CardId.NeoBlueEyesUltimateDragon))
            {
                Logger.DebugWriteLine("No Magia");
                AI.SelectCard(CardId.BlueEyesWhiteDragon);
                AI.SelectNextCard(CardId.NeoBlueEyesUltimateDragon);
            }
            else
            {
                return false;
            }
            return true;
        }
        return false;
    }
}
