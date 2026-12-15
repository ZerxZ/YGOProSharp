namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    /// <summary>
    /// 合并本连锁中已选择的卡名和已结算的无效效果。
    /// </summary>
    public int CheckCalledbytheGrave(int id) =>
        currentNegatingIdList.Contains(id) || DefaultCheckWhetherCardIdIsNegated(id) ? 1 : 0;

    public void CheckEnemyMoveGrave()
    {
        if (Duel.LastChainPlayer == 1)
        {
            ClientCard card = Util.GetLastChainCard();
            if (Duel.LastChainLocation == CardLocation.Grave && card.Location == CardLocation.Grave)
            {
                Logger.DebugWriteLine("===Exosister: enemy activate effect from GY.");
                enemyMoveGrave = true;
            }
            else if (affectGraveCardIdList.Contains(card.Id))
            {
                Logger.DebugWriteLine("===Exosister: enemy activate effect that affect GY.");
                enemyMoveGrave = true;
            }
            else
            {
                foreach (ClientCard targetCard in Duel.LastChainTargets)
                {
                    if (targetCard.Location == CardLocation.Grave)
                    {
                        Logger.DebugWriteLine("===Exosister: enemy target cards of GY.");
                        enemyMoveGrave = true;
                        break;
                    }
                }
            }
        }
    }

    /// <summary>
    /// Check exosister's relative card. 0 for error.
    /// </summary>
    public int CheckExosisterMentionCard(int id)
    {
        if (!ExosisterMentionTable.ContainsKey(id))
        {
            return 0;
        }
        return ExosisterMentionTable[id];
    }

    /// <summary>
    /// Check whether last chain card should be disabled.
    /// </summary>
    public bool CheckLastChainShouldNegated()
    {
        ClientCard lastcard = Util.GetLastChainCard();
        if (lastcard == null || lastcard.Controller != 1) return false;
        if (lastcard.IsMonster() && lastcard.HasSetcode(SetcodeTimeLord) && Duel.Phase == DuelPhase.Standby) return false;
        return true;
    }

    /// <summary>
    /// Check whether opposite use Maxx-C, and thus make less operation.
    /// </summary>
    public bool CheckLessOperation()
    {
        return CheckAtAdvantage()
            && enemyResolvedEffectIdList.Contains(_CardId.MaxxC)
            && DefaultCheckWhetherEnemyCanDraw();
    }

    public bool CheckLessOperation(CardLocation loc)
    {
        if (CheckLessOperation()) return true;
        if (!DefaultCheckWhetherEnemyCanDraw()) return false;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyPurulia) && (loc & CardLocation.Hand) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyFuwalos) && (loc & (CardLocation.Deck | CardLocation.Extra)) != 0) return true;
        if (enemyResolvedEffectIdList.Contains(_CardId.MulcharmyNyalus) && (loc & (CardLocation.Grave | CardLocation.Removed)) != 0) return true;

        return false;
    }

    /// <summary>
    /// Check whether bot is at advantage.
    /// </summary>
    public bool CheckAtAdvantage()
    {
        if (GetProblematicEnemyMonster() == null && Bot.GetMonsters().Any(card => card.IsFaceup()))
        {
            return true;
        }
        return false;
    }

    /// <summary>
    /// Check whether bot is in danger and need to summon monster to defense.
    /// </summary>
    public bool CheckInDanger()
    {
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            int totalAtk = 0;
            foreach (ClientCard m in Enemy.GetMonsters())
            {
                if (m.IsAttack() && !m.Attacked) totalAtk += m.Attack;
            }
            if (totalAtk >= Bot.LifePoints) return true;
        }
        return false;
    }

    /// <summary>
    /// Check whether can be used for xyz summon.
    /// </summary>
    public bool CheckAbleForXyz(ClientCard card)
    {
        return card.IsFaceup() && !card.HasType(CardType.Xyz) && !card.HasType(CardType.Link) && !card.HasType(CardType.Token) && card.Level == 4;
    }

    /// <summary>
    /// Check whether bot can activate martha.
    /// </summary>
    public bool CheckMarthaActivatable()
    {
        return !marthaEffect1Activated && CheckCalledbytheGrave(CardId.ExosisterMartha) == 0 && Bot.HasInDeck(CardId.ExosisterElis)
            && !Bot.GetMonsters().Any(card => card.IsFacedown() || !card.HasType(CardType.Xyz));
    }

    /// <summary>
    /// check enemy's dangerous card in grave
    /// </summary>
    public List<ClientCard> CheckDangerousCardinEnemyGrave(bool onlyMonster = false)
    {
        List<ClientCard> result = Enemy.Graveyard.GetMatchingCards(card =>
        (!onlyMonster || card.IsMonster()) && card.HasSetcode(SetcodeOrcust)).ToList();
        return result;
    }

    /// <summary>
    /// 只按实际结算确认的列检查魔陷无效。
    /// </summary>
    /// <param name="isCounter">is counter trap</param>
    /// <param name="target">check target</param>
    /// <returns></returns>
    public bool SpellNegatable(bool isCounter = false, ClientCard target = null) =>
        SpellOrTrapWillBeNegated(target ?? Card, isCounter);

    /// <summary>
    /// 检查当前效果是否会被无效。
    /// </summary>
    public bool CheckWhetherNegated(bool disablecheck = true)
    {
        if (Card.IsSpell() || Card.IsTrap())
        {
            if (SpellNegatable()) return true;
        }
        if (CheckCalledbytheGrave(Card.Id) > 0)
        {
            return true;
        }
        if (Card.IsMonster() && Card.Location == CardLocation.MonsterZone && Card.IsDefense())
        {
            if (DefaultCheckWhetherNumber41IsActive())
            {
                return true;
            }
        }
        if (disablecheck)
        {
            return Card.IsDisabled();
        }
        return false;
    }
}
