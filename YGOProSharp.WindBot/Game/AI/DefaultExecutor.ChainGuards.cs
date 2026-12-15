namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private static readonly int[] FieldWipes = [
        _CardId.EvilswarmExcitonKnight, _CardId.BlackRoseDragon, _CardId.JudgmentDragon,
        _CardId.TopologicTrisbaena, _CardId.EvenlyMatched, _CardId.DivineArsenalAAZEUS_SkyThunder
    ];

    protected bool DefaultOnBecomeTarget() => DefaultOnBecomeTarget(Card);

    protected bool DefaultOnBecomeTarget(ClientCard card)
    {
        if (card == null)
            return false;
        if (Util.IsChainTarget(card) || Util.ChainContainsCard(FieldWipes))
            return true;

        // 全场效果没有取对象消息。只根据已经发动的连锁环判断对手单向清场。
        return card.Location switch
        {
            CardLocation.MonsterZone => Util.ChainContainsCard(_CardId.DarkHole)
                || Util.ChainContainsCard(_CardId.InterruptedKaijuSlumber)
                || Util.ChainContainsCard(_CardId.Raigeki, player: 1)
                || card.IsAttack() && OpponentChoseStorm(0),
            CardLocation.SpellZone => Util.ChainContainsCard(_CardId.HarpiesFeatherDuster, player: 1)
                || Util.ChainContainsCard(_CardId.DarkMagicAttack, player: 1)
                || OpponentChoseStorm(1),
            _ => false
        };
    }

    private bool OpponentChoseStorm(int option) =>
        Duel.CurrentChainInfo.Any(chain => chain.ActivatePlayer == 1
            && chain.IsActivateCode(_CardId.LightningStorm)
            && chain.HasAnnounce(Util.GetStringId(_CardId.LightningStorm, option)));

    /// <summary>
    /// Chain enemy activation or summon.
    /// </summary>
    protected bool DefaultTrap()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return (Duel.LastChainPlayer == -1 && Duel.LastSummonPlayer != 0) || Duel.LastChainPlayer == 1;
    }

    /// <summary>
    /// Activate when avail and no other our trap card in this chain or face-up.
    /// </summary>
    protected bool DefaultUniqueTrap()
    {
        if (Util.HasChainedTrap(0))
            return false;

        return UniqueFaceupSpell();
    }

    /// <summary>
    /// Activate Bottomless Trap Hole only if a summoned monster still needs handling.
    /// </summary>
    protected bool DefaultBottomlessTrapHole()
    {
        if (!DefaultUniqueTrap())
            return false;

        return Duel.LastSummonedCards.Any(card =>
            card.Controller == 1 &&
            card.Attack >= 1500 &&
            !IsCardAlreadyHandledInCurrentChain(card));
    }

    /// <summary>
    /// Check whether one of our earlier chain links will already neutralize this card.
    /// </summary>
    protected bool IsCardAlreadyHandledInCurrentChain(ClientCard card)
    {
        if (card == null)
            return false;

        bool targetedByOwnInterruption =
            Duel.CurrentChainInfo.Any(chain =>
                chain.ActivatePlayer == 0 &&
                chain.Targets.Contains(card) &&
                chain.IsCode(
                    _CardId.BookOfMoon,
                    _CardId.CompulsoryEvacuationDevice,
                    _CardId.EnemyController,
                    _CardId.DimensionalPrison,
                    _CardId.RingOfDestruction,
                    _CardId.RaigekiBreak,
                    _CardId.KarmaCut,
                    _CardId.SakuretsuArmor,
                    _CardId.Crackdown,
                    _CardId.DogmatikaPunishment,
                    _CardId.PaleozoicDinomischus,
                    _CardId.DracobackTheDragonSteed,
                    _CardId.PhoenixWingWindBlast));
        if (targetedByOwnInterruption)
            return true;

        bool ownAttackPositionBoardInterruption =
            card.Controller == 1 &&
            card.Location == CardLocation.MonsterZone &&
            card.IsAttack() &&
            Duel.CurrentChainInfo.Any(chain =>
                chain.ActivatePlayer == 0 &&
                chain.IsCode(
                    _CardId.DrowningMirrorForce,
                    _CardId.BlazingMirrorForce,
                    _CardId.StormingMirrorForce,
                    _CardId.MirrorForce));
        if (ownAttackPositionBoardInterruption)
            return true;

        bool ownPositionSpecificMirrorForce =
            card.Controller == 1 &&
            card.Location == CardLocation.MonsterZone &&
            Duel.CurrentChainInfo.Any(chain =>
                chain.ActivatePlayer == 0 &&
                (chain.IsCode(_CardId.QuakingMirrorForce) &&
                    card.IsAttack() &&
                    !card.HasType(CardType.Link) ||
                chain.IsCode(_CardId.DarkMirrorForce) &&
                    card.IsDefense()));
        if (ownPositionSpecificMirrorForce)
            return true;

        bool ownTorrentialTribute =
            card.Controller == 1 &&
            card.Location == CardLocation.MonsterZone &&
            Duel.CurrentChainInfo.Any(chain =>
                chain.ActivatePlayer == 0 &&
                chain.IsCode(_CardId.TorrentialTribute));
        if (ownTorrentialTribute)
            return true;

        bool ownBottomlessTrapHole =
            card.Controller == 1 &&
            Duel.LastSummonedCards.Contains(card) &&
            card.Attack >= 1500 &&
            Duel.CurrentChainInfo.Any(chain =>
                chain.ActivatePlayer == 0 &&
                chain.IsCode(_CardId.BottomlessTrapHole));
        if (ownBottomlessTrapHole)
            return true;

        return false;
    }

    /// <summary>
    /// Check no other our spell or trap card with same name face-up.
    /// </summary>
    protected bool UniqueFaceupSpell()
    {
        return !Bot.GetSpells().Any(card => card.IsCode(Card.Id) && card.IsFaceup());
    }

    /// <summary>
    /// Check no other our monster card with same name face-up.
    /// </summary>
    protected bool UniqueFaceupMonster()
    {
        return !Bot.GetMonsters().Any(card => card.IsCode(Card.Id) && card.IsFaceup());
    }

    /// <summary>
    /// Dumb way to avoid the bot chain in mess.
    /// </summary>
    protected bool DefaultDontChainMyself()
    {
        if (Type != ExecutorType.Activate)
            return true;
        if (Executors.Any(exec => exec.Type == Type && Card.IsOriginalCode(exec.CardId)))
            return false;
        return Duel.LastChainPlayer != 0;
    }
}
