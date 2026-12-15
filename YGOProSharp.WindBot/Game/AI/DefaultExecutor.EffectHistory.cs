namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private readonly TurnRestrictions _restrictions = new();
    private readonly HashSet<ClientCard> _retaliatingC = [];

    // 保留派生卡组读取或追加本回合已结算效果的接口。
    protected List<int> resolvedEffectIdList = [];
    protected List<int> enemyResolvedEffectIdList = [];
    protected List<int> infiniteImpermanenceNegatedColumns = [];

    public override void OnNewTurn()
    {
        infiniteImpermanenceNegatedColumns.Clear();
        resolvedEffectIdList.Clear();
        enemyResolvedEffectIdList.Clear();
        _restrictions.StartTurn(Duel.Turn);
        if (Duel.Turn <= 1)
            _retaliatingC.Clear();
        base.OnNewTurn();
    }

    public override void OnPlayerHint(int player, int hintType, int description)
    {
        base.OnPlayerHint(player, hintType, description);
        if (player != 0 && player != 1)
            return;
        ClientField field = (player == 0) ? Bot : Enemy;
        if (hintType == (int)PlayerHintType.DescAdd)
            field.HintDescriptions.Add(description);
        else if (hintType == (int)PlayerHintType.DescRemove)
            field.HintDescriptions.Remove(description);
    }

    public override void OnHintZone(int player, int zone)
    {
        base.OnHintZone(player, zone);
        var chain = Duel.GetCurrentSolvingChainInfo();
        if (chain?.IsActivateCode(_CardId.InfiniteImpermanence) != true)
            return;

        // 位 8～12 对应魔陷区五列。对手的列号要镜像到我方视角。
        for (int i = 0; i < 5; i++)
            if ((zone & (0x100 << i)) != 0)
                infiniteImpermanenceNegatedColumns.Add(chain.ActivatePlayer == 0 ? i : 4 - i);
    }

    public override void OnChainSolved(int chainIndex)
    {
        if (Duel.GetCurrentSolvingChainInfo() is { } chain && !Duel.IsCurrentSolvingChainNegated())
            RecordResolvedEffect(chain);
        base.OnChainSolved(chainIndex);
    }

    private void RecordResolvedEffect(ChainInfo chain)
    {
        if (chain.IsActivateCode(_CardId.LockBird))
            resolvedEffectIdList.Add(_CardId.LockBird);
        if (chain.IsActivateCode(_CardId.DifferentDimensionGround))
            resolvedEffectIdList.Add(_CardId.DifferentDimensionGround);
        // 只记录禁止除外的快速效果，忽略从墓地特殊召唤的效果。
        if (chain.IsActivateCode(_CardId.ArtifactLancea)
            && chain.ActivateDescription == Util.GetStringId(_CardId.ArtifactLancea, 1))
            resolvedEffectIdList.Add(_CardId.ArtifactLancea);
        if (chain.IsActivateCode(_CardId.DimensionShifter))
            _restrictions.ApplyShifter();

        if (chain.ActivatePlayer != 1)
            return;

        if (chain.IsActivateCode(_CardId.MaxxC))
            enemyResolvedEffectIdList.Add(_CardId.MaxxC);
        if (chain.IsActivateCode(_CardId.MulcharmyPurulia))
            enemyResolvedEffectIdList.Add(_CardId.MulcharmyPurulia);
        if (chain.IsActivateCode(_CardId.MulcharmyFuwalos))
            enemyResolvedEffectIdList.Add(_CardId.MulcharmyFuwalos);
        if (chain.IsActivateCode(_CardId.MulcharmyNyalus))
            enemyResolvedEffectIdList.Add(_CardId.MulcharmyNyalus);
        if (chain.IsActivateCode(_CardId.MistakenArrest))
            _restrictions.ApplyMistakenArrest(onOpponentTurn: Duel.Player == 1);
    }

    public override void OnMove(ClientCard card, int previousControler, int previousLocation, int currentControler, int currentLocation)
    {
        if (card != null)
        {
            if ((currentLocation & (int)CardLocation.MonsterZone) == 0 || card.IsFacedown())
                _retaliatingC.Remove(card);

            // 发动卡可能已离场，按连锁快照判断来源。
            if (currentLocation == (int)CardLocation.Removed && Duel.GetCurrentSolvingChainInfo() is { } chain)
            {
                int originId = card.Data is { Alias: > 0 } data ? data.Alias : card.Id;
                if (chain.IsActivateCode(_CardId.CalledByTheGrave))
                    _restrictions.ApplyCalledBy(originId);
                if (chain.IsActivateCode(_CardId.CrossoutDesignator))
                    _restrictions.ApplyCrossout(originId);
            }
        }
        base.OnMove(card, previousControler, previousLocation, currentControler, currentLocation);
    }

    public override void OnPosChange(ClientCard card, int previousPosition, int currentPosition)
    {
        if (card != null && (currentPosition & (int)CardPosition.FaceDown) != 0)
            _retaliatingC.Remove(card);
        base.OnPosChange(card, previousPosition, currentPosition);
    }

    public override void OnSpSummoned()
    {
        // 应战的 G 只有靠自身效果特殊召唤时才会把送墓改为除外。
        var chain = Duel.GetCurrentSolvingChainInfo();
        if (chain?.IsActivateCode(_CardId.RetaliatingC) == true && !Duel.IsCurrentSolvingChainNegated())
        {
            foreach (var card in Duel.LastSummonedCards)
                if (card?.IsCode(_CardId.RetaliatingC) == true)
                    _retaliatingC.Add(card);
        }
        base.OnSpSummoned();
    }
}
