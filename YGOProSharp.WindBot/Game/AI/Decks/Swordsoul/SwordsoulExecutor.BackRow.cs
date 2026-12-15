namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    /// <summary>
    /// 随机选择空闲的魔陷区，可避开泡影列及指定列。
    /// </summary>
    /// <param name="card">Card to set(default current card)</param>
    /// <param name="avoidImpermanence">Whether need to avoid InfiniteImpermanence</param>
    /// <param name="avoidList">Whether need to avoid set in this place</param>
    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null) =>
        ChooseSpellTrapZone(card ?? Card, avoidImpermanence, avoidList);

    public bool SwordsoulBlackoutActivate()
    {
        // sp summon token
        if (Card.Location == CardLocation.Removed)
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            activatedCardIdList.Add(Card.Id);
            return true;
        }

        // self destroy targer
        List<ClientCard> selfDestroyList = Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasRace(CardRace.Wyrm)).ToList();
        selfDestroyList.Sort(CardContainer.CompareCardAttack);
        ClientCard selfDestroyTarget = selfDestroyList[0];
        bool selfTargetIsImportant = selfDestroyTarget.HasType(CardType.Synchro);

        // choose Chengying
        List<ClientCard> chengyingList = Bot.GetMonsters().Where(card =>
            card.IsCode(CardId.SwordsoulSupremeSovereign_Chengying) && card.IsFaceup() && !card.IsDisabled()).ToList();
        if (chengyingList.Count() > 0 && Bot.Graveyard.Count() > 0)
        {
            selfDestroyTarget = chengyingList[0];
            selfTargetIsImportant = false;
        }
        foreach (ClientCard selfCard in selfDestroyList)
        {
            if (Duel.LastChainTargets.Contains(selfCard))
            {
                selfDestroyTarget = selfCard;
                selfTargetIsImportant = false;
            }
        }

        // destroy problem card
        List<ClientCard> problemCardList = GetProblematicEnemyCardList(true);
        if (problemCardList.Count() >= 2 && Duel.Player == 1)
        {
            AI.SelectCard(selfDestroyTarget);
            AI.SelectNextCard(problemCardList);
            return true;
        }

        List<ClientCard> faceUpEnemyMonsterList = Enemy.GetMonsters().Where(card => card.IsFaceup()).ToList();
        faceUpEnemyMonsterList.Sort(CardContainer.CompareCardAttack);
        faceUpEnemyMonsterList.Reverse();
        if (!selfTargetIsImportant && Duel.Player == 1)
        {
            // destroy multi monster
            if (faceUpEnemyMonsterList.Count() >= 2)
            {
                AI.SelectCard(selfDestroyTarget);
                AI.SelectNextCard(GetNormalEnemyTargetList());
                return true;
            }

            // destroy card in EP
            if (Duel.Phase == DuelPhase.End)
            {
                AI.SelectCard(selfDestroyTarget);
                AI.SelectNextCard(GetNormalEnemyTargetList());
                return true;
            }
        }

        // destroy attack monster
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2 && faceUpEnemyMonsterList.Count() > 0)
        {
            int botBestAttack = Util.GetBestAttack(Bot);
            int enemyBestAttack = faceUpEnemyMonsterList[0].GetDefensePower();
            if (enemyBestAttack >= botBestAttack)
            {
                AI.SelectCard(selfDestroyTarget);
                AI.SelectNextCard(GetNormalEnemyTargetList());
                return true;
            }
        }

        return false;
    }

    public bool SpellSetCheck()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        List<int> onlyOneSetList = new List<int>{
            CardId.SwordsoulBlackout
        };
        if (onlyOneSetList.Contains(Card.Id) && Bot.HasInSpellZone(Card.Id))
        {
            return false;
        }

        // select place
        if ((Card.IsTrap() || Card.HasType(CardType.QuickPlay)))
        {
            List<int> avoid_list = new List<int>();
            int setFornfiniteImpermanence = 0;
            for (int i = 0; i < 5; ++i)
            {
                if (Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFaceup() && Bot.SpellZone[4 - i] == null)
                {
                    avoid_list.Add(4 - i);
                    setFornfiniteImpermanence += 1 << (4 - i);
                }
            }
            if (Bot.HasInHand(_CardId.InfiniteImpermanence))
            {
                if (Card.IsCode(_CardId.InfiniteImpermanence))
                {
                    AI.SelectPlace(setFornfiniteImpermanence);
                    return true;
                }
                else
                {
                    SelectSTPlace(Card, false, avoid_list);
                    return true;
                }
            }
            else
            {
                SelectSTPlace();
            }
            return true;
        }

        else if (Enemy.HasInSpellZone(_CardId.AntiSpellFragrance, true) || Bot.HasInSpellZone(_CardId.AntiSpellFragrance, true))
        {
            if (Card.IsSpell() && !Bot.HasInSpellZone(Card.Id))
            {
                SelectSTPlace();
                return true;
            }
        }

        return false;
    }

    protected override bool DefaultSetForDiabellze()
    {
        if (base.DefaultSetForDiabellze())
        {
            SelectSTPlace(null, true);
            return true;
        }
        return false;
    }
}
