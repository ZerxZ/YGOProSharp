using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Protocol.FogOfWar;

/// <summary>
/// 全仓唯一战争迷雾线协议脱敏投影器（SeatViewProjector）。
/// 采用显式白名单策略：所有含卡密或物理槽位的事件逐项脱敏，未列入白名单的内部/未知操作码一律丢弃（返回 null）。
/// </summary>
public static class SeatViewProjector
{
    private const uint ClassicPublicCardBit = 0x80000000u;

    public static byte[]? ProjectMessageBody(
        DuelMessageId messageId,
        ReadOnlySpan<byte> body,
        DuelWireFormat wireFormat,
        SeatVisibilityContext viewer,
        byte? retryTargetTeamSide = null,
        Func<byte, byte, int, byte>? resolveCardPosition = null)
    {
        if (DuelMessageClassifier.IsPlayerPrompt(messageId))
        {
            byte promptTeam = messageId switch
            {
                DuelMessageId.Retry => retryTargetTeamSide ?? 0xFF,
                DuelMessageId.SelectSum when wireFormat == DuelWireFormat.Classic => body.Length > 1 ? body[1] : (byte)0xFF,
                _ => body.IsEmpty ? (byte)0xFF : body[0],
            };

            bool canReceivePrompt = viewer.Role == ViewerRole.Duelist
                && viewer.LogicalTeamSide == promptTeam
                && (!viewer.IsTagDuel || viewer.IsActiveTeamHolder);

            return canReceivePrompt
                ? PromptPayloadSanitizer.SanitizeForRecipient(messageId, body, wireFormat, promptTeam, resolveCardPosition)
                : null;
        }

        return messageId switch
        {
            DuelMessageId.MissedEffect => ProjectPrivateOwnerOnly(body, viewer),
            DuelMessageId.Hint => ProjectHint(body, viewer),
            DuelMessageId.ConfirmCards => ProjectConfirmCards(body, wireFormat, viewer),
            DuelMessageId.ConfirmDecktop or DuelMessageId.ConfirmExtratop =>
                SeatViewBoardEventSanitizer.SanitizeExcavatedTopCards(body, wireFormat),
            DuelMessageId.UpdateData => QueryPayloadSanitizer.SanitizeUpdateData(body, wireFormat, viewer),
            DuelMessageId.UpdateCard => QueryPayloadSanitizer.SanitizeUpdateCard(body, wireFormat, viewer),
            DuelMessageId.Set => SeatViewBoardEventSanitizer.MaskLeadingCardCode(body, minLength: 4),
            DuelMessageId.SpSummoning => SeatViewBoardEventSanitizer.MaskSpSummoning(body, wireFormat, viewer),
            DuelMessageId.PosChange => SeatViewBoardEventSanitizer.MaskPosChange(body, viewer),
            DuelMessageId.Swap => SeatViewBoardEventSanitizer.MaskSwap(body, wireFormat, viewer),
            DuelMessageId.DeckTop => SeatViewBoardEventSanitizer.MaskDeckTop(body, wireFormat),
            DuelMessageId.Chaining => SeatViewBoardEventSanitizer.SanitizeChaining(body, wireFormat),
            DuelMessageId.RandomSelected => SeatViewBoardEventSanitizer.SanitizeRandomSelected(body, wireFormat, viewer),
            DuelMessageId.BecomeTarget => SeatViewBoardEventSanitizer.SanitizeBecomeTarget(body, wireFormat),
            DuelMessageId.CardHint => SeatViewBoardEventSanitizer.ProjectCardHint(body, wireFormat, viewer),
            DuelMessageId.ReloadField => SeatViewBoardEventSanitizer.SanitizeReloadField(body, wireFormat, viewer),
            DuelMessageId.Draw => MaskDraw(body, wireFormat, viewer),
            DuelMessageId.ShuffleHand or DuelMessageId.ShuffleExtra => MaskCardCodeList(body, wireFormat, viewer),
            DuelMessageId.Move => MaskMove(body, wireFormat, viewer),
            DuelMessageId.TagSwap => MaskTagSwap(body, wireFormat, viewer),

            // 显式核验不含隐藏卡密与牌堆顺序泄漏的纯公开协议事件白名单
            DuelMessageId.Waiting or
            DuelMessageId.Start or
            DuelMessageId.Win or
            DuelMessageId.ShuffleDeck or
            (DuelMessageId)34 or
            DuelMessageId.SwapGraveDeck or
            DuelMessageId.ShuffleSetCard or
            DuelMessageId.ReverseDeck or
            DuelMessageId.NewTurn or
            DuelMessageId.NewPhase or
            DuelMessageId.FieldDisabled or
            DuelMessageId.Summoning or
            DuelMessageId.Summoned or
            DuelMessageId.SpSummoned or
            DuelMessageId.FlipSummoning or
            DuelMessageId.FlipSummoned or
            DuelMessageId.Chained or
            DuelMessageId.ChainSolving or
            DuelMessageId.ChainSolved or
            DuelMessageId.ChainEnd or
            DuelMessageId.ChainNegated or
            DuelMessageId.ChainDisabled or
            DuelMessageId.Damage or
            DuelMessageId.Recover or
            DuelMessageId.Equip or
            DuelMessageId.LpUpdate or
            (DuelMessageId)95 or
            DuelMessageId.CardTarget or
            DuelMessageId.CancelTarget or
            DuelMessageId.PayLpCost or
            DuelMessageId.AddCounter or
            DuelMessageId.RemoveCounter or
            DuelMessageId.Attack or
            DuelMessageId.Battle or
            DuelMessageId.AttackDisabled or
            DuelMessageId.DamageStepStart or
            DuelMessageId.DamageStepEnd or
            DuelMessageId.TossCoin or
            DuelMessageId.TossDice or
            DuelMessageId.HandRes or
            DuelMessageId.AiName or
            DuelMessageId.ShowHint or
            DuelMessageId.PlayerHint or
            DuelMessageId.MatchKill => body.ToArray(),

            // 内部过程消息（如 CardSelected=80）及任何未知扩展操作码默认拦截
            _ => null,
        };
    }

    private static byte[]? ProjectPrivateOwnerOnly(ReadOnlySpan<byte> body, SeatVisibilityContext viewer)
    {
        if (body.IsEmpty)
        {
            return null;
        }

        bool authorized = viewer.Role == ViewerRole.Duelist
            && viewer.LogicalTeamSide == body[0]
            && (!viewer.IsTagDuel || viewer.IsActiveTeamHolder);

        return authorized ? body.ToArray() : null;
    }

    private static byte[]? ProjectHint(ReadOnlySpan<byte> body, SeatVisibilityContext viewer)
    {
        if (body.Length < 6)
        {
            throw new InvalidDataException("Truncated MSG_HINT payload.");
        }

        byte hintType = body[0];
        byte targetPlayer = body[1];
        bool isTargetActiveHolder = viewer.Role == ViewerRole.Duelist
            && viewer.LogicalTeamSide == targetPlayer
            && (!viewer.IsTagDuel || viewer.IsActiveTeamHolder);

        return hintType switch
        {
            1 or 2 or 3 or 4 or 5 or 11 => isTargetActiveHolder ? body.ToArray() : null,
            6 or 7 or 8 or 9 => !isTargetActiveHolder ? body.ToArray() : null,
            200 => viewer.Role == ViewerRole.Duelist && viewer.LogicalTeamSide == targetPlayer ? body.ToArray() : null,
            10 or 201 or 202 or 203 => body.ToArray(),
            _ => null,
        };
    }

    private static byte[]? ProjectConfirmCards(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int headerLen = modern ? 5 : 3;
        if (body.Length < headerLen)
        {
            throw new InvalidDataException("Truncated MSG_CONFIRM_CARDS header.");
        }

        byte targetPlayer = body[0];
        int count = modern ? BinaryPrimitives.ReadInt32LittleEndian(body.Slice(1, 4)) : body[2];
        int stride = modern ? 10 : 7;
        if (count < 0 || body.Length < headerLen + count * stride)
        {
            throw new InvalidDataException("Truncated MSG_CONFIRM_CARDS entries.");
        }

        bool hasHandCard = false;
        bool allCardsOwnedByViewer = count > 0;
        for (int i = 0; i < count; i++)
        {
            byte con = body[headerLen + i * stride + 4];
            byte loc = body[headerLen + i * stride + 5];
            if ((loc & SeatVisibilityContext.LocationHand) != 0)
            {
                hasHandCard = true;
            }

            if (con != viewer.LogicalTeamSide)
            {
                allCardsOwnedByViewer = false;
            }
        }

        // 最小权限校验：仅允许通知目标执子者，或当整批被确认手牌全部归属该执子者己方时才可见
        bool isActiveDuelist = viewer.Role == ViewerRole.Duelist && (!viewer.IsTagDuel || viewer.IsActiveTeamHolder);
        bool allowed = isActiveDuelist && (viewer.LogicalTeamSide == targetPlayer || (hasHandCard && allCardsOwnedByViewer));

        if (!allowed)
        {
            return null;
        }

        byte[] copy = body.ToArray();
        for (int i = 0; i < count; i++)
        {
            int itemOff = headerLen + i * stride;
            if ((copy[itemOff + 5] & SeatVisibilityContext.LocationDeck) != 0)
            {
                if (modern) BinaryPrimitives.WriteInt32LittleEndian(copy.AsSpan(itemOff + 6, 4), 0);
                else copy[itemOff + 6] = 0;
            }
        }

        return copy;
    }

    private static byte[] MaskCardCodeList(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int headerLen = modern ? 5 : 2;
        if (body.Length < headerLen)
        {
            throw new InvalidDataException("Truncated shuffle card list payload.");
        }

        byte ownerTeam = body[0];
        bool authorized = viewer.Role == ViewerRole.Duelist
            && viewer.LogicalTeamSide == ownerTeam
            && (!viewer.IsTagDuel || viewer.IsActiveTeamHolder);

        if (authorized)
        {
            return body.ToArray();
        }

        byte[] copy = body.ToArray();
        int count = modern ? (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(1, 4)) : body[1];
        if (body.Length < headerLen + count * 4)
        {
            throw new InvalidDataException("Truncated shuffle card list entries.");
        }

        copy.AsSpan(headerLen, count * 4).Clear();
        return copy;
    }

    private static byte[] MaskDraw(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int headerLen = modern ? 5 : 2;
        if (body.Length < headerLen)
        {
            throw new InvalidDataException("Truncated MSG_DRAW payload.");
        }

        byte drawTeam = body[0];
        bool canSeeHand = viewer.Role == ViewerRole.Duelist
            && viewer.LogicalTeamSide == drawTeam
            && (!viewer.IsTagDuel || viewer.IsActiveTeamHolder);

        if (canSeeHand)
        {
            return body.ToArray();
        }

        byte[] copy = body.ToArray();
        int count = modern ? (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(1, 4)) : body[1];
        int stride = modern ? 8 : 4;
        if (body.Length < headerLen + count * stride)
        {
            throw new InvalidDataException("Truncated MSG_DRAW card list.");
        }

        for (int i = 0; i < count; i++)
        {
            int pos = headerLen + i * stride;
            if (modern)
            {
                uint cardPos = BinaryPrimitives.ReadUInt32LittleEndian(copy.AsSpan(pos + 4, 4));
                if ((cardPos & SeatVisibilityContext.PositionFaceUpMask) == 0)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(pos, 4), 0u);
                }
            }
            else
            {
                uint rawCode = BinaryPrimitives.ReadUInt32LittleEndian(copy.AsSpan(pos, 4));
                if ((rawCode & ClassicPublicCardBit) == 0)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(pos, 4), 0u);
                }
            }
        }

        return copy;
    }

    private static byte[] MaskMove(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int minLen = modern ? 28 : 16;
        if (body.Length < minLen)
        {
            throw new InvalidDataException("Truncated MSG_MOVE payload.");
        }

        byte prevController = body[4];
        byte currController = modern ? body[14] : body[8];
        byte currLocation = modern ? body[15] : body[9];
        byte currPosition = modern ? (byte)BinaryPrimitives.ReadInt32LittleEndian(body.Slice(20, 4)) : body[11];

        bool isGraveOrOverlay = (currLocation & (SeatVisibilityContext.LocationGrave | SeatVisibilityContext.LocationOverlay)) != 0;
        bool isDeckOrHand = (currLocation & (SeatVisibilityContext.LocationDeck | SeatVisibilityContext.LocationHand)) != 0;
        bool isFaceDown = (currPosition & SeatVisibilityContext.PositionFaceDownMask) != 0;
        bool isFaceUp = (currPosition & SeatVisibilityContext.PositionFaceUpMask) != 0;

        bool hideFromOthers = (!isGraveOrOverlay && isDeckOrHand) || isFaceDown;
        if (!hideFromOthers)
        {
            return body.ToArray();
        }

        bool crossSideHiddenToDeck = currLocation == SeatVisibilityContext.LocationDeck
            && prevController != currController
            && !isFaceUp;

        bool isPrivateSingleOwnerZone = (currLocation & (SeatVisibilityContext.LocationHand | SeatVisibilityContext.LocationRemoved)) != 0;
        bool viewerOwnsHiddenDestination = !crossSideHiddenToDeck
            && viewer.Role == ViewerRole.Duelist
            && viewer.LogicalTeamSide == currController
            && (!viewer.IsTagDuel || viewer.IsActiveTeamHolder || !isPrivateSingleOwnerZone);

        return viewerOwnsHiddenDestination
            ? body.ToArray()
            : SeatViewBoardEventSanitizer.MaskLeadingCardCode(body, minLen);
    }

    private static byte[] MaskTagSwap(ReadOnlySpan<byte> body, DuelWireFormat wireFormat, SeatVisibilityContext viewer)
    {
        bool modern = wireFormat == DuelWireFormat.ModernTlv;
        int minLen = modern ? 21 : 9;
        if (body.Length < minLen)
        {
            throw new InvalidDataException("Truncated MSG_TAG_SWAP payload.");
        }

        byte swapTeam = body[0];
        bool isNewActiveHolder = viewer.Role == ViewerRole.Duelist
            && viewer.LogicalTeamSide == swapTeam
            && viewer.IsActiveTeamHolder;

        if (isNewActiveHolder)
        {
            return body.ToArray();
        }

        byte[] copy = body.ToArray();
        if (modern)
        {
            int ecount = (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(5, 4));
            int hcount = (int)BinaryPrimitives.ReadUInt32LittleEndian(body.Slice(13, 4));
            BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(17, 4), 0u);
            int offset = 21;
            int total = checked(ecount + hcount);
            if (body.Length < offset + total * 8)
            {
                throw new InvalidDataException("Truncated Modern MSG_TAG_SWAP card entries.");
            }

            for (int i = 0; i < total; i++)
            {
                int pos = offset + i * 8;
                uint cardPos = BinaryPrimitives.ReadUInt32LittleEndian(copy.AsSpan(pos + 4, 4));
                if ((cardPos & SeatVisibilityContext.PositionFaceUpMask) == 0)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(pos, 4), 0u);
                }
            }
        }
        else
        {
            int ecount = body[2];
            int hcount = body[4];
            int total = ecount + hcount;
            int offset = 9;
            if (body.Length < offset + total * 4)
            {
                throw new InvalidDataException("Truncated Classic MSG_TAG_SWAP card entries.");
            }

            for (int i = 0; i < total; i++)
            {
                int pos = offset + i * 4;
                uint rawCode = BinaryPrimitives.ReadUInt32LittleEndian(copy.AsSpan(pos, 4));
                if ((rawCode & ClassicPublicCardBit) == 0)
                {
                    BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(pos, 4), 0u);
                }
            }
        }

        return copy;
    }
}
