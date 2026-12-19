using YGOProSharp.Protocol.FogOfWar;

namespace YGOProSharp.RoomServer.Topology;

/// <summary>房间赛制模式。</summary>
public enum RoomMatchMode
{
    Single1v1 = 0,
    Match1v1 = 1,
    Tag2v2 = 2,
}

/// <summary>
/// 1v1 与 2v2 Tag 席位拓扑与执子权轮换模型（与单局引擎生命周期完全解耦）。
/// 2v2 Tag 约定：席位 0、1 为 A 队（逻辑阵营 0），席位 2、3 为 B 队（逻辑阵营 1）；
/// 对齐 tag_duel.cpp：Turn 1 先攻由席位 0 首发、后攻由席位 3 持手牌待命，Turn 2 触发 TagSwap(1) 切入席位 2，实现 0 -> 2 -> 1 -> 3 轮转。
/// </summary>
public sealed class SeatTopology
{
    private readonly int[] _activeTeamHolderIndex;

    public SeatTopology(RoomMatchMode mode)
    {
        Mode = mode;
        SeatCount = mode == RoomMatchMode.Tag2v2 ? 4 : 2;
        _activeTeamHolderIndex = mode == RoomMatchMode.Tag2v2 ? [0, 1] : [0, 0];
    }

    public RoomMatchMode Mode { get; }
    public int SeatCount { get; }
    public bool IsTag => Mode == RoomMatchMode.Tag2v2;

    public byte GetTeamSideForSeat(int seatIndex)
    {
        ValidateSeat(seatIndex);
        return !IsTag
            ? (byte)seatIndex
            : (byte)(seatIndex < 2 ? 0 : 1);
    }

    public int GetActiveSeatForTeam(byte teamSide)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(teamSide, (byte)1);
        if (!IsTag)
        {
            return teamSide;
        }

        int offset = _activeTeamHolderIndex[teamSide];
        return teamSide == 0 ? offset : 2 + offset;
    }

    public int RotateTeamHolder(byte teamSide)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(teamSide, (byte)1);
        if (IsTag)
        {
            _activeTeamHolderIndex[teamSide] ^= 1;
        }

        return GetActiveSeatForTeam(teamSide);
    }

    public void ResetActiveHolders()
    {
        _activeTeamHolderIndex[0] = 0;
        _activeTeamHolderIndex[1] = IsTag ? 1 : 0;
    }

    public SeatVisibilityContext CreateVisibilityForSeat(int seatIndex)
    {
        byte team = GetTeamSideForSeat(seatIndex);
        bool isActiveHolder = GetActiveSeatForTeam(team) == seatIndex;
        return new SeatVisibilityContext(ViewerRole.Duelist, team, isActiveHolder, IsTag);
    }

    public SeatVisibilityContext CreateSpectatorVisibility() =>
        new(ViewerRole.Spectator, LogicalTeamSide: 0, IsActiveTeamHolder: false, IsTag);

    private void ValidateSeat(int seatIndex)
    {
        if ((uint)seatIndex >= (uint)SeatCount)
        {
            throw new ArgumentOutOfRangeException(nameof(seatIndex), $"Seat index must be within [0, {SeatCount - 1}].");
        }
    }
}
