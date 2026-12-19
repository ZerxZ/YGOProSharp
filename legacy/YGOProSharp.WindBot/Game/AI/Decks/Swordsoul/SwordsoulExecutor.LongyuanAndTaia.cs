namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool SwordsoulStrategistLongyuanActivate()
    {
        if (Card.Location != CardLocation.Hand) return true;
        if (CheckWhetherNegated() || CheckShouldNoMoreSpSummon(CardLocation.Hand | CardLocation.Extra)) return false;
        var costs = LongyuanDiscardCosts();
        if (costs.Count == 0) return false;

        AI.SelectCard(costs);
        AI.SelectPosition(CardPosition.FaceUpAttack);
        AI.SelectPosition(CardPosition.FaceUpDefence);
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    private List<int> LongyuanDiscardCosts()
    {
        // 有死苏路线时优先把泰阿送墓，否则先弃天威。
        if (CheckAtAdvantage() && Bot.HasInHand(CardId.SwordsoulSacredSummit) && Bot.HasInHand(CardId.SwordsoulOfTaia)
            && !activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && !activatedCardIdList.Contains(CardId.SwordsoulSacredSummit))
            return [CardId.SwordsoulOfTaia];

        int[] tenyi = [CardId.TenyiSpirit_Vishuda, CardId.TenyiSpirit_Ashuna, CardId.TenyiSpirit_Adhara];
        var available = tenyi.Where(Bot.HasInHand).ToList();
        if (available.Count > 0) return available;

        // 统计整个候选组的张数，排除正在发动的龙渊；有多张时保留大灵峰。
        List<int> costs = [CardId.SwordsoulOfTaia, CardId.SwordsoulOfMoYe, CardId.SwordsoulBlackout,
            CardId.SwordsoulStrategistLongyuan, CardId.SwordsoulEmergence];
        if (Bot.Hand.Count(c => c != Card && c.IsCode(costs)) > 1) return costs;
        costs.Insert(costs.Count - 1, CardId.SwordsoulSacredSummit);
        return Bot.Hand.Any(c => c != Card && c.IsCode(costs)) ? costs : [];
    }

    public bool SwordsoulOfTaiaActivate()
    {
        if (Card.Location != CardLocation.MonsterZone) return SelectTaiaGraveSetup();
        // 暗转被除外还能生成衍生物，即使泰阿已被无效也可以支付代价。
        if (Bot.HasInGraveyard(CardId.SwordsoulBlackout) && !activatedCardIdList.Contains(CardId.SwordsoulBlackout))
            AI.SelectCard(CardId.SwordsoulBlackout);
        else
        {
            if (CheckWhetherNegated()) return false;
            var costs = TaiaBanishCosts();
            if (costs.Count == 0) return false;
            AI.SelectCard(costs);
        }

        AI.SelectPosition(CardPosition.FaceUpDefence);
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    private bool SelectTaiaGraveSetup()
    {
        List<int> targets = [];
        if (!Bot.HasInGraveyard(CardId.SwordsoulOfMoYe) && Bot.HasInDeck(CardId.SwordsoulOfMoYe))
        {
            bool baxia = Bot.HasInMonstersZone(CardId.BaxiaBrightnessOfTheYangZing, notDisabled: true,
                faceUp: !activatedCardIdList.Contains(CardId.BaxiaBrightnessOfTheYangZing));
            bool summit = Bot.HasInHand(CardId.SwordsoulSacredSummit) && !activatedCardIdList.Contains(CardId.SwordsoulSacredSummit)
                && Bot.Hand.Any(c => c.Id != CardId.SwordsoulSacredSummit && (c.HasSetcode(SetcodeSwordsoul) || c.HasRace(CardRace.Wyrm)));
            if (baxia || summit) targets.Add(CardId.SwordsoulOfMoYe);
        }
        int[] tenyi = [CardId.TenyiSpirit_Adhara, CardId.TenyiSpirit_Vishuda, CardId.TenyiSpirit_Ashuna];
        targets.AddRange(tenyi.Where(Bot.HasInDeck));
        if (targets.Count == 0) return false;
        AI.SelectCard(targets);
        return true;
    }

    private List<int> TaiaBanishCosts()
    {
        List<int> checkIdList = new List<int>{
            CardId.SwordsoulStrategistLongyuan, CardId.SwordsoulEmergence, CardId.SwordsoulOfTaia, CardId.SwordsoulOfMoYe, CardId.MonkOfTheTenyi,
            CardId.ShamanOfTheTenyi, CardId.SwordsoulSacredSummit, CardId.SwordsoulGrandmaster_Chixiao, CardId.TenyiSpirit_Ashuna, CardId.TenyiSpirit_Vishuda,
            CardId.SwordsoulSinisterSovereign_QixingLongyuan, CardId.SwordsoulSupremeSovereign_Chengying, CardId.DracoBerserkerOfTheTenyi,
            CardId.TenyiSpirit_Adhara
        };

        var duplicates = checkIdList.Where(id => Bot.Graveyard.Count(c => c.IsCode(id)) > 1).ToList();
        return duplicates.Count > 0 ? duplicates : checkIdList.Where(Bot.HasInGraveyard).ToList();
    }

    public bool SwordsoulOfTaiaSummon()
    {
        if (Bot.HasInGraveyard(CardId.SwordsoulBlackout))
        {
            if (!activatedCardIdList.Contains(CardId.SwordsoulOfTaia) && !activatedCardIdList.Contains(CardId.SwordsoulBlackout))
            {
                summoned = true;
                return true;
            }
        }
        if (SummonLevel4ForSynchro())
        {
            summoned = true;
            return true;
        }
        if (CheckWhetherNegated())
        {
            return false;
        }
        if (SwordsoulOfTaiaEffectCheck() && !activatedCardIdList.Contains(CardId.SwordsoulOfTaia))
        {
            summoned = true;
            return true;
        }

        return false;
    }

    public bool SwordsoulOfTaiaEffectCheck(ClientCard exceptTarget = null)
    {
        if (exceptTarget == null)
        {
            exceptTarget = Card;
        }
        return Bot.Graveyard.Count(card => card != exceptTarget && (card.HasSetcode(SetcodeSwordsoul) || card.HasRace(CardRace.Wyrm))) > 0;
    }
}
