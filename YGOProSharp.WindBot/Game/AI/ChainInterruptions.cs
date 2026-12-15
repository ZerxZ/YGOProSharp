using Id = WindBot.Game.AI.DefaultExecutor._CardId;

namespace WindBot.Game.AI;

/// <summary>按当前连锁和公开的取对象消息判断是否需要再交一次无效。不要按卡号合并不同怪兽。</summary>
internal static class ChainInterruptions
{
    internal static bool TargetsMonster(int code) => code is Id.EffectVeiler or Id.InfiniteImpermanence
        or Id.BreakthroughSkill or Id.GhostMournerMoonlitChill;

    private static bool CountersPrevious(int code) => code is Id.AshBlossom or Id.GhostBelle
        or Id.SolemnJudgment or Id.SolemnStrike or Id.SolemnWarning;

    private static bool Pending(Duel duel, int index) =>
        duel.IsPendingLink(index + 1) && !duel.NegatedChainIndexList.Contains(index + 1);

    // 选对象时，本方的泡影可能已经入链。按实际发动的场上实体查找，不能取列表末尾的卡号。
    internal static ClientCard ActiveMonster(Duel duel)
    {
        for (int i = duel.CurrentChainInfo.Count - 1; i >= 0; --i)
        {
            var link = duel.CurrentChainInfo[i];
            if (link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.MonsterZone
                && link.RelatedCard is { Controller: 1, Location: CardLocation.MonsterZone } card
                && card.IsFaceup() && Pending(duel, i) && !Covered(duel, card))
                return card;
        }
        return null;
    }

    internal static bool Covered(Duel duel, ClientCard target)
    {
        if (target is not { Controller: 1, Location: CardLocation.MonsterZone })
            return false;
        if (target.IsDisabled())
            return true;
        // 后发先结算。怪兽在泡影上方再次发动时，下面的泡影来不及拦住这次效果。
        var chain = duel.CurrentChainInfo;
        bool countered = false;
        for (int i = chain.Count - 1; i >= 0; --i)
        {
            if (!Pending(duel, i))
                continue;
            var link = chain[i];
            if (link.ActivatePlayer == 0 && TargetsMonster(link.ActivateId) && link.Targets.Contains(target))
                return true;
            if (link.ActivatePlayer == 1 && link.ActivateLocation == CardLocation.MonsterZone
                && link.RelatedCard == target)
            {
                // 灰流丽等只对应紧邻的上一环，不占用同名卡或其他发动的目标。
                if (i + 1 >= chain.Count || !Pending(duel, i + 1) || chain[i + 1].ActivatePlayer != 0
                    || !CountersPrevious(chain[i + 1].ActivateId))
                    return false;
                countered = true;
            }
        }
        return countered;
    }

    internal static bool Redundant(GameAI ai, ClientCard card)
    {
        int code = card.Id;
        var duel = ai.Duel;
        if (card.Location == CardLocation.Hand && ai.Executor is DefaultExecutor executor
            && executor.HandTrapBlocked(code))
            return true;

        // 幽鬼兔会破坏发动卡，但不无效它。避免炸到己方，同时不把它当作已交康。
        if (CountersPrevious(code) || code == Id.GhostOgreAndSnowRabbit)
        {
            int last = duel.CurrentChainInfo.Count - 1;
            if (!duel.IsBuildingChain || last < 0)
                return false;
            var link = duel.CurrentChainInfo[last];
            if (link.ActivatePlayer == 0)
                return true;
            if (code == Id.GhostOgreAndSnowRabbit)
                return false;
            return !Pending(duel, last) || code == Id.AshBlossom
                && link.ActivateLocation == CardLocation.MonsterZone
                && link.RelatedCard.Location == CardLocation.MonsterZone && link.RelatedCard.IsDisabled();
        }

        if (!TargetsMonster(code))
            return false;
        bool covered = false;
        foreach (var target in duel.Fields[1].MonsterZone)
        {
            if (target == null || !target.IsFaceup())
                continue;
            if (target.HasType(CardType.Normal) && !target.HasType(CardType.Effect))
                continue;
            if (!Covered(duel, target))
                return false;
            covered = true;
        }
        return covered;
    }
}
