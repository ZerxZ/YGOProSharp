namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private protected bool EffectWillBeNegated(bool disablecheck, bool toFieldCheck, CardType type)
    {
        bool monster = type == 0 ? Card.IsMonster() : (type & CardType.Monster) != 0;
        bool spellOrTrap = type == 0 ? Card.IsSpell() || Card.IsTrap() : (type & (CardType.Spell | CardType.Trap)) != 0;
        if (spellOrTrap && toFieldCheck && SpellOrTrapWillBeNegated(Card, (type & CardType.Counter) != 0))
            return true;
        if (DefaultCheckWhetherCardIsNegated(Card)) return true;
        if (monster && (toFieldCheck || Card.Location == CardLocation.MonsterZone))
        {
            if ((toFieldCheck && (type & CardType.Link) == 0 || Card.IsDefense())
                && DefaultCheckWhetherNumber41IsActive()) return true;
            if (Enemy.HasInSpellZone(_CardId.SkillDrain, true)) return true;
        }
        return disablecheck && Card.Location is CardLocation.MonsterZone or CardLocation.SpellZone
            && Card.IsDisabled() && Card.IsFaceup();
    }

    /// <summary>主卡组中的同名卡才能用于抹杀之指名者。</summary>
    private protected bool CrossoutMainDeckCard(List<ClientCard> pending)
    {
        if (Util.GetLastChainCard() is not { } last) return false;
        if (last.IsMonster() && last.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
            return false;
        return DeclareCrossout(pending);
    }

    private protected List<ClientCard> DangerousGraveCards(bool onlyMonster)
    {
        const int orcust = 0x11b, phantom = 0xdb, horus = 0x19d, darkWorld = 0x6, skyStriker = 0x115;
        var cards = Enemy.Graveyard.Where(c => !onlyMonster || c.IsMonster()).ToList();
        var threats = cards.Where(c => c.HasSetcode(orcust) || c.HasSetcode(phantom)
            || c.HasSetcode(horus) || c.HasSetcode(darkWorld) || c.HasSetcode(skyStriker));
        var other = cards.Where(c => c.Id is 99937011 or 63542003 or 9411399 or 28954097 or 30680659 or 32731036);
        return threats.Union(other).ToList();
    }

    /// <summary>墓穴优先无效同名怪兽，再抢先除外对方选中的墓地对象。空连锁时只处理指定威胁。</summary>
    private protected bool CalledByOnGraveThreat(List<ClientCard> pending, Func<bool> atAdvantage)
    {
        ClientCard target = null;
        if (Duel.LastChainPlayer == 1)
        {
            var last = Util.GetLastChainCard();
            if (last?.IsMonster() == true)
            {
                int code = last.GetOriginCode();
                if (code == 0 || DefaultCheckWhetherCardIdIsNegated(code)) return false;
                if (last.IsCode(_CardId.MaxxC) && Duel.Turn > 1 && atAdvantage()) return false;
                target = Enemy.Graveyard.FirstOrDefault(c => c.IsMonster() && c.GetOriginCode() == code);
            }
            target ??= Enemy.Graveyard.FirstOrDefault(c => c.IsMonster() && Duel.ChainTargets.Contains(c));
            if (target == null && Duel.ChainTargets.Contains(Card))
                target = Enemy.Graveyard.Where(c => c.IsMonster()).MaxBy(c => c.Attack);
        }
        else
        {
            target = DangerousGraveCards(onlyMonster: true).FirstOrDefault();
        }
        if (target == null) return false;
        if (Card.Location != CardLocation.SpellZone) ChooseSpellTrapZone(Card, true, null);
        AI.SelectCard(target);
        pending.Add(target);
        return true;
    }

    /// <summary>为手中的泡影预留对方表侧魔陷所在的列。</summary>
    private protected bool SetWithImpermanence(bool avoidNegatedColumns)
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        if (!Card.IsTrap() && !Card.HasType(CardType.QuickPlay)) return false;

        List<int> reserved = [];
        if (Bot.HasInHand(_CardId.InfiniteImpermanence))
        {
            int mask = 0;
            for (int i = 0; i < 5; i++)
            {
                if (Enemy.SpellZone[i]?.IsFaceup() != true || Bot.SpellZone[4 - i] != null) continue;
                reserved.Add(4 - i);
                mask |= 1 << (4 - i);
            }
            if (Card.IsCode(_CardId.InfiniteImpermanence))
            {
                AI.SelectPlace(mask);
                return true;
            }
        }
        ChooseSpellTrapZone(Card, avoidNegatedColumns, reserved);
        return true;
    }

    /// <summary>增殖的 G 按是否适用计算，多多迷宝按特召来源和已结算次数累计。</summary>
    private protected int CountDrawsOnSpecialSummon(CardLocation from)
    {
        if (!DefaultCheckWhetherEnemyCanDraw()) return 0;
        int count = enemyResolvedEffectIdList.Contains(_CardId.MaxxC) ? 1 : 0;
        if ((from & CardLocation.Hand) != 0)
            count += enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyPurulia);
        if ((from & (CardLocation.Deck | CardLocation.Extra)) != 0)
            count += enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyFuwalos);
        if ((from & (CardLocation.Grave | CardLocation.Removed)) != 0)
            count += enemyResolvedEffectIdList.Count(id => id == _CardId.MulcharmyNyalus);
        return count;
    }
}
