namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool DestinyHeroDestroyPhoenixEnforcerEffect()
    {
        if (Card.Location == CardLocation.Grave)
            return true;
        var target = Util.GetProblematicEnemyCard(2500);
        if (target == null || Util.ChainContainPlayer(0))
        {
            if (!ShouldUsePhoenixDestruction())
                return false;
            target = Util.GetBestEnemyCard();
        }

        PhoenixTarget = target;
        return target != null;
    }

    private bool ShouldUsePhoenixDestruction() =>
        DefaultOnBecomeTarget() || Bot.UnderAttack || Duel.Phase == DuelPhase.End ||
        Duel.Player == 0 && Util.IsTurn1OrMain2() || Duel.Player == 1 && Enemy.GetMonsterCount() >= 2;

    private ClientCard SelectPhoenixDestruction(IList<ClientCard> cards)
    {
        if (PhoenixTarget == null || Duel.GetCurrentSolvingChainInfo() is not { ActivatePlayer: 0 } solving ||
            !solving.IsActivateCode(CardId.DestinyHeroDestroyPhoenixEnforcer))
            return null;

        // 第一问只能选己方卡。第二问的预定目标可能已在更高连锁离场。
        var phoenix = cards.FirstOrDefault(c => c.Controller == 0 && c.IsCode(CardId.DestinyHeroDestroyPhoenixEnforcer));
        if (phoenix != null)
            return phoenix;
        if (!cards.Any(c => c.Controller == 1))
            return null;

        var target = PhoenixTarget;
        PhoenixTarget = null;
        if (cards.Contains(target) && target.Controller == 1)
            return target;
        var threat = Util.GetProblematicEnemyCard();
        if (threat != null && cards.Contains(threat))
            return threat;
        var best = Util.GetBestEnemyCard();
        if (best != null && cards.Contains(best))
            return best;
        return cards.First(c => c.Controller == 1);
    }

    public override void OnChainEnd()
    {
        PhoenixTarget = null;
        base.OnChainEnd();
    }
}
