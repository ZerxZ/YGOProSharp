namespace WindBot.Game.AI.Decks;

public partial class MalissExecutor
{
    public bool SpellSetCheck()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        List<int> onlyOneSetList = new List<int> { };
        if (onlyOneSetList.Contains(Card.Id) && Bot.HasInSpellZone(Card.Id))
        {
            return false;
        }

        if ((Card.IsTrap() || Card.HasType(CardType.QuickPlay)))
        {

            List<int> avoid_list = new List<int>();
            int setFornfiniteImpermanence = 0;
            for (int i = 0; i < 5; ++i)
            {
                if (Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFaceup() && Bot.SpellZone[4 - i] == null)
                {
                    avoid_list.Add(4 - i);
                    setFornfiniteImpermanence += (int)System.Math.Pow(2, 4 - i);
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
            if (Card.IsCode(CardId.MalissC_MTP07)) mtp07SetThisTurn = true;
            if (Card.IsCode(CardId.MalissC_GWC06)) gwc06SetThisTurn = true;
            return true;
        }

        return false;
    }

    public List<ClientCard> GetDangerousCardinEnemyGrave(bool onlyMonster = false)
    {
        List<ClientCard> result = Enemy.Graveyard.GetMatchingCards(card =>
            (!onlyMonster || card.IsMonster()) && (card.HasSetcode(SetcodeOrcust) || card.HasSetcode(SetcodePhantom) || card.HasSetcode(SetcodeHorus) || card.HasSetcode(SetcodeDarkWorld) || card.HasSetcode(SetcodeSkyStriker))).ToList();
        List<int> dangerMonsterIdList = new List<int> { 99937011, 63542003, 9411399, 28954097, 30680659, 32731036 };
        result.AddRange(Enemy.Graveyard.GetMatchingCards(card => dangerMonsterIdList.Contains(card.Id)));
        return result;
    }

    public bool CheckWhetherNegated(bool disablecheck = true, bool toFieldCheck = false, CardType type = 0)
    {
        bool isMonster = type == 0 && Card.IsMonster();
        isMonster |= ((int)type & (int)CardType.Monster) != 0;
        bool isSpellOrTrap = type == 0 && (Card.IsSpell() || Card.IsTrap());
        isSpellOrTrap |= (((int)type & (int)CardType.Spell) != 0) || (((int)type & (int)CardType.Trap) != 0);
        bool isCounter = ((int)type & (int)CardType.Counter) != 0;
        if (isSpellOrTrap && toFieldCheck && CheckSpellWillBeNegate(isCounter))
            return true;
        if (DefaultCheckWhetherCardIsNegated(Card)) return true;
        if (isMonster && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
        {
            if ((toFieldCheck && (((int)type & (int)CardType.Link) == 0)) || Card.IsDefense())
            {
                if (DefaultCheckWhetherNumber41IsActive()) return true;
            }
            if (Enemy.HasInSpellZone(CardId.SkillDrain, true)) return true;
        }
        if (disablecheck) return (Card.Location == CardLocation.MonsterZone || Card.Location == CardLocation.SpellZone) && Card.IsDisabled() && Card.IsFaceup();
        return false;
    }

    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null)
        => ChooseSpellTrapZone(card ?? Card, avoidImpermanence, avoidList);
    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null)
        => SpellOrTrapWillBeNegated(target ?? Card, isCounter);

    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        if (lastcard.IsMonster() && lastcard.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (notToNegateIdList.Contains(lastcard.Id)) return false;
        if (DefaultCheckWhetherCardIsNegated(lastcard)) return false;
        if (Duel.Turn == 1 && lastcard.IsCode(_CardId.MaxxC)) return false;

        return true;
    }

    private void SelectSafeSTZoneAwayFromImperm()
    {
        var safeCols = Enumerable.Range(0, 5)
            .Where(seq =>
            {
                if (Bot.SpellZone[seq] != null) return false;
                if (infiniteImpermanenceNegatedColumns.Contains(seq)) return false;
                return true;
            })
            .ToList();

        if (safeCols.Count == 0)
        {
            safeCols = Enumerable.Range(0, 5)
                .Where(seq => Bot.SpellZone[seq] == null)
                .ToList();
        }

        int mask = 0;
        foreach (int seq in safeCols) mask |= (1 << seq);
        AI.SelectPlace(mask);
    }
}
