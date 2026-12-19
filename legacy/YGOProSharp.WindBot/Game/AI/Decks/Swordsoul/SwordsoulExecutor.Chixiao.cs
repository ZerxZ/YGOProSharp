namespace WindBot.Game.AI.Decks;

public partial class SwordsoulExecutor
{
    public bool SwordsoulGrandmaster_ChixiaoActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.SwordsoulGrandmaster_Chixiao, 1))
            return TryChixiaoNegation();

        int search = ChooseChixiaoSearch(out bool banish);
        if (search == 0) return false;
        AI.SelectCard(search);
        if (banish) AI.SelectOption(1);
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    private bool TryChixiaoNegation()
    {
        if (CheckWhetherNegated()) return false;
        var targets = ChixiaoNegateTargets();
        if (targets.Count == 0) return false;

        // 先支付除外代价，再指定无效对象。没有墓地候选时沿用原本的手牌选择回退。
        var costs = Bot.Graveyard.Where(c => c.HasSetcode(SetcodeSwordsoul) || c.HasRace(CardRace.Wyrm)).ToList();
        if (costs.Count > 0) SelectChixiaoCost(costs);
        AI.SelectNextCard(targets);
        activatedCardIdList.Add(Card.Id);
        return true;
    }

    private List<ClientCard> ChixiaoNegateTargets()
    {
        var targets = GetMonsterListForTargetNegate(canBeMonsterTarget: true);
        if (targets.Count > 0) currentNegateMonsterList.Add(targets[0]);
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            if (Duel.Player == 0 && Bot.HasAttackingMonster())
                targets.AddRange(Enemy.GetMonsters().Where(c => c.IsFaceup() && c.IsMonsterDangerous()));
            if (Duel.Player == 1 && Enemy.BattlingMonster?.IsMonsterInvincible() == true)
                targets.Add(Enemy.BattlingMonster);
        }
        if (Bot.HasInMonstersZone(CardId.SwordsoulSupremeSovereign_Chengying, notDisabled: true, faceUp: true)
            && !activatedCardIdList.Contains(CardId.SwordsoulSupremeSovereign_Chengying) && Enemy.Graveyard.Count > 0
            && (GetProblematicEnemyMonster() != null || (Duel.Phase == DuelPhase.End && Duel.Player == 1)))
            targets.AddRange(ChengyingTriggerTargets());
        return targets;
    }

    private List<ClientCard> ChengyingTriggerTargets()
    {
        var targets = Enemy.GetMonsters().Where(c => c.IsFaceup() && c.HasType(CardType.Effect)
            && !c.IsShouldNotBeMonsterTarget() && !c.IsShouldNotBeTarget()).ToList();
        if (targets.Count > 0)
        {
            targets.Sort(CardContainer.CompareCardAttack);
            targets.Reverse();
            return targets;
        }
        // 缺少对方对象时，可用己方攻击力较低的效果怪兽引发承影。
        var allies = Bot.GetMonsters().Where(c => c.IsFaceup() && c.HasType(CardType.Effect)
            && !c.IsDisabled() && c != Card && !c.IsCode(CardId.SwordsoulSupremeSovereign_Chengying)).ToList();
        allies.Sort(CardContainer.CompareCardAttack);
        return allies;
    }

    private void SelectChixiaoCost(List<ClientCard> costs)
    {
        if (Duel.Player == 0 && !activatedCardIdList.Contains(CardId.SwordsoulBlackout)
            && costs.FirstOrDefault(c => c.IsCode(CardId.SwordsoulBlackout)) is { } blackout)
        {
            AI.SelectCard(blackout);
            return;
        }

        int[] duplicates = [CardId.SwordsoulEmergence, CardId.SwordsoulOfTaia, CardId.SwordsoulOfMoYe,
            CardId.SwordsoulStrategistLongyuan, CardId.MonkOfTheTenyi, CardId.TenyiSpirit_Adhara,
            CardId.TenyiSpirit_Vishuda, CardId.TenyiSpirit_Ashuna];
        int[] fallback = [CardId.SwordsoulEmergence, CardId.MonkOfTheTenyi, CardId.ShamanOfTheTenyi,
            CardId.SwordsoulOfTaia, CardId.SwordsoulStrategistLongyuan, CardId.SwordsoulOfMoYe,
            CardId.TenyiSpirit_Adhara, CardId.TenyiSpirit_Vishuda, CardId.TenyiSpirit_Ashuna];
        var chosen = duplicates.Select(id => costs.Where(c => c.IsCode(id)).ToList()).FirstOrDefault(group => group.Count > 1)
            ?? fallback.Select(id => costs.Where(c => c.IsCode(id)).ToList()).FirstOrDefault(group => group.Count > 0);
        AI.SelectCard(chosen ?? Util.ShuffleList(costs));
    }

    private int ChooseChixiaoSearch(out bool banish)
    {
        banish = false;
        int[] priority = [CardId.SwordsoulBlackout, CardId.SwordsoulOfMoYe, CardId.SwordsoulOfTaia,
            CardId.SwordsoulEmergence, CardId.SwordsoulStrategistLongyuan];
        int fallback = priority.FirstOrDefault(id => Bot.HasInDeck(id) && !Bot.HasInHand(id));
        if (CheckAtAdvantage())
        {
            if (DefaultCheckWhetherEnemyCanDraw() && Util.IsTurn1OrMain2()
                && enemyResolvedEffectIdList.Any(id => id is _CardId.MaxxC or _CardId.MulcharmyPurulia
                    or _CardId.MulcharmyFuwalos or _CardId.MulcharmyNyalus))
            {
                if (Bot.HasInDeck(CardId.SwordsoulBlackout)) return CardId.SwordsoulBlackout;
                if (fallback != 0) return fallback;
            }
            int extender = ChixiaoSynchroExtender();
            if (extender != 0) return extender;
        }

        // 龙渊在场且缺少衍生物时，改为除外暗转。
        banish = !Bot.HasInMonstersZone(CardId.SwordsoulToken) && Bot.HasInMonstersZone(CardId.SwordsoulStrategistLongyuan)
            && Bot.HasInDeck(CardId.SwordsoulBlackout) && !activatedCardIdList.Contains(CardId.SwordsoulBlackout);
        return banish ? CardId.SwordsoulBlackout : fallback;
    }

    private int ChixiaoSynchroExtender()
    {
        if (activatedCardIdList.Contains(CardId.SwordsoulStrategistLongyuan)) return 0;
        if (!Bot.HasInHand(CardId.SwordsoulStrategistLongyuan))
            return SwordsoulOfMoYeEffectCheck() && Bot.HasInDeck(CardId.SwordsoulStrategistLongyuan)
                ? CardId.SwordsoulStrategistLongyuan : 0;

        if (activatedCardIdList.Contains(CardId.SwordsoulOfTaia) || activatedCardIdList.Contains(CardId.SwordsoulSacredSummit))
            return 0;
        bool taia = Bot.HasInHandOrInGraveyard(CardId.SwordsoulOfTaia);
        bool summit = Bot.HasInHand(CardId.SwordsoulSacredSummit);
        if (taia && !summit && Bot.HasInDeck(CardId.SwordsoulSacredSummit)) return CardId.SwordsoulSacredSummit;
        if (!taia && summit && Bot.HasInDeck(CardId.SwordsoulOfTaia)) return CardId.SwordsoulOfTaia;
        return 0;
    }
}
