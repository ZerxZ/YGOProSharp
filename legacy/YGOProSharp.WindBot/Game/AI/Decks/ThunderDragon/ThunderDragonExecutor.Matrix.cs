namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool ThunderDragonmatrixEffect()
    {
        if (Card.Location != CardLocation.Hand)
        {
            activate_ThunderDragonmatrix = true;
            return true;
        }
        return false;
    }

    private bool IsShouldChainTunder()
    {
        ClientCard card = Util.GetLastChainCard();
        return card != null && card.Controller != 0 && Bot.HasInMonstersZone(CardId.ThunderDragonTitan, true, false, true)
                    && !card.IsDisabled() && (card.HasType(CardType.Monster)
                    || card.HasType(CardType.Continuous) || card.HasType(CardType.Equip) || card.HasType(CardType.Field)) && (card.Location == CardLocation.MonsterZone || card.Location == CardLocation.SpellZone);
    }

    private bool ThunderDragonmatrixEffect_2()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (DefaultCheckWhetherCardIsNegated(Card)) return false;
            if (Duel.Player == 0)
            {
                if (IsShouldChainTunder())
                {
                    activate_ThunderDragondark = true;
                    handActivated = true;
                    return true;
                }
                if (Duel.CurrentChain.Count > 0) return false;
                List<ClientCard> cards = Bot.Graveyard.ToList();
                cards.AddRange(Bot.Banished.ToList());
                if (handActivated || (HasInZoneNoActivate(CardId.ThunderDragonhawk, CardLocation.Hand) && Bot.GetMonstersInMainZone().Count < 5
                    && cards.Count(card => card != null && card.HasSetcode(0x11c) && card.HasType(CardType.Monster)
                    && !card.IsCode(CardId.ThunderDragonhawk) && !card.IsExtraCard() && !card.IsCode(CardId.ThunderDragonlord)) > 0)) return false;
                activate_ThunderDragonmatrix = true;
                handActivated = true;
                return true;
            }
            else
            {
                if (IsShouldChainTunder())
                {
                    AI.SelectCard(CardId.ThunderDragonColossus, CardId.ThunderDragonTitan);
                    activate_ThunderDragonmatrix = true;
                    handActivated = true;
                    return true;
                }
                else if (Duel.Phase == DuelPhase.Battle)
                {
                    if (Bot.HasInMonstersZone(CardId.ThunderDragonTitan, true, false, true) && Enemy.GetMonsterCount() > 0)
                    {
                        AI.SelectCard(CardId.ThunderDragonColossus, CardId.ThunderDragonTitan);
                        activate_ThunderDragonmatrix = true;
                        handActivated = true;
                        return true;
                    }
                }
                else if (Duel.Phase == DuelPhase.BattleStep)
                {
                    if (Bot.BattlingMonster != null && Bot.BattlingMonster.HasRace(CardRace.Thunder)
                       && !Bot.BattlingMonster.IsShouldNotBeTarget())
                    {
                        AI.SelectCard(Bot.BattlingMonster);
                        activate_ThunderDragonmatrix = true;
                        handActivated = true;
                        return true;
                    }
                }
                else if (Duel.Phase == DuelPhase.End)
                {
                    AI.SelectCard(CardId.ThunderDragonColossus, CardId.ThunderDragonTitan);
                    activate_ThunderDragonmatrix = true;
                    handActivated = true;
                    return true;
                }
                return false;
            }
        }
        return false;
    }

    private bool ThunderDragonmatrixSummon()
    {
        if (No_SpSummon) return false;
        if (Bot.HasInExtra(CardId.Linkuriboh))
        {
            if (Bot.MonsterZone[5] != null && Bot.MonsterZone[5].Id == CardId.UnionCarrier && Bot.MonsterZone[5].Controller == 0)
            {
                if (Bot.MonsterZone[1] != null) return false;
            }
            if (Bot.MonsterZone[6] != null && Bot.MonsterZone[6].Id == CardId.UnionCarrier && Bot.MonsterZone[6].Controller == 0)
            {
                if (Bot.MonsterZone[3] != null) return false;
            }
            isSummoned = true;
            return true;
        }
        if (Bot.GetMonsters().Count(card => card != null && card.Id != CardId.ThunderDragonTitan && card.Id != CardId.ThunderDragonColossus && GetLinkMark(card.Id) < 3 && card.IsFaceup()) < 1) return false;
        switch (Card.Id)
        {
            case CardId.ThunderDragonmatrix:
                if ((Bot.HasInExtra(CardId.CrossSheep) || Bot.HasInExtra(CardId.IP))
                   && (Bot.GetMonsterCount() > 0 && !Bot.HasInMonstersZone(CardId.ThunderDragonColossus)
                   && !Bot.HasInMonstersZone(CardId.ThunderDragonTitan)))
                { isSummoned = true; return true; }
                break;
            default:
                break;
        }
        return false;
    }
}
