using System.Buffers.Binary;
using System.Globalization;
using System.Text.Json.Serialization;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Wire;
using YGOProSharp.RoomServer.Topology;

namespace YGOProSharp.RoomServer.Duel;

public sealed record ProjectedFieldCardDto(
    string Zone,
    int Slot,
    bool FaceUp,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] uint? Code);

public sealed record ProjectedSideDto(
    int Lp,
    int HandCount,
    int DeckCount,
    int ExtraCount,
    int GraveCount,
    IReadOnlyList<ProjectedFieldCardDto> Field);

public sealed record ProjectedBoardDto(
    string Summary,
    int Turn,
    string Phase,
    int ActiveSeat,
    IReadOnlyList<ProjectedSideDto> Sides);

/// <summary>
/// 单局权威盘面追踪与战争迷雾视图投影器。
/// 服务端仅维护一份内部盘面镜像，每次向席位或观战者序列化前严格调用 SeatVisibilityContext.CanSeeCardIdentity 裁剪暗牌卡密。
/// </summary>
public sealed class DuelBoardProjection
{
    private sealed record ZoneCard(uint Code, byte Position);

    private readonly int[] _lp = [8000, 8000];
    private readonly int[] _deckCount = [0, 0];
    private readonly int[] _handCount = [0, 0];
    private readonly int[] _extraCount = [0, 0];
    private readonly int[] _graveCount = [0, 0];
    private readonly ZoneCard?[,] _monsterZones = new ZoneCard?[2, 7];
    private readonly ZoneCard?[,] _spellZones = new ZoneCard?[2, 8];

    public DuelBoardProjection(int startLpTeamA, int startLpTeamB)
    {
        _lp[0] = startLpTeamA;
        _lp[1] = startLpTeamB;
    }

    public int Turn { get; private set; }
    public byte TurnTeamSide { get; private set; }
    public ushort CurrentPhase { get; private set; }
    public string LastSummary { get; private set; } = "对局初始化中";

    public void RegisterInitialDeckCounts(byte teamSide, int mainDeckCount, int extraDeckCount)
    {
        if (teamSide > 1) return;
        _deckCount[teamSide] += Math.Max(0, mainDeckCount);
        _extraCount[teamSide] += Math.Max(0, extraDeckCount);
    }

    public void ApplyEngineMessage(DuelMessageId id, ReadOnlySpan<byte> rawBody, DuelWireFormat wireFormat)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        switch (id)
        {
            case DuelMessageId.Start when rawBody.Length >= 10:
                _lp[0] = BinaryPrimitives.ReadInt32LittleEndian(rawBody.Slice(2, 4));
                _lp[1] = BinaryPrimitives.ReadInt32LittleEndian(rawBody.Slice(6, 4));
                LastSummary = "对局开始";
                break;

            case DuelMessageId.NewTurn when rawBody.Length >= 1:
                Turn++;
                TurnTeamSide = (byte)(rawBody[0] & 1);
                LastSummary = $"第 {Turn} 回合开始";
                break;

            case DuelMessageId.NewPhase when rawBody.Length >= 2:
                CurrentPhase = BinaryPrimitives.ReadUInt16LittleEndian(rawBody[..2]);
                LastSummary = FormatPhaseLabel(CurrentPhase);
                break;

            case DuelMessageId.Draw when rawBody.Length >= (modern ? 5 : 2):
            {
                byte team = (byte)(rawBody[0] & 1);
                int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(rawBody.Slice(1, 4)) : rawBody[1];
                _deckCount[team] = Math.Max(0, _deckCount[team] - count);
                _handCount[team] += count;
                LastSummary = $"阵营 {team + 1} 抽 {count} 张卡";
                break;
            }

            case DuelMessageId.Damage when rawBody.Length >= 5:
            {
                byte team = (byte)(rawBody[0] & 1);
                int amount = BinaryPrimitives.ReadInt32LittleEndian(rawBody.Slice(1, 4));
                _lp[team] = Math.Max(0, _lp[team] - amount);
                LastSummary = $"阵营 {team + 1} 受到 {amount} 点伤害";
                break;
            }

            case DuelMessageId.PayLpCost when rawBody.Length >= 5:
            {
                byte team = (byte)(rawBody[0] & 1);
                int amount = BinaryPrimitives.ReadInt32LittleEndian(rawBody.Slice(1, 4));
                _lp[team] = Math.Max(0, _lp[team] - amount);
                LastSummary = $"阵营 {team + 1} 支付 {amount} LP";
                break;
            }

            case DuelMessageId.Recover when rawBody.Length >= 5:
            {
                byte team = (byte)(rawBody[0] & 1);
                int amount = BinaryPrimitives.ReadInt32LittleEndian(rawBody.Slice(1, 4));
                _lp[team] += amount;
                LastSummary = $"阵营 {team + 1} 回复 {amount} LP";
                break;
            }

            case DuelMessageId.LpUpdate when rawBody.Length >= 5:
            {
                byte team = (byte)(rawBody[0] & 1);
                _lp[team] = Math.Max(0, BinaryPrimitives.ReadInt32LittleEndian(rawBody.Slice(1, 4)));
                LastSummary = $"阵营 {team + 1} LP 变更";
                break;
            }

            case DuelMessageId.Move when rawBody.Length >= (modern ? 28 : 16):
                ApplyMove(rawBody, modern);
                break;

            case DuelMessageId.PosChange when rawBody.Length >= 9:
            {
                uint code = BinaryPrimitives.ReadUInt32LittleEndian(rawBody[..4]);
                byte con = (byte)(rawBody[4] & 1);
                byte loc = rawBody[5];
                byte seq = rawBody[6];
                byte newPos = rawBody[8];
                SetFieldSlot(con, loc, seq, new ZoneCard(code, newPos));
                LastSummary = "卡片表示形式变更";
                break;
            }

            case DuelMessageId.Summoning when rawBody.Length >= 4:
                LastSummary = "通常召唤宣言";
                break;

            case DuelMessageId.SpSummoning when rawBody.Length >= 4:
                LastSummary = "特殊召唤宣言";
                break;

            case DuelMessageId.Chaining:
                LastSummary = "效果发动入链";
                break;

            case DuelMessageId.Attack:
                LastSummary = "攻击宣言";
                break;

            case DuelMessageId.TagSwap when rawBody.Length >= (modern ? 21 : 9):
            {
                byte team = (byte)(rawBody[0] & 1);
                if (modern)
                {
                    _deckCount[team] = (int)BinaryPrimitives.ReadUInt32LittleEndian(rawBody.Slice(1, 4));
                    _extraCount[team] = (int)BinaryPrimitives.ReadUInt32LittleEndian(rawBody.Slice(5, 4));
                    _handCount[team] = (int)BinaryPrimitives.ReadUInt32LittleEndian(rawBody.Slice(13, 4));
                }
                else
                {
                    _deckCount[team] = rawBody[1];
                    _extraCount[team] = rawBody[2];
                    _handCount[team] = rawBody[4];
                }

                LastSummary = $"阵营 {team + 1} 切换执子搭档";
                break;
            }

            case DuelMessageId.Win when rawBody.Length >= 1:
                LastSummary = rawBody[0] <= 1 ? $"阵营 {rawBody[0] + 1} 获胜" : "平局";
                break;
        }
    }

    public ProjectedBoardDto ProjectFor(SeatVisibilityContext viewer, SeatTopology topology)
    {
        var sides = new ProjectedSideDto[2];
        for (byte team = 0; team < 2; team++)
        {
            var field = new List<ProjectedFieldCardDto>();
            for (int slot = 0; slot < 7; slot++)
            {
                if (_monsterZones[team, slot] is ZoneCard card)
                {
                    bool faceUp = (card.Position & SeatVisibilityContext.PositionFaceUpMask) != 0;
                    bool canSee = viewer.CanSeeCardIdentity(team, SeatVisibilityContext.LocationMonsterZone, card.Position);
                    field.Add(new ProjectedFieldCardDto("monster", slot, faceUp, canSee ? card.Code : null));
                }
            }

            for (int slot = 0; slot < 8; slot++)
            {
                if (_spellZones[team, slot] is ZoneCard card)
                {
                    bool faceUp = (card.Position & SeatVisibilityContext.PositionFaceUpMask) != 0;
                    bool canSee = viewer.CanSeeCardIdentity(team, SeatVisibilityContext.LocationSpellZone, card.Position);
                    field.Add(new ProjectedFieldCardDto("spell", slot, faceUp, canSee ? card.Code : null));
                }
            }

            sides[team] = new ProjectedSideDto(
                Lp: _lp[team],
                HandCount: _handCount[team],
                DeckCount: _deckCount[team],
                ExtraCount: _extraCount[team],
                GraveCount: _graveCount[team],
                Field: field);
        }

        int activeSeat = topology.GetActiveSeatForTeam(TurnTeamSide);
        return new ProjectedBoardDto(LastSummary, Turn, FormatPhaseCode(CurrentPhase), activeSeat, sides);
    }

    private void ApplyMove(ReadOnlySpan<byte> body, bool modern)
    {
        uint code = BinaryPrimitives.ReadUInt32LittleEndian(body[..4]);
        byte prevCon = (byte)(body[4] & 1);
        byte prevLoc = body[5];
        int prevSeq = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(6, 4)) : body[6];

        byte currCon = (byte)((modern ? body[14] : body[8]) & 1);
        byte currLoc = modern ? body[15] : body[9];
        int currSeq = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(16, 4)) : body[10];
        byte currPos = modern ? (byte)BinaryPrimitives.ReadInt32LittleEndian(body.Slice(20, 4)) : body[11];

        RemoveFromLocation(prevCon, prevLoc, prevSeq);
        AddToLocation(currCon, currLoc, currSeq, new ZoneCard(code, currPos));
    }

    private void RemoveFromLocation(byte team, byte location, int sequence)
    {
        if ((location & SeatVisibilityContext.LocationOverlay) != 0) return;
        switch (location)
        {
            case SeatVisibilityContext.LocationDeck: _deckCount[team] = Math.Max(0, _deckCount[team] - 1); break;
            case SeatVisibilityContext.LocationHand: _handCount[team] = Math.Max(0, _handCount[team] - 1); break;
            case SeatVisibilityContext.LocationExtra: _extraCount[team] = Math.Max(0, _extraCount[team] - 1); break;
            case SeatVisibilityContext.LocationGrave: _graveCount[team] = Math.Max(0, _graveCount[team] - 1); break;
            case SeatVisibilityContext.LocationMonsterZone:
            case SeatVisibilityContext.LocationSpellZone:
                SetFieldSlot(team, location, sequence, null);
                break;
        }
    }

    private void AddToLocation(byte team, byte location, int sequence, ZoneCard card)
    {
        if ((location & SeatVisibilityContext.LocationOverlay) != 0) return;
        switch (location)
        {
            case SeatVisibilityContext.LocationDeck: _deckCount[team]++; break;
            case SeatVisibilityContext.LocationHand: _handCount[team]++; break;
            case SeatVisibilityContext.LocationExtra: _extraCount[team]++; break;
            case SeatVisibilityContext.LocationGrave: _graveCount[team]++; break;
            case SeatVisibilityContext.LocationMonsterZone:
            case SeatVisibilityContext.LocationSpellZone:
                SetFieldSlot(team, location, sequence, card);
                break;
        }
    }

    private void SetFieldSlot(byte team, byte location, int sequence, ZoneCard? card)
    {
        if (location == SeatVisibilityContext.LocationMonsterZone && (uint)sequence < 7u)
        {
            _monsterZones[team, sequence] = card;
        }
        else if (location == SeatVisibilityContext.LocationSpellZone && (uint)sequence < 8u)
        {
            _spellZones[team, sequence] = card;
        }
    }

    private static string FormatPhaseCode(ushort phase) => phase switch
    {
        0x01 => "draw",
        0x02 => "standby",
        0x04 => "main1",
        0x08 => "battleStart",
        0x10 => "battleStep",
        0x20 => "damage",
        0x40 => "damageCalc",
        0x80 => "battle",
        0x100 => "main2",
        0x200 => "end",
        _ => "init",
    };

    private static string FormatPhaseLabel(ushort phase) => phase switch
    {
        0x01 => "抽卡阶段",
        0x02 => "准备阶段",
        0x04 => "主要阶段 1",
        0x08 => "战斗开始步骤",
        0x10 => "战斗步骤",
        0x100 => "主要阶段 2",
        0x200 => "结束阶段",
        _ => string.Create(CultureInfo.InvariantCulture, $"阶段 0x{phase:X}"),
    };
}
