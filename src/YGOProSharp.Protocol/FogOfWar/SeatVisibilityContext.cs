namespace YGOProSharp.Protocol.FogOfWar;

/// <summary>接收协议视图的席位身份。</summary>
public enum ViewerRole
{
    Duelist = 0,
    Spectator = 1,
}

/// <summary>
/// 视角与战争迷雾策略描述符。
/// 严禁向任何在线席位（含管理员或观战者）透视对手暗牌、里侧除外卡、2v2 非执子队友未公开手牌/里侧额外卡组或牌堆洗牌顺序。
/// </summary>
public readonly record struct SeatVisibilityContext(
    ViewerRole Role,
    byte LogicalTeamSide,
    bool IsActiveTeamHolder,
    bool IsTagDuel)
{
    public const byte LocationDeck = 0x01;
    public const byte LocationHand = 0x02;
    public const byte LocationMonsterZone = 0x04;
    public const byte LocationSpellZone = 0x08;
    public const byte LocationGrave = 0x10;
    public const byte LocationRemoved = 0x20;
    public const byte LocationExtra = 0x40;
    public const byte LocationOverlay = 0x80;
    public const byte PositionFaceUpMask = 0x05;
    public const byte PositionFaceDownMask = 0x0A;

    /// <summary>
    /// 判定给定控制器、区域与表示形式下的卡面身份对当前观察者是否合法可见。
    /// </summary>
    public bool CanSeeCardIdentity(byte cardControllerSide, byte location, byte position)
    {
        // 超量素材与墓地属于公开区域
        if ((location & (LocationOverlay | LocationGrave)) != 0)
        {
            return true;
        }

        // 任何席位均不得通过常规场面视图透视主卡组牌序
        if ((location & LocationDeck) != 0)
        {
            return false;
        }

        bool isFaceUp = (position & PositionFaceUpMask) != 0;
        bool isFaceDown = (position & PositionFaceDownMask) != 0;

        if (Role == ViewerRole.Spectator)
        {
            if ((location & LocationHand) != 0)
            {
                return isFaceUp;
            }

            return !isFaceDown;
        }

        // 对手方的未公开手牌、里侧场上卡、里侧额外卡组与里侧除外卡严格遮蔽
        if (cardControllerSide != LogicalTeamSide)
        {
            if ((location & LocationHand) != 0)
            {
                return isFaceUp;
            }

            return !isFaceDown;
        }

        // 2v2 Tag Duel 中，非当前执子队友可见己方场上暗牌，但不能透视执子队友未公开手牌、里侧额外与里侧除外卡
        if (IsTagDuel && !IsActiveTeamHolder)
        {
            if ((location & LocationHand) != 0)
            {
                return isFaceUp;
            }

            if ((location & (LocationExtra | LocationRemoved)) != 0 && isFaceDown)
            {
                return false;
            }
        }

        return true;
    }
}
