namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // summmon process of Level 8 Synchro Monster
    public bool Lv8Summon()
    {
        if (!Card.IsCode(CardId.PSYOmega) && CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (Bot.HasInMonstersZone(CardId.PSYGamma) && Bot.HasInMonstersZone(CardId.PSYDriver))
        {
            List<int> targets = new List<int> { CardId.PSYDriver, CardId.PSYGamma };
            AI.SelectMaterials(targets);
            return true;
        }
        return false;
    }

    // summon process of BorreloadSavageDragon
    public bool BorreloadSavageDragonSummon()
    {
        if (Bot.Graveyard.GetFirstMatchingCard(card => card.HasType(CardType.Link)) == null)
        {
            return false;
        }
        return Lv8Summon();
    }

    // equip target comparer for BorreloadSavageDragon
    public static int BorreloadSavageDragonEquipCompare(ClientCard cardA, ClientCard cardB)
    {
        if (cardA.LinkCount > cardB.LinkCount)
            return -1;
        if (cardA.LinkCount < cardB.LinkCount)
            return -1;
        if (cardA.Attack > cardB.Attack)
            return 1;
        if (cardA.Attack < cardB.Attack)
            return -1;
        return 0;
    }

    // activate of BorreloadSavageDragon
    public bool BorreloadSavageDragonActivate()
    {
        // equip
        if (ActivateDescription == -1
            || ActivateDescription == Util.GetStringId(CardId.BorreloadSavageDragon, 0))
        {
            List<ClientCard> links = Bot.Graveyard.GetMatchingCards(card => card.HasType(CardType.Link)).ToList();
            links.Sort(BorreloadSavageDragonEquipCompare);
            AI.SelectCard(links);
            return true;
        }
        // negate
        if (NegatedCheck(true) || Duel.LastChainPlayer != 1) return false;
        if (Util.GetLastChainCard().HasSetcode(0x11e) && Util.GetLastChainCard().Location == CardLocation.Hand) return false;
        return false;
    }

    // activate of DracoBerserkeroftheTenyi(TODO)
    public bool DracoBerserkeroftheTenyiActivate()
    {
        Logger.DebugWriteLine("DracoBerserkeroftheTenyi's Effect: " + ActivateDescription.ToString());
        return true;
    }

    // activate of PSYOmega
    public bool PSYOmegaActivate()
    {
        // recycle
        if (Duel.Phase == DuelPhase.Standby)
        {
            if (Bot.Banished.Count == 0)
            {
                return false;
            }
            List<ClientCard> targets = Bot.Banished.GetMatchingCards(card => card.HasSetcode(Witchcraft_setcode)).ToList();
            Util.ShuffleListInPlace(targets);
            AI.SelectCard(targets);
            return true;
        }
        // banish hands
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Duel.Player == 1 || Bot.HasInMonstersZone(CardId.PSYLambda) || (Util.IsChainTarget(Card)))
            {
                return true;
            }
            else
            {
                return Util.IsAllEnemyBetterThanValue(Card.Attack, true);
            }
        }
        // recycle from grave
        if (Card.Location == CardLocation.Grave)
        {
            List<ClientCard> enemy_danger = CheckDangerousCardinEnemyGrave();
            if (enemy_danger.Count > 0)
            {
                AI.SelectCard(enemy_danger);
                return true;
            }
            if (!Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.Holiday) && Bot.HasInGraveyard(important_witchcraft))
            {
                AI.SelectCard(important_witchcraft);
                return true;
            }
            if (CheckProblematicCards() == null)
            {
                AI.SelectCard(_CardId.CalledByTheGrave, _CardId.CrossoutDesignator,
                    _CardId.MaxxC, _CardId.AshBlossom,
                    CardId.MagicianRightHand, CardId.MagiciansLeftHand, CardId.MagiciansRestage, CardId.Patronus,
                    _CardId.LightningStorm, CardId.Reasoning);
                return true;
            }
        }
        return false;
    }
}
