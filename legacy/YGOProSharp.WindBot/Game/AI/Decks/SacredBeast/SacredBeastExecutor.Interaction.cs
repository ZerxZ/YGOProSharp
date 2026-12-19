namespace WindBot.Game.AI.Decks;

internal partial class SacredBeastExecutor
{
    public bool CheckAtAdvantage() =>
        GetProblematicEnemyMonster() == null && Bot.GetMonsters().Any(card => card.IsFaceup());

    public bool AshBlossomActivate() =>
        !CheckWhetherNegated() && CheckLastChainShouldNegated()
            && !(Duel.LastChainPlayer == 1 && Util.GetLastChainCard()?.IsCode(_CardId.MaxxC) == true
                && Duel.Turn > 1 && CheckAtAdvantage())
            && DefaultAshBlossomAndJoyousSpring();

    public bool MaxxCActivate() =>
        !CheckWhetherNegated() && Duel.LastChainPlayer != 0 && DefaultMaxxC();

    public bool CrossoutDesignatorActivate() =>
        !CheckWhetherNegated() && CheckLastChainShouldNegated() && CrossoutMainDeckCard(currentNegateCardList);

    public bool InfiniteImpermanenceActivate() =>
        !CheckWhetherNegated() && TryCounterWithImpermanence(priorityTarget: () => GetProblematicEnemyMonster(canBeTarget: true));

    public bool CalledbytheGraveActivate() =>
        !CheckWhetherNegated() && CheckLastChainShouldNegated()
            && CalledByOnGraveThreat(currentDestroyCardList, CheckAtAdvantage);

    public bool SpellSetCheck() =>
        SetWithImpermanence(avoidNegatedColumns: true);
}
