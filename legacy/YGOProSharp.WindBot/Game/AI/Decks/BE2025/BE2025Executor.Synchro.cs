namespace WindBot.Game.AI.Decks;

internal partial class BE2025Executor
{
    private bool BlueEyesSpiritDragonEffect()
    {
        if (!DontSelfNG()) return false;
        ChainInfo currentChain = Duel.GetCurrentSolvingChainInfo();
        if ((ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.BlueEyesSpiritDragon, 0)) &&
            ((Duel.LastChainPlayer == 1) || (Duel.LastChainPlayer == 0 && currentChain != null && currentChain.IsActivateCode(CardId.TrueLight))))
        {
            Logger.DebugWriteLine("Spirit 1 negate");
            return true;
        }
        else if (Duel.Player == 1 && Util.IsChainTarget(Card))
        {
            Logger.DebugWriteLine("Spirit 2");
            AI.SelectCard(CardId.BlueEyesUltimateSpiritDragon);
            return true;
        }
        else if (Duel.Player == 1 && Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) &&
                 Bot.HasInMonstersZone(CardId.StardustSifrDivineDragon) &&
                 (Duel.Phase == DuelPhase.Standby || Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.End))

        {
            Logger.DebugWriteLine("Spirit 3");
            AI.SelectCard(CardId.CrimsonDragon);
            return true;
        }
        else if (Duel.Player == 0 && !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) && Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
        {
            Logger.DebugWriteLine("Spirit 4");
            AI.SelectCard(CardId.BlueEyesUltimateSpiritDragon);
            return true;
        }
        else if (Duel.Player == 0 && !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) &&
                 (Bot.HasInGraveyard(CardId.MaidenOfWhite) || Bot.HasInGraveyard(CardId.SageWithEyesOfBlue) || Bot.HasInGraveyard(CardId.EffectVeiler)))
        {
            Logger.DebugWriteLine("Spirit 5");
            AI.SelectCard(CardId.CrimsonDragon);
            return true;
        }
        else if (Duel.Player == 0 && Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon) && !Bot.HasInMonstersZone(CardId.StardustSifrDivineDragon))
        {
            Logger.DebugWriteLine("Spirit 6");
            AI.SelectCard(CardId.CrimsonDragon);
            return true;
        }
        else
        {
            if (Util.IsChainTarget(Card))
            {
                Logger.DebugWriteLine("Spirit 7");
                AI.SelectCard(CardId.BlueEyesUltimateSpiritDragon);
                return true;
            }
            return false;
        }
    }

    private bool CrimsonDragonEffect()
    {
        ClientCard target = Bot.MonsterZone.Concat(Enemy.MonsterZone).FirstOrDefault(c => c != null && c.HasType(CardType.Synchro) && c.Level == 12);

        if (ActivateDescription == -1)
        {
            return true;
        }
        else if (target != null && !Bot.HasInMonstersZone(CardId.StardustSifrDivineDragon))
        {
            AI.SelectCard(target);
            AI.SelectNextCard(CardId.StardustSifrDivineDragon);
            return true;
        }
        else if (target != null && !Bot.HasInMonstersZone(CardId.CosmicBlazar))
        {
            AI.SelectCard(target);
            AI.SelectNextCard(CardId.CosmicBlazar);
            return true;
        }
        else if (target != null && !Bot.HasInMonstersZone(CardId.BlueEyesUltimateSpiritDragon))
        {
            AI.SelectCard(target);
            AI.SelectNextCard(CardId.BlueEyesUltimateSpiritDragon);
            return true;
        }
        else if (target == null)
        {
            return false;
        }
        else
        {
            return false;
        }
    }

    private bool BlueEyesSpiritDragonSummon()
    {
        if (Duel.Phase == DuelPhase.Main1)
        {
            if (Duel.Turn == 1)
            {
                AI.SelectPosition(CardPosition.FaceUpDefence);
                needBE = false;
                return true;
            }
            else
            {
                needBE = false;
                return true;
            }
        }
        if (Duel.Phase == DuelPhase.Main2)
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            needBE = false;
            return true;
        }
        if (useWishes && (
            Bot.HasInMonstersZone(CardId.EffectVeiler) ||
            Bot.HasInMonstersZone(CardId.SageWithEyesOfBlue) ||
            //(Bot.HasInMonstersZone(CardId.KaibamanTheLegend) && ) ||
            Bot.HasInMonstersZoneOrInGraveyard(CardId.MaidenOfWhite)

            ))
        {
            needBE = true;
        }
        return false;
    }
}
