namespace WindBot.Game.AI.Decks;

internal partial class BE2025Executor
{
    private bool SpSpiritWithEyesOfBlue()
    {
        if (Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue) || ActivateSpiritWithEyesOfBlue == true)
        {
            return false;
        }
        return true;
    }

    private bool SpiritWithEyesOfBluEffect()
    {
        if (ActivateDescription == -1)
        {
            Logger.DebugWriteLine("Link1 on Summon");
            if (!Bot.HasInDeck(CardId.MausoleumOfWhite))
                return false;
            AI.SelectOption(0);
            return true;
        }
        if (ActivateDescription == Util.GetStringId(CardId.SpiritWithEyesOfBlue, 2))
        {
            ActivateSpiritWithEyesOfBlue = true;
            Logger.DebugWriteLine("Link1 Active");
            if (Bot.GetMonsterCount() >= 5) return false;
            ClientCard pick = null;
            if (Bot.HasInGraveyard(CardId.BlueEyesWhiteDragon))
            {
                var c = Bot.Graveyard.FirstOrDefault(x => x != null && x.IsCode(CardId.BlueEyesWhiteDragon));
                if (c != null) pick = c;
            }
            else if (Bot.HasInHand(CardId.BlueEyesWhiteDragon) && Bot.HasInGraveyard(CardId.KaibamanTheLegend))
            {
                var c = Bot.Hand.FirstOrDefault(x => x != null && x.IsCode(CardId.BlueEyesWhiteDragon));
                if (c != null) pick = c;
            }
            if (pick == null) return false;
            AI.SelectCard(pick);
            return true;
        }
        return false;
    }

    private bool UltimateFusionEff()
    {
        if (!DontSelfNG()) return false;
        if (Bot.GetMonsterCount() >= 5) return false;
        int targetFusionId = CardId.DragonMasterMagia;
        if (!Bot.HasInExtra(targetFusionId)) return false;
        if (Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.BlueEyesChaosMAXDragon) && Bot.HasInMonstersZoneOrInGraveyard(CardId.BlueEyesUltimateDragon))
        {
            AI.SelectCard(targetFusionId);
            AI.SelectNextCard(CardId.BlueEyesChaosMAXDragon);
            AI.SelectNextCard(CardId.BlueEyesUltimateDragon);
            SelectSTPlace(Card, true);
            return true;
        }
        return false;
    }

    private bool RoarOfTheBlueEyedDragonsEff()
    {
        if (Bot.GetMonsterCount() >= 5) return false;
        if (Card.Location == CardLocation.Grave) return false;
        if (Bot.HasInGraveyard(CardId.MaidenOfWhite) && SSMaiden == false &&
            Bot.HasInDeck(CardId.BlueEyesWhiteDragon) && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
        {
            AI.SelectCard(CardId.BlueEyesWhiteDragon);
            SelectSTPlace(null, true);
            return true;
        }
        return false;
    }

    private bool SynchroRumbleEff()
    {
        if (Bot.HasInGraveyard(CardId.MaidenOfWhite) && Bot.HasInMonstersZoneOrInGraveyard(CardId.BlueEyesWhiteDragon)
            && maidenRebornThisTurn == false && !Bot.HasInMonstersZone(CardId.SpiritWithEyesOfBlue))
        {
            AI.SelectCard(CardId.MaidenOfWhite);
            SelectSTPlace(null, true);
            return true;
        }
        return false;
    }

    public bool StardustEff()
    {
        if (CheckWhetherNegated(true, true, 0)) return false;
        ClientCard target = GetBestEnemyCard(onlyFaceup: true, canBeTarget: true, checkGrave: false);
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    public bool Nscount()
    {
        if (Bot.GetMonsterCount() == 0 && Bot.GetMonstersExtraZoneCount() == 0)
        {
            normalSummon += 1;
            return true;
        }
        else
        {
            return false;
        }
    }

    private void AddGogoPick(List<int> picks, int cardId, int want = 1)
    {
        int remain = Bot.GetCardCountInDeck(cardId);
        int already = picks.Count(x => x == cardId);
        int canAdd = Math.Max(0, Math.Min(want, remain - already));

        for (int i = 0; i < canAdd; ++i)
            picks.Add(cardId);
    }

    public bool GogoEff()
    {
        SelectSTPlace(null, true);
        List<int> picks = new List<int>();
        bool noStarterInHand = !Bot.HasInHand(CardId.SageWithEyesOfBlue) && !Bot.HasInHand(CardId.MaidenOfWhite);

        if (!useDeepEyes && !Bot.HasInHand(CardId.DeepEyes) && noStarterInHand)
        {
            AddGogoPick(picks, CardId.DeepEyes, 3);
        }
        else if (!useWishes && !Bot.HasInHand(CardId.Wishes) && noStarterInHand)
        {
            AddGogoPick(picks, CardId.Wishes, 3);
        }
        else
        {
            if (!Bot.HasInHand(CardId.MajestyOfTheWhiteDragons))
                AddGogoPick(picks, CardId.MajestyOfTheWhiteDragons);
            if (!Bot.HasInHand(CardId.RoarOfTheBlueEyedDragons))
                AddGogoPick(picks, CardId.RoarOfTheBlueEyedDragons);
            if (!Bot.HasInHand(CardId.UltimateFusion))
                AddGogoPick(picks, CardId.UltimateFusion);
            if (picks.Count < 3 &&
                !useDeepEyes &&
                !Bot.HasInHand(CardId.DeepEyes) &&
                !Bot.HasInHand(CardId.EffectVeiler))
            {
                AddGogoPick(picks, CardId.DeepEyes, 3 - picks.Count);
            }
        }
        if (picks.Count < 3) AddGogoPick(picks, CardId.Wishes, 3 - picks.Count);
        if (picks.Count < 3) AddGogoPick(picks, CardId.MajestyOfTheWhiteDragons, 3 - picks.Count);
        if (picks.Count < 3) AddGogoPick(picks, CardId.RoarOfTheBlueEyedDragons, 3 - picks.Count);
        if (picks.Count < 3) AddGogoPick(picks, CardId.UltimateFusion, 3 - picks.Count);
        if (picks.Count < 3) AddGogoPick(picks, CardId.DeepEyes, 3 - picks.Count);

        if (picks.Count >= 3)
            AI.SelectCard(picks.Take(3).ToArray());
        return true;
    }

    public bool MajestyEff()
    {
        if (Duel.CurrentChain.Count > 0 && Duel.LastChainPlayer == 0) return false;
        if (CheckWhetherNegated(true, true, CardType.Trap)) return false;

        List<ClientCard> revealCards = new List<ClientCard>();
        revealCards.AddRange(Bot.Graveyard.Where(c => c != null && c.IsCode(CardId.BlueEyesWhiteDragon)));
        revealCards.AddRange(Bot.GetMonsters().Where(c => c != null && c.IsFaceup() && c.IsCode(CardId.BlueEyesWhiteDragon)));
        revealCards.AddRange(Bot.Hand.Where(c => c != null && c.IsCode(CardId.BlueEyesWhiteDragon)));

        int ct = Math.Min(3, Math.Min(revealCards.Count, Enemy.GetFieldCount()));
        if (ct == 0) return false;

        AI.SelectCard(revealCards.Take(ct).ToArray());

        List<ClientCard> targets = GetNormalEnemyTargetList(canBeTarget: false, ignoreCurrentDestroy: false)
            .Where(c => c != null)
            .Distinct()
            .Take(ct)
            .ToList();

        if (targets.Count < ct) return false;

        AI.SelectNextCard(targets);
        return true;
    }

    private bool MagiaEff()
    {
        if (ActivateDescription == Util.GetStringId(CardId.DragonMasterMagia, 1))
        {
            return true;
        }
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.DragonMasterMagia, 2))
        {
            ClientCard target = GetUltimateDragonMagiaFloatTarget();
            if (target == null)
                return false;
            AI.SelectCard(target);
            return true;
        }
        return false;

    }

    private ClientCard GetUltimateDragonMagiaFloatTarget()
    {
        List<ClientCard> candidates = new List<ClientCard>();

        foreach (ClientCard card in Bot.Graveyard)
        {
            if (card != null && UltimateDragonMagiaFloatPriority.Contains(card.Id))
                candidates.Add(card);
        }

        foreach (ClientCard card in Bot.ExtraDeck)
        {
            if (card != null && UltimateDragonMagiaFloatPriority.Contains(card.Id))
                candidates.Add(card);
        }

        if (candidates.Count == 0)
            return null;

        foreach (int id in UltimateDragonMagiaFloatPriority)
        {
            ClientCard pick = candidates.FirstOrDefault(c => c.Id == id);
            if (pick != null)
                return pick;
        }

        return candidates.FirstOrDefault();
    }

    private readonly int[] UltimateDragonMagiaFloatPriority =
    {
        CardId.BlueEyesUltimateSpiritDragon,
        CardId.BlueEyesWhiteDragon,
        CardId.BlueEyesChaosMAXDragon,
        CardId.BlueEyesJetDragon
    };

    private bool UltimateSpiritEff()
    {
        if (ActivateDescription == Util.GetStringId(CardId.BlueEyesUltimateSpiritDragon, 1))
        {
            if (CheckWhetherNegated()) return false;
            if (Duel.LastChainPlayer != 1) return false;
            return true;
        }
        else if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.BlueEyesUltimateSpiritDragon, 2))
        {
            return true;
        }
        return false;
    }

    private bool JetEff()
    {
        if (ActivateDescription == Util.GetStringId(CardId.BlueEyesJetDragon, 1)
            || (ActivateDescription == -1 && Card.Location == CardLocation.MonsterZone))
        {
            ClientCard target = GetBestEnemyCard(false, true, false);
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }
        else
        {
            return true;
        }
    }

    private bool EmergencyMaidenNS()
    {
        Logger.DebugWriteLine("CheckAtAdvantage: " + CheckAtAdvantage().ToString());
        if (myTurnCount >= 2 && CheckAtAdvantage() == false &&
            (Bot.HasInSpellZone(CardId.TrueLight) || Bot.HasInBanished(CardId.TrueLight)))
        {
            return true;
        }
        return false;
    }

    private int ScoreMurakumoDiscard(ClientCard card)
    {
        if (card == null)
            return int.MaxValue;

        int score = 10000;

        int copiesInHand = Bot.Hand.Count(c =>
            c != null && c.IsCode(card.Id));

        if (copiesInHand > 1)
            score -= 5000;

        int priorityIndex =
            Array.IndexOf(PreferDiscard, card.Id);

        if (priorityIndex >= 0)
            score += priorityIndex;
        else
            score += PreferDiscard.Length + 100;

        return score;
    }
}
