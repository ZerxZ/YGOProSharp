namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // check whether summon BorrelswordDragon
    public List<ClientCard> BorrelswordDragonSummonCheck(ClientCard included = null)
    {
        List<ClientCard> empty_list = new List<ClientCard>();
        List<ClientCard> extra_list = new List<ClientCard>();
        if (included != null && included.HasType(CardType.Effect)) extra_list.Add(included);
        List<ClientCard> cards = GetLinkMaterialCandidates().Where(card => card.HasType(CardType.Effect)).ToList();
        List<List<ClientCard>> materialLists = GetLinkMaterials(4, 3, cards, extra_list).ToList();
        if (materialLists.Count == 0) return empty_list;

        // need BorrelswordDragon?
        // for problem monster
        ClientCard flag = Util.GetOneEnemyBetterThanMyBest();
        if (flag != null)
        {
            return materialLists[0];
        }
        // for higher attack
        return materialLists.FirstOrDefault(list => list.Sum(card => card.Attack) < 3000) ?? empty_list;
    }

    // summon process of BorrelswordDragon
    public bool BorrelswordDragonSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        List<ClientCard> materials = BorrelswordDragonSummonCheck();
        if (materials.Count < 3) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    // activate of BorrelswordDragon
    public bool BorrelswordDragonActivate()
    {
        if (ActivateDescription == -1)
        {
            ClientCard enemy_monster = Enemy.BattlingMonster;
            if (enemy_monster != null && enemy_monster.HasPosition(CardPosition.Attack))
            {
                return (Card.Attack - enemy_monster.Attack < Enemy.LifePoints);
            }
            return true;
        }
        ;
        ClientCard BestEnemy = Util.GetBestEnemyMonster(true);
        ClientCard WorstBot = Bot.GetMonsters().GetLowestAttackMonster();
        if (BestEnemy == null || BestEnemy.HasPosition(CardPosition.FaceDown)) return false;
        if (WorstBot == null || WorstBot.HasPosition(CardPosition.FaceDown)) return false;
        if (BestEnemy.Attack >= WorstBot.RealPower)
        {
            AI.SelectCard(BestEnemy);
            return true;
        }
        return false;
    }

    // check whether summon KnightmareUnicorn
    public List<ClientCard> KnightmareUnicornSummonCheck(ClientCard included = null)
    {
        List<ClientCard> empty_list = new List<ClientCard>();
        List<ClientCard> extra_list = new List<ClientCard>();
        if (included != null) extra_list.Add(included);
        List<ClientCard> cards = GetLinkMaterialCandidates();
        List<List<ClientCard>> materialLists = GetLinkMaterials(3, 2, cards, extra_list)
            .Where(list => list.Select(card => card.Id).Distinct().Count() == list.Count)
            .ToList();
        if (materialLists.Count == 0) return empty_list;

        // need KnightmareUnicorn?
        // for clear spells
        ClientCard flag = CheckProblematicCards(true, true);
        if (flag != null)
        {
            if (Bot.Hand.GetMatchingCardsCount(card => card != Card) == 0)
            {
                return empty_list;
            }
            else
            {
                return materialLists[0];
            }
        }
        // for higher attack
        return materialLists.FirstOrDefault(list => list.Sum(card => card.Attack) < 2200) ?? empty_list;
    }

    // summon process of KnightmareUnicorn
    public bool KnightmareUnicornSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        List<ClientCard> materials = KnightmareUnicornSummonCheck();
        if (materials.Count < 2) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    // activate of KnightmareUnicorn
    public bool KnightmareUnicornActivate()
    {
        ClientCard card = CheckProblematicCards(true);
        if (card == null) return false;
        // avoid cards that cannot target.
        IList<ClientCard> enemy_list = new List<ClientCard>();
        if (!card.IsShouldNotBeMonsterTarget() && !card.IsShouldNotBeTarget()) enemy_list.Add(card);
        foreach (ClientCard enemy in Enemy.GetMonstersInExtraZone())
        {
            if (enemy != null && !enemy_list.Contains(enemy) && !enemy.IsShouldNotBeMonsterTarget() && !enemy.IsShouldNotBeTarget()) enemy_list.Add(enemy);
        }
        foreach (ClientCard enemy in Enemy.GetMonstersInMainZone())
        {
            if (enemy != null && !enemy_list.Contains(enemy) && !enemy.IsShouldNotBeMonsterTarget() && !enemy.IsShouldNotBeTarget()) enemy_list.Add(enemy);
        }
        foreach (ClientCard enemy in Enemy.GetSpells())
        {
            if (enemy != null && !enemy_list.Contains(enemy) && !enemy.IsShouldNotBeMonsterTarget() && !enemy.IsShouldNotBeTarget()) enemy_list.Add(enemy);
        }
        if (enemy_list.Count > 0)
        {
            SelectDiscardSpell();
            AI.SelectNextCard(enemy_list);
            return true;
        }
        return false;
    }

    // check whether summon KnightmarePhoenix
    public List<ClientCard> KnightmarePhoenixSummonCheck(ClientCard included = null)
    {
        List<ClientCard> empty_list = new List<ClientCard>();
        List<ClientCard> extra_list = new List<ClientCard>();
        if (included != null) extra_list.Add(included);
        List<ClientCard> cards = GetLinkMaterialCandidates();
        List<List<ClientCard>> materialLists = GetLinkMaterials(2, 2, cards, extra_list)
            .Where(list => list.Select(card => card.Id).Distinct().Count() == list.Count)
            .ToList();
        if (materialLists.Count == 0) return empty_list;

        // need KnightmarePhoenix?
        // for clear spells
        ClientCard flag = Util.GetProblematicEnemySpell();
        if (flag != null)
        {
            if (Bot.Hand.GetMatchingCardsCount(card => card != Card) == 0)
            {
                return empty_list;
            }
            else
            {
                return materialLists[0];
            }
        }
        // for higher attack
        return materialLists.FirstOrDefault(list => list.Sum(card => card.Attack) < 1900) ?? empty_list;
    }

    // summon process of KnightmarePhoenix
    public bool KnightmarePhoenixSummon()
    {
        if (CheckShouldNoMoreSpSummon(CardLocation.Extra)) return false;
        List<ClientCard> materials = KnightmarePhoenixSummonCheck();
        if (materials.Count < 2) return false;
        AI.SelectMaterials(materials);
        return true;
    }

    // activate of KnightmarePhoenix
    public bool KnightmarePhoenixActivate()
    {
        List<ClientCard> targets = new List<ClientCard>();
        targets.Add(Util.GetProblematicEnemySpell());
        List<ClientCard> spells = Enemy.GetSpells();
        List<ClientCard> faceups = new List<ClientCard>();
        List<ClientCard> facedowns = new List<ClientCard>();
        Util.ShuffleListInPlace(spells);
        foreach (ClientCard card in spells)
        {
            if (card.HasPosition(CardPosition.FaceUp) && !(card.IsShouldNotBeTarget() || card.IsShouldNotBeMonsterTarget())) faceups.Add(card);
            else if (card.HasPosition(CardPosition.FaceDown)) facedowns.Add(card);
        }
        targets = targets.Union(faceups).Union(facedowns).ToList();
        if (targets.Count == 0) return false;
        SelectDiscardSpell();
        AI.SelectNextCard(targets);
        return true;
    }
}
