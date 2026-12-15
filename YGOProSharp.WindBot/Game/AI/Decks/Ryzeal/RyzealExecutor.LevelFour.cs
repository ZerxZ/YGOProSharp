namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public List<ClientCard> GetLevel4OnField(Func<ClientCard, bool> filter)
    {
        return Bot.GetMonsters().Where(c => (filter == null || filter(c))
            && c.IsFaceup() && !c.HasType(CardType.Xyz | CardType.Link) && c.Level == 4).OrderBy(c => c.GetDefensePower()).ToList();
    }

    public int GetLevel4CountOnField()
    {
        return Bot.GetMonsters().Count(c => c.IsFaceup() && !c.HasType(CardType.Xyz | CardType.Link) && c.Level == 4);
    }

    public int GetLevel4FinalCountOnField(bool checkSupport, out bool hasNode)
    {
        // check whether have 4 monsters for material.
        // if not, skip the second xyz monster.
        int level4Count = GetLevel4CountOnField();
        if (Bot.HasInHand(CardId.ExRyzeal) && !spSummonedCardIdList.Contains(CardId.ExRyzeal) && !DefaultCheckWhetherBotWillBeBanished(CardType.Monster, CardLocation.Extra))
        {
            if (checkSupport ||
                (!activatedCardIdList.Contains(CardId.ExRyzeal) && Bot.MonsterZone.All(c => c != null && (c.IsFacedown() || !c.HasType(CardType.Link) && c.Level == 4))))
            {
                level4Count++;
            }
        }
        if (Bot.HasInHand(CardId.ThodeRyzeal) && !spSummonedCardIdList.Contains(CardId.ThodeRyzeal))
        {
            bool flag = Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal));
            flag |= Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal));
            if (flag)
            {
                if (checkSupport || !activatedCardIdList.Contains(CardId.ThodeRyzeal))
                {
                    level4Count++;
                }
            }
        }
        hasNode = Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.IsCode(CardId.NodeRyzeal) && !c.IsDisabled());
        if (Bot.HasInHand(CardId.NodeRyzeal) && !spSummonedCardIdList.Contains(CardId.NodeRyzeal))
        {
            bool flag = Bot.MonsterZone.Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Xyz));
            flag |= Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.HasType(CardType.Xyz));
            if (flag)
            {
                hasNode = true;
                level4Count++;
            }
        }
        if (Bot.HasInHand(CardId.RyzealPlugIn) && !CheckWhetherNegated(true, true, CardType.Spell) && checkSupport)
        {
            bool flag = false;
            List<ClientCard> graveTargetList = Bot.Graveyard.Where(
                c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && !c.HasType(CardType.Xyz) && c.Level == 4).ToList();
            flag |= graveTargetList.Count() > 0;
            hasNode |= graveTargetList.Any(c => c.IsCode(CardId.NodeRyzeal));

            List<ClientCard> banishedTargetList = Bot.Banished.Where(
                c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && !c.HasType(CardType.Xyz) && c.Level == 4).ToList();
            flag |= banishedTargetList.Count() > 0;
            hasNode |= banishedTargetList.Any(c => c.IsCode(CardId.NodeRyzeal));

            if (flag) level4Count++;
        }
        hasNode &= !DefaultCheckWhetherBotWillBeBanished() && !activatedCardIdList.Contains(CardId.NodeRyzeal) && !DefaultCheckWhetherCardIdIsNegated(CardId.NodeRyzeal);
        hasNode &= Bot.Graveyard.Any(c => c != null && c.IsMonster() && c.HasSetcode(SetcodeRyzeal) && !c.IsCode(CardId.NodeRyzeal) && c.Level == 4);
        if (hasNode)
        {
            bool flag = Bot.Graveyard.Any(c => c != null && c.IsFaceup() && c.HasSetcode(SetcodeRyzeal) && !c.HasType(CardType.Xyz) && c.Level == 4 && !c.IsCode(CardId.NodeRyzeal));
            if (flag)
            {
                if (checkSupport || GetCostFromHandAndField(null, false).Count() > 0) level4Count++;
            }
        }
        if (checkSupport)
        {
            int checkHandCount = 2;
            if (summonCount > 0 && Bot.Hand.Any(c => c.Level == 4 && !c.IsCode(CardId.ExRyzeal, CardId.ThodeRyzeal, CardId.NodeRyzeal)))
            {
                level4Count++;
                checkHandCount++;
            }
            if (Bot.Hand.Count() >= checkHandCount && Bot.HasInHand(CardId.IceRyzeal) && !spSummonedCardIdList.Contains(CardId.IceRyzeal) && !DefaultCheckWhetherBotWillBeBanished())
            {
                level4Count++;
            }
        }

        return level4Count;
    }
}
