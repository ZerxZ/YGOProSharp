namespace WindBot.Game.AI.Decks;

public partial class DogmatikaExecutor
{
    /// <summary>
    /// 记录本连锁中已选作无效对象的怪兽。
    /// </summary>
    public void CheckDeactiveFlag()
    {
        if (Duel.LastChainPlayer == 1 && Util.GetLastChainCard() is { Controller: 1, Location: CardLocation.MonsterZone } last)
            currentNegateMonsterList.Add(last);
    }

    /// <summary>
    /// 合并本连锁中已选择的卡名和已结算的无效效果。
    /// </summary>
    public int CheckCalledbytheGrave(int id) =>
        currentNegatingIdList.Contains(id) || DefaultCheckWhetherCardIdIsNegated(id) ? 1 : 0;

    /// <summary>
    /// 只按实际结算确认的列检查魔陷无效。
    /// </summary>
    /// <param name="isCounter">is counter trap</param>
    /// <param name="target">check target</param>
    /// <returns></returns>
    public bool CheckSpellWillBeNegate(bool isCounter = false, ClientCard target = null) =>
        SpellOrTrapWillBeNegated(target ?? Card, isCounter);

    /// <summary>
    /// 检查当前效果是否会被无效。
    /// </summary>
    public bool CheckWhetherNegated(bool toFieldCheck = false)
    {
        if ((Card.IsSpell() || Card.IsTrap()) && CheckSpellWillBeNegate())
        {
            return true;
        }
        if (DefaultCheckWhetherCardIsNegated(Card))
        {
            return true;
        }
        if (Card.IsMonster() && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
        {
            if ((toFieldCheck && !Card.HasType(CardType.Link)) || Card.IsDefense())
            {
                if (DefaultCheckWhetherNumber41IsActive())
                {
                    return true;
                }
            }
            if (Enemy.HasInSpellZone(CardId.SkillDrain, true, true))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Check whether bot is at advantage.
    /// </summary>
    public bool CheckAtAdvantage()
    {
        if (GetProblematicEnemyMonster() == null &&
            (!Bot.GetMonsters().Any(card => card.IsFaceup() && !card.IsCode(CardId.KnightmareCorruptorIblee)) || (Duel.Player == 0 && Duel.Turn == 1)))
        {
            return true;
        }
        return false;
    }

    public bool CheckShouldNoMoreSpSummon()
    {
        if (CheckAtAdvantage() && enemyResolvedEffectIdList.Contains(_CardId.MaxxC) && DefaultCheckWhetherEnemyCanDraw()
            && Util.IsTurn1OrMain2())
        {
            return CheckDogmatikaCanStopCombo();
        }
        return false;
    }

    public bool CheckShouldNoMoreSpSummon(CardLocation loc)
    {
        if (CheckShouldNoMoreSpSummon()) return true;
        if (!DefaultCheckWhetherEnemyCanDraw() || !Util.IsTurn1OrMain2()) return false;
        if (!CheckDogmatikaCanStopCombo()) return false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && (loc & CardLocation.Hand) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && (loc & (CardLocation.Deck | CardLocation.Extra)) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus) && (loc & (CardLocation.Grave | CardLocation.Removed)) != 0) return true;

        return false;
    }

    public bool CheckDogmatikaCanStopCombo()
    {
        bool successFlag = false;
        successFlag |= Bot.HasInHandOrInSpellZone(CardId.DogmatikaPunishment);
        successFlag |= Bot.GetMonsters().Any(card => card.IsFaceup() && card.Level >= 7 && card.HasRace(CardRace.SpellCaster));
        successFlag |= Bot.HasInHand(CardId.DogmatikaFleurdelis)
            && Bot.GetMonsters().Any(card => card.IsFaceup() && card.HasSetcode(SetcodeDogmatika));
        return successFlag;
    }

    /// <summary>
    /// Check whether last chain card should be disabled.
    /// </summary>
    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        if (lastcard.IsMonster() && lastcard.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        if (notToNegateIdList.Contains(lastcard.Id)) return false;
        if (lastcard.IsCode(_CardId.LockBird))
        {
            bool needToSearch = false;
            List<int> searchEffectIdList = new List<int> { CardId.DogmatikaEcclesia, CardId.NadirServant };
            foreach (int checkId in searchEffectIdList)
            {
                if (Bot.HasInHandOrInSpellZone(checkId) && !activatedCardIdList.Contains(checkId)) needToSearch = true;
            }
            if (discardExtraThisTurn.Contains(CardId.TitanikladTheAshDragon)) needToSearch = true;

            if (!needToSearch) return false;
        }

        return true;
    }

    public bool CheckHasExtraOnField(ClientCard exceptCard = null)
    {
        List<ClientCard> fieldMonsterList = Bot.GetMonsters();
        fieldMonsterList.AddRange(Enemy.GetMonsters());
        bool hasExtraOnField = fieldMonsterList.Any(card => card.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link) && card != exceptCard);
        return hasExtraOnField;
    }
}
