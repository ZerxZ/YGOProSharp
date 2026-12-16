namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private static bool DependsOnDraw(int code) => code is _CardId.MaxxC or _CardId.MulcharmyPurulia
        or _CardId.MulcharmyFuwalos or _CardId.MulcharmyNyalus or _CardId.LockBird;

    internal static bool IsCommonHandTrap(int code) => DependsOnDraw(code) || code is _CardId.AshBlossom
        or _CardId.GhostBelle or _CardId.GhostOgreAndSnowRabbit or _CardId.EffectVeiler
        or _CardId.GhostMournerMoonlitChill or _CardId.InfiniteImpermanence or _CardId.NibiruThePrimalBeing;

    // 复用本回合已结算的锁鸟和指名者记录，避免自定义规则在确定无收益时仍丢手牌。
    internal bool HandTrapBlocked(int code) => IsCommonHandTrap(code)
        && (DefaultCheckWhetherCardIdIsNegated(code) || DependsOnDraw(code) && !DefaultCheckWhetherBotCanDraw());

    /// <summary>
    /// 对方回合仍能抽卡时才发动增殖的 G。
    /// </summary>
    protected bool DefaultMaxxC()
    {
        if (DefaultCheckWhetherCardIsNegated(Card) || !DefaultCheckWhetherBotCanDraw()) return false;
        return Duel.Player == 1;
    }
    /// <summary>
    /// Always disable opponent's effect except some cards like UpstartGoblin
    /// </summary>
    protected bool DefaultAshBlossomAndJoyousSpring()
    {
        var last = Util.GetLastChainCard();
        if (last == null || Duel.LastChainPlayer != 1 || DefaultCheckWhetherCardIsNegated(Card)) return false;
        int[] ignoreList = {
            _CardId.MacroCosmos,
            _CardId.UpstartGoblin,
            _CardId.CyberEmergency,
            _CardId.TheAgentOfCreationVenus
        };
        if (last.IsCode(ignoreList))
            return false;
        return !last.HasSetcode(_Setcode.Danger) || last.Location != CardLocation.Hand;
    }
    /// <summary>
    /// Always activate unless the activating card is disabled
    /// </summary>
    protected bool DefaultGhostOgreAndSnowRabbit()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Util.GetLastChainCard() != null && Util.GetLastChainCard().IsDisabled())
            return false;
        return DefaultTrap();
    }
    /// <summary>
    /// Always disable opponent's effect
    /// </summary>
    protected bool DefaultGhostBelleAndHauntedMansion()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return DefaultTrap();
    }
    /// <summary>
    /// Same as DefaultBreakthroughSkill
    /// </summary>
    protected bool DefaultEffectVeiler()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        ClientCard LastChainCard = Util.GetLastChainCard();
        if (LastChainCard != null && (LastChainCard.IsCode(_CardId.GalaxySoldier) && Enemy.Hand.Count >= 3
                                || LastChainCard.IsCode(_CardId.EffectVeiler, _CardId.InfiniteImpermanence)))
            return false;
        return DefaultBreakthroughSkill();
    }
    /// <summary>
    /// Chain common hand traps
    /// </summary>
    protected bool DefaultCalledByTheGrave()
    {
        int[] targetList =
        {
            _CardId.MaxxC,
            _CardId.LockBird,
            _CardId.GhostOgreAndSnowRabbit,
            _CardId.AshBlossom,
            _CardId.GhostBelle,
            _CardId.EffectVeiler,
            _CardId.ArtifactLancea
        };
        if (Duel.LastChainPlayer == 1)
        {
            foreach (int id in targetList)
            {
                if (Util.GetLastChainCard().IsCode(id))
                {
                    AI.SelectCard(id);
                    return UniqueFaceupSpell();
                }
            }
        }
        return false;
    }
    /// <summary>
    /// Default InfiniteImpermanence effect
    /// </summary>
    protected bool DefaultInfiniteImpermanence()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        // TODO: disable s & t
        ClientCard LastChainCard = Util.GetLastChainCard();
        if (LastChainCard != null && (LastChainCard.IsCode(_CardId.GalaxySoldier) && Enemy.Hand.Count >= 3
                                || LastChainCard.IsCode(_CardId.EffectVeiler, _CardId.InfiniteImpermanence)))
            return false;
        return DefaultDisableMonster();
    }
    /// <summary>
    /// Chain the enemy monster, or disable monster like Rescue Rabbit.
    /// </summary>
    protected bool DefaultBreakthroughSkill()
    {
        if (!DefaultUniqueTrap())
            return false;
        return DefaultDisableMonster();
    }
    /// <summary>
    /// Chain the enemy monster, or disable monster like Rescue Rabbit.
    /// </summary>
    protected bool DefaultDisableMonster()
    {
        ClientCard target = DefaultGetDisableMonsterTarget();
        if (target == null)
            return false;

        AI.SelectCard(target);
        return true;
    }

    /// <summary>
    /// Return the enemy monster that should be disabled by the default logic.
    /// </summary>
    protected ClientCard DefaultGetDisableMonsterTarget()
    {
        bool Available(ClientCard card) => !ChainInterruptions.Covered(Duel, card);

        // 先处理正在发动的效果，再考虑提前无效尚未发动的怪兽。
        var last = Duel.CurrentChainInfo.Count == 0 ? Util.GetLastChainCard() : ChainInterruptions.ActiveMonster(Duel);
        if (last is { Controller: 1, Location: CardLocation.MonsterZone } && last.IsFaceup() && Available(last)
            && !last.IsShouldNotBeTarget() && !last.IsShouldNotBeSpellTrapTarget())
            return last;

        if (Duel.Player == 1)
        {
            ClientCard target = Enemy.MonsterZone.Where(Available).GetShouldBeDisabledBeforeItUseEffectMonster();
            if (target != null)
                return target;
        }

        if (Bot.BattlingMonster != null && Enemy.BattlingMonster != null)
        {
            if (Available(Enemy.BattlingMonster) && !Enemy.BattlingMonster.IsDisabled() && Enemy.BattlingMonster.IsCode(_CardId.EaterOfMillions))
            {
                return Enemy.BattlingMonster;
            }
        }

        if (Duel.Phase == DuelPhase.BattleStart && Duel.Player == 1)
        {
            ClientCard target = Enemy.MonsterZone.GetFirstMatchingCard(card =>
                card.IsCode(_CardId.NumberS39UtopiaTheLightning) && !card.IsDisabled() && Available(card));
            if (target != null)
                return target;
        }

        return null;
    }
}
