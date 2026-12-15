namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // check whether summon CrystronHalqifibrax
    public List<ClientCard> CrystronHalqifibraxSummonCheck(ClientCard included = null)
    {
        List<ClientCard> empty_list = new List<ClientCard>();
        List<ClientCard> extra_list = new List<ClientCard>();
        if (included != null) extra_list.Add(included);
        List<ClientCard> cards = GetLinkMaterialCandidates();
        List<ClientCard> materials = GetLinkMaterials(2, 2, cards, extra_list)
            .FirstOrDefault(list => list.Any(card => card.IsTuner()));
        if (materials == null) return empty_list;

        // need CrystronHalqifibrax?
        if (!Bot.HasInDeck(CardId.PSYGamma, _CardId.AshBlossom)) return empty_list;

        return materials;
    }

    // summon process of CrystronHalqifibrax
    public bool CrystronHalqifibraxSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        List<ClientCard> materials = CrystronHalqifibraxSummonCheck();
        if (materials.Count < 2) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    // activate of CrystronHalqifibrax
    public bool CrystronHalqifibraxActivate()
    {
        if (Duel.Player == 0)
        {
            if (CheckShouldNoMoreSpSummon(CardLocation.Deck)) return false;
            return true;
        }
        else if (Util.IsChainTarget(Card) || Util.GetProblematicEnemySpell() != null) return true;
        else if (Duel.Player == 1 && Duel.Phase == DuelPhase.BattleStart && Util.IsOneEnemyBetterThanValue(1500, true))
        {
            if (Util.IsOneEnemyBetterThanValue(1900, true))
            {
                AI.SelectPosition(CardPosition.FaceUpDefence);
            }
            else
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
            }
            return true;
        }
        return false;
    }

    // check whether summon SalamangreatAlmiraj
    public bool SalamangreatAlmirajSummonCheck(ClientCard included = null)
    {
        // use witchcraft first
        if (CheckDiscardableSpellCount() >= 2) return false;
        List<ClientCard> materials = Bot.GetMonsters();
        if (included != null) materials.Add(included);
        if (materials.GetCardCount(CardId.Pittore) + materials.GetCardCount(CardId.Genni) == 0) return false;
        if (Bot.HasInHand(important_witchcraft)) return true;

        return false;
    }

    // summmon process of SalamangreatAlmiraj
    public bool SalamangreatAlmirajSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (!SalamangreatAlmirajSummonCheck()) return false;
        List<int> material = new List<int> { CardId.Pittore, CardId.Genni };
        AI.SelectMaterials(material);
        return true;
    }

    // activate of SalamangreatAlmiraj
    public bool SalamangreatAlmirajActivate()
    {
        if (Card.Location == CardLocation.Grave) return true;
        if (Duel.Player == 1)
        {
            AI.SelectCard(Util.GetBestBotMonster());
            return true;
        }
        return false;
    }

    // summmon process of PSYLambda
    public bool PSYLambdaSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        if (Bot.HasInMonstersZone(CardId.PSYGamma) && Bot.HasInMonstersZone(CardId.PSYDriver))
        {
            if (Bot.HasInHand(CardId.PSYGamma) || Bot.HasInMonstersZone(CardId.PSYOmega))
            {
                List<int> targets = new List<int> { CardId.PSYDriver, CardId.PSYGamma };
                AI.SelectMaterials(targets);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// return place to summon RelinquishedAnima.
    /// if no need to summon, return -1
    /// </summary>
    /// <param name="included">Cards included into account</param>
    public int RelinquishedAnimaSummonCheck(ClientCard included = null)
    {
        // use witchcraft first
        if (CheckDiscardableSpellCount() >= 2) return -1;
        List<ClientCard> materials = Bot.GetMonsters();
        if (included != null) materials.Add(included);

        int place = -1;
        int attack = Util.GetBestAttack(Bot);
        // select place

        List<ClientCard> checklist = new List<ClientCard> { Enemy.MonsterZone[6], Enemy.MonsterZone[5] };
        List<int> placelist = new List<int> { 1, 3 };
        for (int i = 0; i < 2; ++i)
        {
            ClientCard card = checklist[i];
            int _place = placelist[i];
            if (card != null && card.HasLinkMarker((int)CardLinkMarker.Top) && card.Attack > attack &&
                !card.IsShouldNotBeMonsterTarget() && !card.IsShouldNotBeTarget())
            {
                ClientCard self_card = Bot.MonsterZone[_place];
                if (self_card == null || self_card.Level == 1)
                {
                    place = _place;
                    attack = card.Attack;
                }
            }
        }
        checklist = new List<ClientCard> { Enemy.MonsterZone[3], Enemy.MonsterZone[1] };
        placelist = new List<int> { 5, 6 };
        for (int i = 0; i < 2; ++i)
        {
            ClientCard card = checklist[i];
            int _place = placelist[i];
            if (card != null && card.Attack > attack &&
                !card.IsShouldNotBeMonsterTarget() && !card.IsShouldNotBeTarget())
            {
                ClientCard enemy_card = Enemy.MonsterZone[11 - _place];
                if (enemy_card != null) continue;
                ClientCard self_card = Bot.MonsterZone[_place];
                if (self_card == null || self_card.Level == 1)
                {
                    place = _place;
                    attack = card.Attack;
                }
            }
        }

        return place;
    }

    // summmon process of RelinquishedAnima
    public bool RelinquishedAnimaSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        int place = RelinquishedAnimaSummonCheck();
        Logger.DebugWriteLine("RelinquishedAnima summon check: " + place.ToString());
        if (place != -1)
        {
            int zone = (int)Math.Pow(2, place);
            AI.SelectPlace(zone);
            if (Bot.MonsterZone[place] != null && Bot.MonsterZone[place].Level == 1)
            {
                AI.SelectMaterials(Bot.MonsterZone[place]);
            }
            else
            {
                AI.SelectMaterials(CardId.Genni);
            }
            return true;
        }
        return false;
    }
}
