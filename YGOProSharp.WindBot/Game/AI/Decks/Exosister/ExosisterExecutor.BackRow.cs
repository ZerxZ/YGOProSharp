namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    /// <summary>
    /// 随机选择空闲的魔陷区，可避开泡影列及指定列。
    /// </summary>
    /// <param name="card">Card to set(default current card)</param>
    /// <param name="avoidImpermanence">Whether need to avoid InfiniteImpermanence</param>
    /// <param name="avoidList">Whether need to avoid set in this place</param>
    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null) =>
        ChooseSpellTrapZone(card ?? Card, avoidImpermanence, avoidList);

    public bool SpellSetCheck()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        List<int> onlyOneSetList = new List<int>{
            CardId.ExosisterPax, CardId.ExosisterArment, CardId.ExosisterVadis, CardId.ExosisterReturnia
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
