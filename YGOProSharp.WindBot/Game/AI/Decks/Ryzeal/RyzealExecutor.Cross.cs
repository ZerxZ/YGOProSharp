namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public bool RyzealCrossActivateCard()
    {
        // whether to negate by cross
        if (ActivateDescription == Util.GetStringId(CardId.RyzealCross, 3))
        {
            ChainInfo currentChainInfo = Duel.GetCurrentSolvingChainInfo();
            if (currentChainInfo != null && !Duel.IsCurrentSolvingChainNegated())
            {
                if (CheckCardShouldNegate(currentChainInfo))
                {
                    Logger.DebugWriteLine("** cross negate");
                    activatedCardIdList.Add(CardId.RyzealCross + 2);
                    botSolvingCross = true;
                    return true;
                }
            }
            return false;
        }

        if (CheckWhetherNegated(true)) return false;
        if (Card.Location == CardLocation.SpellZone && Card.IsFaceup()) return false;
        bool flag = RyzealCrossActivateRecycleFirst();
        bool canSetMaterial = Bot.HasInHandOrInSpellZone(CardId.RyzealPlugIn) && Bot.HasInDeck(CardId.IceRyzeal, CardId.ExRyzeal, CardId.NodeRyzeal, CardId.ThodeRyzeal)
            && (Bot.Graveyard.Any(c => c != null && c.HasSetcode(SetcodeRyzeal) && (c.IsCanRevive() || !c.HasType(CardType.Xyz))) ||
                Bot.Banished.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && (c.IsCanRevive() || !c.HasType(CardType.Xyz))));
        flag |= Bot.MonsterZone.Count(c => c != null && c.IsFaceup() && c.HasType(CardType.Xyz) && c.HasSetcode(SetcodeRyzeal) && (c.Overlays.Count() > 0 || canSetMaterial)) > 0;

        if (Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.RyzealDuodrive)))
        {
            flag |= RyzealDuodriveSpSummonCheck();
        }

        return flag;
    }

    public bool RyzealCrossActivateRecycleFirst()
    {
        if (CheckWhetherNegated(true) || !(Card.Location == CardLocation.SpellZone && Card.IsFaceup())) return false;
        if (ActivateDescription == Util.GetStringId(CardId.RyzealCross, 3))
        {
            return false;
        }
        List<int> checkIdList = new List<int> { CardId.RyzealPlugIn, CardId.RyzealDuodrive, CardId.RyzealDeadnader, CardId.NodeRyzeal, CardId.ExRyzeal, CardId.IceRyzeal, CardId.ThodeRyzeal };
        List<ClientCard> targetList = new List<ClientCard>();
        foreach (int id in checkIdList)
        {
            ClientCard target = Bot.Graveyard.FirstOrDefault(c => c.IsCode(id));
            if (target != null && (Bot.GetCardCountInDeck(id) + Bot.ExtraDeck.Count(c => c.IsCode(id)) + Bot.Hand.Count(c => c.IsCode(id))) == 0)
            {
                if (target.HasType(CardType.Xyz) && GetLevel4CountOnField() == 1) continue;
                targetList.Add(target);
            }

            if (targetList.Count() >= 2)
            {
                AI.SelectCard(targetList);
                activatedCardIdList.Add(Card.Id + 1);
                return true;
            }
        }

        return false;
    }

    public bool RyzealCrossActivateRecycleLater()
    {
        if (CheckWhetherNegated(true) || !(Card.Location == CardLocation.SpellZone && Card.IsFaceup())) return false;
        if (ActivateDescription == Util.GetStringId(CardId.RyzealCross, 3))
        {
            return false;
        }
        SortedDictionary<int, List<int>> countDict = new SortedDictionary<int, List<int>>();
        List<int> checkIdList = new List<int> { CardId.RyzealPlugIn, CardId.RyzealDuodrive, CardId.RyzealDeadnader, CardId.NodeRyzeal, CardId.ExRyzeal, CardId.IceRyzeal, CardId.ThodeRyzeal };
        foreach (int id in checkIdList)
        {
            int remainCount = Bot.GetCardCountInDeck(id) + Bot.ExtraDeck.Count(c => c.IsCode(id));
            if (!countDict.ContainsKey(remainCount))
            {
                countDict.Add(remainCount, new List<int>());
            }
            countDict[remainCount].Add(id);
        }

        List<ClientCard> targetList = new List<ClientCard>();
        foreach (KeyValuePair<int, List<int>> pair in countDict)
        {
            foreach (int id in pair.Value)
            {
                ClientCard target = Bot.Graveyard.FirstOrDefault(c => c.IsCode(id));
                if (target != null) targetList.Add(target);
            }
        }

        if (targetList.Count() >= 2)
        {
            AI.SelectCard(targetList);
            activatedCardIdList.Add(Card.Id + 1);
            return true;
        }

        return false;
    }
}
