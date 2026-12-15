namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    private IList<ClientCard> SelectSearch(ChainInfo link, CardSelectionPrompt prompt)
    {
        if (link.IsActivateCode(CardId.ThodeRyzeal)) return SelectThodeSearch(prompt);
        if (link.IsActivateCode(CardId.ExRyzeal)) return SelectExSearch(prompt);
        if (link.IsActivateCode(CardId.Bonfire, CardId.SeventhTachyon)) return SelectStarterSearch(prompt);
        if (link.IsActivateCode(CardId.RyzealDuodrive)) return SelectDuodriveSearch(prompt);
        return null;
    }

    private IList<ClientCard> SelectThodeSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        ClientCard ice = cards.FirstOrDefault(c => c.IsCode(CardId.IceRyzeal));
        ClientCard ex = cards.FirstOrDefault(c => c.IsCode(CardId.ExRyzeal));
        if (ice != null)
        {
            bool canSummonAndActivateIce = Duel.Player == 0 && summonCount > 0 && Duel.Phase < DuelPhase.End;
            bool flag = canSummonAndActivateIce && !Bot.HasInHand(CardId.IceRyzeal)
                && !activatedCardIdList.Contains(CardId.IceRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.IceRyzeal);
            flag |= ex == null;
            flag |= Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() && c.IsCode(NeedIceToSolveIdList))
                && !spSummonedCardIdList.Contains(CardId.IceRyzeal) && !DefaultCheckWhetherBotWillBeBanished();
            if (!canSummonAndActivateIce)
            {
                flag |= DefaultCheckWhetherCardIdIsNegated(CardId.ExRyzeal);
                flag |= spSummonedCardIdList.Contains(CardId.ExRyzeal) || activatedCardIdList.Contains(CardId.ExRyzeal);
            }
            if (flag)
            {
                return Util.CheckSelectCount(new List<ClientCard> { ice }, cards, min, max);
            }
        }
        if (ex != null)
        {
            bool flag = !Bot.HasInHand(CardId.ExRyzeal) && !spSummonedCardIdList.Contains(CardId.ExRyzeal) && !activatedCardIdList.Contains(CardId.ExRyzeal);
            flag |= Bot.HasInHand(CardId.IceRyzeal);
            flag |= ice == null;
            if (flag)
            {
                return Util.CheckSelectCount(new List<ClientCard> { ex }, cards, min, max);
            }
        }
        return null;
    }

    private IList<ClientCard> SelectExSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        ClientCard thode = cards.FirstOrDefault(c => c.IsCode(CardId.ThodeRyzeal));
        ClientCard node = cards.FirstOrDefault(c => c.IsCode(CardId.NodeRyzeal));
        if (thode != null)
        {
            bool flag = node == null;
            flag |= !Bot.HasInHand(CardId.ThodeRyzeal) && !spSummonedCardIdList.Contains(CardId.ThodeRyzeal) && !activatedCardIdList.Contains(CardId.ThodeRyzeal);

            if (flag)
            {
                return Util.CheckSelectCount(new List<ClientCard> { thode }, cards, min, max);
            }
        }
        if (node != null)
        {
            bool flag = thode == null;
            flag |= spSummonedCardIdList.Contains(CardId.ThodeRyzeal) && activatedCardIdList.Contains(CardId.ThodeRyzeal)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.ThodeRyzeal);
            flag |= CheckShouldNoMoreSpSummon(CardLocation.Hand) && !CheckShouldNoMoreSpSummon(CardLocation.Grave)
                && !spSummonedCardIdList.Contains(CardId.NodeRyzeal);

            if (flag)
            {
                return Util.CheckSelectCount(new List<ClientCard> { node }, cards, min, max);
            }
        }
        return null;
    }

    private IList<ClientCard> SelectStarterSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (!Bot.HasInHand(CardId.ExRyzeal) && !spSummonedCardIdList.Contains(CardId.ExRyzeal) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra))
        {
            ClientCard target = cards.FirstOrDefault(c => c.IsCode(CardId.ExRyzeal));
            if (target != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        if (!Bot.HasInHand(CardId.IceRyzeal))
        {
            bool flag = summonCount > 0 && !activatedCardIdList.Contains(CardId.IceRyzeal);
            flag |= !spSummonedCardIdList.Contains(CardId.IceRyzeal) && Bot.Hand.Count > 0;
            if (flag)
            {
                ClientCard target = cards.FirstOrDefault(c => c.IsCode(CardId.IceRyzeal));
                if (target != null)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }
        List<int> searchTargetList = new List<int> { CardId.ExRyzeal, CardId.IceRyzeal };
        foreach (int targetId in searchTargetList)
        {
            ClientCard target = cards.FirstOrDefault(c => c.IsCode(targetId));
            if (target != null)
            {
                return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
            }
        }
        return null;
    }

    private IList<ClientCard> SelectDuodriveSearch(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        // 此时可能只有连锁快照。判断要检索的魔法，不依赖上一次执行动作的卡。
        foreach (int code in new[] { CardId.RyzealCross, CardId.RyzealPlugIn })
        {
            var spell = cards.FirstOrDefault(c => c.IsCode(code));
            if (spell != null && !DefaultSpellWillBeNegated(spell))
                return Util.CheckSelectCount([spell], cards, min, max);
        }

        // search for spsummon
        List<KeyValuePair<int, Func<bool>>> checkList = new List<KeyValuePair<int, Func<bool>>>
        {
            new KeyValuePair<int, Func<bool>>(CardId.IceRyzeal,
            () => Bot.GetMonsters().Any(c => c.IsFaceup() && !c.IsDisabled() && c.IsCode(NeedIceToSolveIdList))
                && !spSummonedCardIdList.Contains(CardId.IceRyzeal) && !DefaultCheckWhetherBotWillBeBanished() ),
            new KeyValuePair<int, Func<bool>>(CardId.ExRyzeal,
            () => !spSummonedCardIdList.Contains(CardId.ExRyzeal) && !activatedCardIdList.Contains(CardId.ExRyzeal)
                && !DefaultCheckWhetherCardIdIsNegated(CardId.ExRyzeal) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra) ),
            new KeyValuePair<int, Func<bool>>(CardId.IceRyzeal,
            () => summonCount > 0 && !activatedCardIdList.Contains(CardId.IceRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.IceRyzeal) ),
            new KeyValuePair<int, Func<bool>>(CardId.ThodeRyzeal,
            () => !spSummonedCardIdList.Contains(CardId.ThodeRyzeal) && !activatedCardIdList.Contains(CardId.ThodeRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.ThodeRyzeal) ),
            new KeyValuePair<int, Func<bool>>(CardId.NodeRyzeal,
            () => !spSummonedCardIdList.Contains(CardId.NodeRyzeal) )
        };
        foreach (KeyValuePair<int, Func<bool>> pair in checkList)
        {
            if (!Bot.HasInHand(pair.Key) && pair.Value())
            {
                ClientCard target = cards.FirstOrDefault(c => c.IsCode(pair.Key));
                if (target != null)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }

        // search not exists
        List<int> searchList = new List<int> { CardId.ExRyzeal, CardId.IceRyzeal, CardId.ThodeRyzeal, CardId.NodeRyzeal };
        foreach (int id in searchList)
        {
            if (!Bot.HasInHand(id))
            {
                ClientCard target = cards.FirstOrDefault(c => c.IsCode(id));
                if (target != null)
                {
                    return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
                }
            }
        }

        // random search
        return Util.CheckSelectCount(Util.ShuffleList(cards), cards, min, max);
    }
}
