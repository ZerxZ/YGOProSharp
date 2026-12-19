using System.Buffers.Binary;
using System.Globalization;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Host.Services;

public sealed record SandboxFrameSideDto(string Event, string Summary);

public sealed record SandboxComparisonRowDto(
    int Seq,
    SandboxFrameSideDto? Native,
    SandboxFrameSideDto? Ego,
    bool Equal);

internal sealed record NormalizedSandboxEvent(string Event, string CanonicalKey, string Summary);

/// <summary>
/// 沙盒双核事件脱敏与语义归一化器。
/// 所有原始帧先经过 SeatViewProjector（公开观战者视角）脱敏，仅对公开规则事件生成可读摘要与规范化比对键。
/// </summary>
internal static class SandboxEventNormalizer
{
    private static readonly SeatVisibilityContext PublicSpectator =
        new(ViewerRole.Spectator, LogicalTeamSide: 0, IsActiveTeamHolder: false, IsTagDuel: false);

    public static IEnumerable<NormalizedSandboxEvent> ProjectAndNormalize(
        ReadOnlyMemory<byte> rawMessages,
        DuelWireFormat wireFormat)
    {
        if (rawMessages.IsEmpty)
        {
            yield break;
        }

        IReadOnlyList<DecodedDuelMessage> frames = wireFormat == DuelWireFormat.Classic
            ? ClassicMessageReader.ParseAll(rawMessages)
            : ModernTlvFrameReader.ParseAll(rawMessages);

        foreach (DecodedDuelMessage frame in frames)
        {
            byte[]? sanitized = SeatViewProjector.ProjectMessageBody(frame.Id, frame.Body.Span, wireFormat, PublicSpectator);
            if (sanitized is null)
            {
                continue;
            }

            NormalizedSandboxEvent? normalized = TryNormalize(frame.Id, sanitized, wireFormat == DuelWireFormat.ModernTlv);
            if (normalized is not null)
            {
                yield return normalized;
            }
        }
    }

    public static IReadOnlyList<SandboxComparisonRowDto> AlignAndCompare(
        IReadOnlyList<NormalizedSandboxEvent> nativeEvents,
        IReadOnlyList<NormalizedSandboxEvent> egoEvents)
    {
        int total = Math.Max(nativeEvents.Count, egoEvents.Count);
        var rows = new List<SandboxComparisonRowDto>(total);

        for (int i = 0; i < total; i++)
        {
            NormalizedSandboxEvent? n = i < nativeEvents.Count ? nativeEvents[i] : null;
            NormalizedSandboxEvent? e = i < egoEvents.Count ? egoEvents[i] : null;
            bool equal = n is not null && e is not null && string.Equals(n.CanonicalKey, e.CanonicalKey, StringComparison.Ordinal);

            rows.Add(new SandboxComparisonRowDto(
                Seq: i + 1,
                Native: n is null ? null : new SandboxFrameSideDto(n.Event, n.Summary),
                Ego: e is null ? null : new SandboxFrameSideDto(e.Event, e.Summary),
                Equal: equal));
        }

        return rows;
    }

    private static NormalizedSandboxEvent? TryNormalize(DuelMessageId id, ReadOnlySpan<byte> body, bool modern)
    {
        switch (id)
        {
            case DuelMessageId.NewTurn when body.Length >= 1:
                return new("MSG_NEW_TURN", $"NEW_TURN:{body[0]}", $"回合切换：{(body[0] == 0 ? "先攻方" : "后攻方")}");

            case DuelMessageId.NewPhase when body.Length >= 2:
            {
                ushort phase = BinaryPrimitives.ReadUInt16LittleEndian(body[..2]);
                return new("MSG_NEW_PHASE", $"NEW_PHASE:{phase}", $"进入阶段：{FormatPhase(phase)}");
            }

            case DuelMessageId.Draw when body.Length >= (modern ? 5 : 2):
            {
                byte player = body[0];
                int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4)) : body[1];
                return new("MSG_DRAW", $"DRAW:{player}:{count}", $"{FormatSide(player)} 抽 {count} 张卡（暗牌已脱敏）");
            }

            case DuelMessageId.Move when body.Length >= (modern ? 28 : 16):
            {
                uint code = BinaryPrimitives.ReadUInt32LittleEndian(body[..4]);
                byte prevCon = body[4];
                byte prevLoc = body[5];
                byte currCon = modern ? body[14] : body[8];
                byte currLoc = modern ? body[15] : body[9];
                string cardLabel = code == 0 ? "暗牌" : string.Create(CultureInfo.InvariantCulture, $"#{code}");
                return new(
                    "MSG_MOVE",
                    $"MOVE:{code}:{prevCon}:{prevLoc}->{currCon}:{currLoc}",
                    $"卡片移动：{cardLabel}（{FormatLocation(prevLoc)} → {FormatLocation(currLoc)}）");
            }

            case DuelMessageId.Summoning when body.Length >= 4:
            {
                uint code = BinaryPrimitives.ReadUInt32LittleEndian(body[..4]);
                return new("MSG_SUMMONING", $"SUMMONING:{code}", string.Create(CultureInfo.InvariantCulture, $"通常召唤宣言：#{code}"));
            }

            case DuelMessageId.Summoned:
                return new("MSG_SUMMONED", "SUMMONED", "通常召唤成功");

            case DuelMessageId.SpSummoning when body.Length >= 4:
            {
                uint code = BinaryPrimitives.ReadUInt32LittleEndian(body[..4]);
                return new("MSG_SPSUMMONING", $"SPSUMMONING:{code}", code == 0 ? "里侧特殊召唤宣言" : string.Create(CultureInfo.InvariantCulture, $"特殊召唤宣言：#{code}"));
            }

            case DuelMessageId.SpSummoned:
                return new("MSG_SPSUMMONED", "SPSUMMONED", "特殊召唤成功");

            case DuelMessageId.Chaining when body.Length >= 4:
            {
                uint code = BinaryPrimitives.ReadUInt32LittleEndian(body[..4]);
                return new("MSG_CHAINING", $"CHAINING:{code}", string.Create(CultureInfo.InvariantCulture, $"效果入链宣言：#{code}"));
            }

            case DuelMessageId.Chained when body.Length >= 1:
                return new("MSG_CHAINED", $"CHAINED:{body[0]}", $"连锁 {body[0]} 确认入链");

            case DuelMessageId.ChainSolving when body.Length >= 1:
                return new("MSG_CHAIN_SOLVING", $"CHAIN_SOLVING:{body[0]}", $"开始结算连锁 {body[0]}");

            case DuelMessageId.ChainSolved when body.Length >= 1:
                return new("MSG_CHAIN_SOLVED", $"CHAIN_SOLVED:{body[0]}", $"连锁 {body[0]} 结算完成");

            case DuelMessageId.ChainEnd:
                return new("MSG_CHAIN_END", "CHAIN_END", "连锁处理结束");

            case DuelMessageId.PayLpCost when body.Length >= 5:
            {
                int amt = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4));
                return new("MSG_PAY_LPCOST", $"PAY_LP:{body[0]}:{amt}", $"{FormatSide(body[0])} 支付 {amt} LP 代价");
            }

            case DuelMessageId.Damage when body.Length >= 5:
            {
                int amt = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4));
                return new("MSG_DAMAGE", $"DAMAGE:{body[0]}:{amt}", $"{FormatSide(body[0])} 受到 {amt} 点伤害");
            }

            case DuelMessageId.Recover when body.Length >= 5:
            {
                int amt = BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4));
                return new("MSG_RECOVER", $"RECOVER:{body[0]}:{amt}", $"{FormatSide(body[0])} 回复 {amt} LP");
            }

            case DuelMessageId.Win when body.Length >= 2:
                return new("MSG_WIN", $"WIN:{body[0]}:{body[1]}", body[0] > 1 ? "对局平局" : $"{FormatSide(body[0])} 获胜");

            default:
                return null;
        }
    }

    private static string FormatSide(byte side) => side == 0 ? "先攻方" : "后攻方";

    private static string FormatPhase(ushort phase) => phase switch
    {
        0x01 => "抽卡阶段",
        0x02 => "准备阶段",
        0x04 => "主要阶段 1",
        0x08 => "战斗开始步骤",
        0x10 => "战斗步骤",
        0x100 => "主要阶段 2",
        0x200 => "结束阶段",
        _ => string.Create(CultureInfo.InvariantCulture, $"0x{phase:X}"),
    };

    private static string FormatLocation(byte loc) => loc switch
    {
        0x01 => "卡组",
        0x02 => "手牌",
        0x04 => "怪兽区",
        0x08 => "魔陷区",
        0x10 => "墓地",
        0x20 => "除外区",
        0x40 => "额外卡组",
        _ => "场上",
    };
}
