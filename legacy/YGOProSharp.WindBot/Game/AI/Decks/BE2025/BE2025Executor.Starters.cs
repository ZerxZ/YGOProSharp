namespace WindBot.Game.AI.Decks;

internal partial class BE2025Executor
{
    private bool Repos()
    {
        bool enemyBetter = Util.IsAllEnemyBetter(true);

        if (Card.IsAttack() && enemyBetter)
            return true;
        if (Card.IsFacedown())
            return true;
        if (Card.IsDefense() && !enemyBetter && Card.Attack >= Card.Defense)
            return true;
        if (Card.IsDefense() && Card.IsCode(CardId.BlueEyesSpiritDragon, CardId.StardustSifrDivineDragon, CardId.BlueEyesUltimateSpiritDragon, CardId.CosmicBlazar))
            return true;
        if (Card.IsAttack() && Card.IsCode(CardId.SageWithEyesOfBlue, CardId.KaibamanTheLegend, CardId.MaidenOfWhite))
            return true;
        return false;
    }

    private bool DontSelfNG() { return Duel.LastChainPlayer != 0; }

    private bool MaidenSearch()
    {
        if (ActivateDescription != Util.GetStringId(CardId.MaidenOfWhite, 0))
        {
            return false;
        }
        if (Card.Location != CardLocation.Hand && !Bot.HasInSpellZone(CardId.TrueLight) && !Bot.HasInBanished(CardId.TrueLight))
        {
            SelectSTPlace(null, true);
            useMaidenSearch = true;
            return true;
        }
        else if (Card.Location != CardLocation.MonsterZone && !Bot.HasInSpellZone(CardId.TrueLight) && !Bot.HasInBanished(CardId.TrueLight))
        {
            SelectSTPlace(null, true);
            useMaidenSearch = true;
            return true;
        }
        else
        {
            return false;
        }
    }

    private bool MaidenGY()
    {
        if (Card.Location == CardLocation.Grave)
        {
            SSMaiden = true;
            return true;
        }
        else return false;
    }

    private bool DeepEyes()
    {
        if (Card.Location != CardLocation.Hand) return false;
        if (useDeepEyes) return false;

        if (!Bot.HasInHand(CardId.MaidenOfWhite) && !useMaidenSearch && Bot.HasInDeck(CardId.MaidenOfWhite))
        {
            AI.SelectCard(CardId.MaidenOfWhite);
            useDeepEyes = true;
            return true;
        }
        else if (!Bot.HasInHand(CardId.SageWithEyesOfBlue) && !nsSage && Bot.HasInDeck(CardId.SageWithEyesOfBlue))
        {
            AI.SelectCard(CardId.SageWithEyesOfBlue);
            useDeepEyes = true;
            return true;
        }
        else if (!Bot.HasInHand(CardId.KaibamanTheLegend) && normalSummon < 2 && nsSage && Bot.HasInDeck(CardId.KaibamanTheLegend))
        {
            AI.SelectCard(CardId.KaibamanTheLegend);
            useDeepEyes = true;
            return true;
        }
        else if (Bot.HasInDeck(CardId.EffectVeiler))
        {
            AI.SelectCard(CardId.EffectVeiler);
            useDeepEyes = true;
            return true;
        }
        else
        {
            return false;
        }
    }

    private bool MaidenRebornEff()
    {
        if (ActivateDescription != Util.GetStringId(CardId.MaidenOfWhite, 2))
            return false;

        if (Card.Location != CardLocation.MonsterZone) return false;
        if (Bot.GetMonsterCount() >= 5) return false;

        var gy = Bot.Graveyard.ToList();

        var be = gy.FirstOrDefault(c => c.IsCode(CardId.BlueEyesWhiteDragon));

        var tuner = gy.FirstOrDefault(c =>
            c.Level == 1 && c.IsTuner() && c.HasAttribute(CardAttribute.Light)
        );

        if (be == null && tuner == null) return false;

        if (!Bot.HasInMonstersZone(CardId.BlueEyesWhiteDragon))
            AI.SelectCard(be ?? tuner);
        else
            AI.SelectCard(tuner ?? be);
        maidenRebornThisTurn = true;
        return true;
    }

    private bool SageWithEyesOfBlueSummon()
    {
        if (Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) || Bot.HasInMonstersZone(CardId.SageWithEyesOfBlue))
        {
            return false;
        }
        if ((Duel.Turn == 1 || Duel.Turn == 2) && Duel.Player == 0)
        {
            normalSummon += 1;
            nsSage = true;
            return true;
        }
        else if (Duel.Turn > 2 && Duel.Player == 0 && (Bot.HasInDeck(CardId.KaibamanTheLegend) || Bot.HasInDeck(CardId.EffectVeiler)))
        {
            normalSummon += 1;
            nsSage = true;
            return true;
        }
        else
        { return false; }
    }

    private bool KaibamanTheLegendSummon()
    {
        /*if (Bot.HasInSpellZone(CardId.MausoleumOfWhite) && normalSummon < 2)
        {
            normalSummon += 1;
            return true;
        }
        return false;*/
        normalSummon += 1;
        return true;
    }

    private bool KaibamanTheLegend()
    {
        if (Card.Location == CardLocation.MonsterZone) { return true; }
        else if (Card.Location == CardLocation.Grave)
        {
            if (!Bot.HasInSpellZone(CardId.TrueLight) && !Bot.HasInGraveyard(CardId.MaidenOfWhite) && useDeepEyes == false && Bot.HasInDeck(CardId.DeepEyes))
            {
                AI.SelectCard(CardId.DeepEyes);
                return true;
            }
            else if (!Bot.HasInHand(CardId.BlueEyesChaosMAXDragon) && !Bot.HasInGraveyard(CardId.BlueEyesChaosMAXDragon) &&
                     Bot.HasInDeck(CardId.BlueEyesChaosMAXDragon) && !Bot.HasInMonstersZone(CardId.DragonMasterMagia) &&
                     Bot.HasInGraveyard(CardId.BlueEyesUltimateDragon))
            {
                AI.SelectCard(CardId.BlueEyesChaosMAXDragon);
                return true;
            }
            if (useDeepEyes == false && Bot.HasInDeck(CardId.DeepEyes))
            {
                AI.SelectCard(CardId.DeepEyes);
                return true;
            }
            else if (!Bot.HasInHand(CardId.BlueEyesJetDragon) && !Bot.HasInGraveyard(CardId.BlueEyesJetDragon) && Bot.HasInDeck(CardId.BlueEyesJetDragon))
            {
                AI.SelectCard(CardId.BlueEyesJetDragon);
                return true;
            }
            else
            {
                return false;
            }
        }
        else
        {
            return false;
        }
    }

    private bool SageWithEyesOfBlueEffect()
    {
        if (Card.Location == CardLocation.Hand) return false;
        if (!useMaidenSearch && Bot.HasInDeck(CardId.MaidenOfWhite))
        {
            Logger.DebugWriteLine("Sage > Maiden");
            AI.SelectCard(CardId.MaidenOfWhite);
        }
        else if (normalSummon < 2 && Bot.HasInDeck(CardId.KaibamanTheLegend))
        {
            Logger.DebugWriteLine("Sage > Kaiba");
            AI.SelectCard(CardId.KaibamanTheLegend);
        }
        else if (Bot.HasInDeck(CardId.EffectVeiler))
        {
            Logger.DebugWriteLine("Sage > Veiler");
            AI.SelectCard(CardId.EffectVeiler);
        }
        else
        {
            Logger.DebugWriteLine("Sage x");
            return false;
        }
        return true;
    }

    private bool SageWithEyesOfBlueEffectInHand()
    {
        if (Card.Location != CardLocation.Hand)
        {
            return false;
        }
        if (!Bot.HasInMonstersZone(new[]
            {
                CardId.MaidenOfWhite,
                CardId.SpiritWithEyesOfBlue,
                CardId.DeepEyes
            }))
        {
            return false;
        }
        AI.SelectCard(CardId.MaidenOfWhite, CardId.SpiritWithEyesOfBlue, CardId.DeepEyes);
        if (Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon))
        {
            AI.SelectNextCard(CardId.BlueEyesJetDragon);
        }
        else
        {
            AI.SelectNextCard(CardId.BlueEyesWhiteDragon);
        }
        return true;
    }
}
