namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    /// <summary>
    /// Always active in opponent's turn.
    /// </summary>
    protected bool DefaultMaxxC()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Duel.Player == 1;
    }
    /// <summary>
    /// Always disable opponent's effect except some cards like UpstartGoblin
    /// </summary>
    protected bool DefaultAshBlossomAndJoyousSpring()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        int[] ignoreList = {
            _CardId.MacroCosmos,
            _CardId.UpstartGoblin,
            _CardId.CyberEmergency,
            _CardId.TheAgentOfCreationVenus
        };
        if (Util.GetLastChainCard().IsCode(ignoreList))
            return false;
        if (Util.GetLastChainCard().HasSetcode(_Setcode.Danger) && Util.GetLastChainCard().Location == CardLocation.Hand) // Danger! archtype hand effect
            return false;
        return Duel.LastChainPlayer == 1;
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
        bool Available(ClientCard card) => !AI.IsTag || !TagInterruptions.Covered(Duel, card);

        if (Duel.Player == 1)
        {
            ClientCard target = Enemy.MonsterZone.Where(Available).GetShouldBeDisabledBeforeItUseEffectMonster();
            if (target != null)
                return target;
        }

        ClientCard LastChainCard = Util.GetLastChainCard();

        if (LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.MonsterZone && Available(LastChainCard) &&
            !LastChainCard.IsDisabled() && !LastChainCard.IsShouldNotBeTarget() && !LastChainCard.IsShouldNotBeSpellTrapTarget())
        {
            return LastChainCard;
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
