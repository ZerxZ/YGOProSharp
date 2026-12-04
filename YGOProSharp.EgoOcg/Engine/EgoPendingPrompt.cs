using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;

namespace YGOProSharp.EgoOcg.Engine;

public enum EgoChainContinuation
{
    IdleMainPhase,
    BattlePhase,
    AttackDeclaration
}

public readonly record struct EgoAttackCandidate(EgoCard Card, bool CanDirectAttack);

/// <summary>
/// 强类型判别联合待决策提示：涵盖常规阶段提示与脚本协程挂起产生的交互请求。
/// </summary>
public abstract record EgoPendingPrompt(int Player);

public sealed record EgoIdlePrompt(
    int Player,
    IReadOnlyList<EgoCard> Summonable,
    IReadOnlyList<EgoCard> SpSummonable,
    IReadOnlyList<EgoCard> Reposable,
    IReadOnlyList<EgoCard> MonsterSetable,
    IReadOnlyList<EgoCard> SpellTrapSetable,
    IReadOnlyList<EgoEffect> Activatable,
    bool CanEnterBattle,
    bool CanEnterEnd) : EgoPendingPrompt(Player);

public sealed record EgoBattlePrompt(
    int Player,
    IReadOnlyList<EgoEffect> Activatable,
    IReadOnlyList<EgoAttackCandidate> Attackable,
    bool CanEnterMain2,
    bool CanEnterEnd) : EgoPendingPrompt(Player);

public sealed record EgoChainPrompt(
    int Player,
    IReadOnlyList<EgoEffect> Candidates,
    EgoChainContinuation Continuation) : EgoPendingPrompt(Player);

public sealed record EgoTributePrompt(
    int Player,
    EgoCard TargetCard,
    bool IsSet,
    int RequiredCount,
    IReadOnlyList<EgoCard> Candidates) : EgoPendingPrompt(Player);

public sealed record EgoAttackTargetPrompt(
    int Player,
    EgoCard Attacker,
    IReadOnlyList<EgoCard> Candidates) : EgoPendingPrompt(Player);

public sealed record EgoCardSelectPrompt(
    int Player,
    IReadOnlyList<EgoCard> Candidates,
    int MinCount,
    int MaxCount,
    bool Cancelable,
    string? Message = null) : EgoPendingPrompt(Player);

public sealed record EgoYesNoPrompt(
    int Player,
    string Message,
    uint Description = 0) : EgoPendingPrompt(Player);

public sealed record EgoOptionPrompt(
    int Player,
    IReadOnlyList<string> Options,
    string? Message = null) : EgoPendingPrompt(Player);

public sealed record EgoPositionPrompt(
    int Player,
    EgoCard Card,
    CardPosition AllowedPositions) : EgoPendingPrompt(Player);

/// <summary>
/// 玩家响应编解码辅助：兼容标准 YGOPro 二进制卡片选择帧与单选整数响应。
/// </summary>
public static class EgoResponseDecoder
{
    public static (ushort Action, int Index) DecodeActionResponse(int rawResponse) =>
        ((ushort)(rawResponse & 0xFFFF), (rawResponse >> 16) & 0xFFFF);

    public static int EncodeIdleCommand(EgoIdleCommand command, int index = 0) =>
        (int)command | (index << 16);

    public static int EncodeBattleCommand(EgoBattleCommand command, int index = 0) =>
        (int)command | (index << 16);

    public static byte[] EncodeCardSelection(params byte[] candidateIndices)
    {
        byte[] payload = new byte[1 + candidateIndices.Length];
        payload[0] = (byte)candidateIndices.Length;
        candidateIndices.CopyTo(payload, 1);
        return payload;
    }

    public static bool TrySelectCards(
        ReadOnlySpan<byte> responseBytes,
        int responseInt,
        IReadOnlyList<EgoCard> candidates,
        int min,
        int max,
        out List<EgoCard> selected)
    {
        selected = [];
        HashSet<int> used = [];

        if (responseBytes.Length >= 2 &&
            responseBytes[0] >= min &&
            responseBytes[0] <= max &&
            responseBytes.Length >= 1 + responseBytes[0])
        {
            int count = responseBytes[0];
            bool valid = true;
            for (int i = 0; i < count; i++)
            {
                int idx = responseBytes[1 + i];
                if ((uint)idx >= (uint)candidates.Count || !used.Add(idx))
                {
                    valid = false;
                    break;
                }
                selected.Add(candidates[idx]);
            }

            if (valid)
                return true;

            selected.Clear();
        }

        if (min <= 1 && max >= 1 && (uint)responseInt < (uint)candidates.Count)
        {
            selected.Add(candidates[responseInt]);
            return true;
        }

        return false;
    }
}
