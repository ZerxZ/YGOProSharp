using Id = WindBot.Game.AI.DefaultExecutor._CardId;

namespace WindBot.Game.AI;

/// <summary>按当前连锁和公开的取对象消息判断是否需要再交一次无效。不要按卡号合并不同怪兽。</summary>
internal static class TagInterruptions
{
    internal static bool TargetsMonster(int code) => code is Id.EffectVeiler or Id.InfiniteImpermanence
        or Id.BreakthroughSkill or Id.GhostMournerMoonlitChill;

    internal static bool Covered(Duel duel, ClientCard target)
    {
        if (target is not { Controller: 1, Location: CardLocation.MonsterZone })
            return false;
        if (target.IsDisabled())
            return true;
        for (int i = 0; i < duel.CurrentChainInfo.Count; ++i)
        {
            var link = duel.CurrentChainInfo[i];
            if (link.ActivatePlayer == 0 && TargetsMonster(link.ActivateId)
                && duel.IsPendingLink(i + 1) && !duel.NegatedChainIndexList.Contains(i + 1)
                && link.Targets.Contains(target))
                return true;
        }
        return false;
    }

    internal static bool Redundant(Duel duel, int code)
    {
        // 直接响应上一环的无效不能打断本方，新的对方连锁则单独判断。
        if (code is Id.AshBlossom or Id.GhostBelle or Id.SolemnJudgment or Id.SolemnStrike or Id.SolemnWarning)
        {
            int link = duel.CurrentChainInfo.Count;
            return duel.IsBuildingChain && link > 0 && (duel.CurrentChainInfo[^1].ActivatePlayer == 0
                || duel.NegatedChainIndexList.Contains(link));
        }

        if (!TargetsMonster(code))
            return false;
        bool covered = false;
        foreach (var target in duel.Fields[1].MonsterZone)
        {
            if (target == null || !target.IsFaceup())
                continue;
            if (!Covered(duel, target))
                return false;
            covered = true;
        }
        return covered;
    }
}
