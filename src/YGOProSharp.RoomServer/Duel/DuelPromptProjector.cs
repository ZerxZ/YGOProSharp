using System.Buffers.Binary;
using System.Globalization;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.RoomServer.Duel;

public sealed record ProjectedPromptOptionDto(string Id, string Label);

public sealed record ProjectedPromptDto(
    string Summary,
    string Ticket,
    string Kind,
    string ExpiresAt,
    int Min,
    int Max,
    IReadOnlyList<ProjectedPromptOptionDto> Options);

/// <summary>
/// 服务端临时选项 ID 映射表（严格遵循 docs/specs/api-contract.md）。
/// 将脱敏后的 Protocol 强类型 Prompt 投影为不含物理牌堆下标的临时选项 ID，并在应答时反向编码为引擎原始响应字节。
/// </summary>
public sealed class ActivePromptProjection
{
    private readonly Dictionary<string, byte[]> _singleOptionPayloads;
    private readonly EphemeralCardSelectionPrompt? _cardSelection;
    private readonly DuelWireFormat _wireFormat;
    private readonly bool _isTributeSelection;
    private readonly Dictionary<string, int>? _multiSelectIndexByOptionId;

    private ActivePromptProjection(
        IssuedPromptTicket issued,
        ProjectedPromptDto dto,
        DuelWireFormat wireFormat,
        Dictionary<string, byte[]> singleOptionPayloads,
        EphemeralCardSelectionPrompt? cardSelection = null,
        Dictionary<string, int>? multiSelectIndexByOptionId = null,
        bool isTributeSelection = false)
    {
        Issued = issued;
        Dto = dto;
        _wireFormat = wireFormat;
        _singleOptionPayloads = singleOptionPayloads;
        _cardSelection = cardSelection;
        _multiSelectIndexByOptionId = multiSelectIndexByOptionId;
        _isTributeSelection = isTributeSelection;
    }

    public IssuedPromptTicket Issued { get; }
    public ProjectedPromptDto Dto { get; }

    public bool TryEncodeAnswer(IReadOnlyList<string>? optionIds, out byte[] engineResponse, out string? errorCode)
    {
        engineResponse = [];
        errorCode = null;
        if (optionIds is null)
        {
            errorCode = "invalid_answer";
            return false;
        }

        if (_cardSelection is not null && _multiSelectIndexByOptionId is not null)
        {
            if (optionIds.Count == 1 && string.Equals(optionIds[0], "cancel", StringComparison.Ordinal) && _cardSelection.Cancelable)
            {
                engineResponse = _cardSelection.BuildCancelResponse();
                return true;
            }

            if (optionIds.Count < _cardSelection.MinCount || optionIds.Count > _cardSelection.MaxCount)
            {
                errorCode = "invalid_option_count";
                return false;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            int[] picks = new int[optionIds.Count];
            for (int i = 0; i < optionIds.Count; i++)
            {
                if (!seen.Add(optionIds[i]) || !_multiSelectIndexByOptionId.TryGetValue(optionIds[i], out int ephemeralIdx))
                {
                    errorCode = "invalid_option_id";
                    return false;
                }

                picks[i] = ephemeralIdx;
            }

            engineResponse = _cardSelection.BuildResponse(_wireFormat, picks);
            return true;
        }

        if (_isTributeSelection && _multiSelectIndexByOptionId is not null)
        {
            if (optionIds.Count < Dto.Min || optionIds.Count > Dto.Max)
            {
                errorCode = "invalid_option_count";
                return false;
            }

            var seen = new HashSet<string>(StringComparer.Ordinal);
            int[] picks = new int[optionIds.Count];
            for (int i = 0; i < optionIds.Count; i++)
            {
                if (!seen.Add(optionIds[i]) || !_multiSelectIndexByOptionId.TryGetValue(optionIds[i], out int idx))
                {
                    errorCode = "invalid_option_id";
                    return false;
                }

                picks[i] = idx;
            }

            engineResponse = BuildIndexListResponse(_wireFormat, picks);
            return true;
        }

        if (optionIds.Count != 1 || !_singleOptionPayloads.TryGetValue(optionIds[0], out byte[]? payload))
        {
            errorCode = "invalid_option_id";
            return false;
        }

        engineResponse = payload.ToArray();
        return true;
    }

    public static ActivePromptProjection Project(
        IssuedPromptTicket issued,
        DuelMessageId messageId,
        ReadOnlySpan<byte> sanitizedBody,
        DuelWireFormat wireFormat,
        CardCatalogSnapshot catalog)
    {
        string expiresAt = issued.ExpiresAtUtc.ToString("O", CultureInfo.InvariantCulture);
        if (messageId == DuelMessageId.SelectCard)
        {
            EphemeralCardSelectionPrompt sel = EphemeralCardSelectionPrompt.DecodeSelectCard(sanitizedBody, wireFormat);
            var options = new List<ProjectedPromptOptionDto>(sel.Candidates.Count + (sel.Cancelable ? 1 : 0));
            var indexMap = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < sel.Candidates.Count; i++)
            {
                CardSelectionCandidate c = sel.Candidates[i];
                string optId = string.Create(CultureInfo.InvariantCulture, $"o{i}");
                options.Add(new ProjectedPromptOptionDto(optId, FormatCardLabel(catalog, c.Code, c.Location)));
                indexMap[optId] = i;
            }

            if (sel.Cancelable)
            {
                options.Add(new ProjectedPromptOptionDto("cancel", "取消选择"));
            }

            var dto = new ProjectedPromptDto(
                $"请选择 {sel.MinCount}–{sel.MaxCount} 张卡片",
                issued.TicketId,
                "selectCard",
                expiresAt,
                sel.MinCount,
                sel.MaxCount,
                options);
            return new ActivePromptProjection(issued, dto, wireFormat, new(StringComparer.Ordinal), sel, indexMap);
        }

        if (messageId == DuelMessageId.SelectTribute)
        {
            EphemeralCardSelectionPrompt trib = EphemeralCardSelectionPrompt.DecodeSelectCard(sanitizedBody, wireFormat);
            var options = new List<ProjectedPromptOptionDto>(trib.Candidates.Count);
            var indexMap = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < trib.Candidates.Count; i++)
            {
                CardSelectionCandidate c = trib.Candidates[i];
                string optId = string.Create(CultureInfo.InvariantCulture, $"t{i}");
                options.Add(new ProjectedPromptOptionDto(optId, FormatCardLabel(catalog, c.Code, c.Location)));
                indexMap[optId] = trib.ResolveEngineCandidateIndex(i);
            }

            var dto = new ProjectedPromptDto(
                $"请选择 {trib.MinCount}–{trib.MaxCount} 张解放怪兽",
                issued.TicketId,
                "selectTribute",
                expiresAt,
                trib.MinCount,
                trib.MaxCount,
                options);
            return new ActivePromptProjection(issued, dto, wireFormat, new(StringComparer.Ordinal), null, indexMap, isTributeSelection: true);
        }

        DuelPrompt decoded = DuelPromptDecoder.Decode(messageId, sanitizedBody, wireFormat);
        return decoded switch
        {
            IdleCmdPrompt idle => BuildIdleProjection(issued, idle, expiresAt, catalog),
            BattleCmdPrompt battle => BuildBattleProjection(issued, battle, expiresAt, catalog),
            ChainPrompt chain => BuildChainProjection(issued, chain, expiresAt, catalog),
            EffectYesNoPrompt eyn => BuildYesNoProjection(issued, "effectYesNo", $"是否发动 {FormatCardName(catalog, eyn.Code)} 的效果？", expiresAt),
            YesNoPrompt => BuildYesNoProjection(issued, "yesNo", "是否确认执行该效果？", expiresAt),
            OptionPrompt opt => BuildOptionProjection(issued, opt, expiresAt),
            PlacePrompt place => BuildPlaceProjection(issued, place, expiresAt),
            PositionPrompt pos => BuildPositionProjection(issued, pos, expiresAt),
            RockPaperScissorsPrompt => BuildRpsProjection(issued, expiresAt),
            _ => BuildFallbackPassProjection(issued, expiresAt),
        };
    }

    private static ActivePromptProjection BuildIdleProjection(
        IssuedPromptTicket issued,
        IdleCmdPrompt idle,
        string expiresAt,
        CardCatalogSnapshot catalog)
    {
        var options = new List<ProjectedPromptOptionDto>();
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        int seq = 0;

        void AddAction(string prefix, int actionType, IReadOnlyList<IdleActionEntry> entries)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                string id = string.Create(CultureInfo.InvariantCulture, $"o{seq++}");
                options.Add(new ProjectedPromptOptionDto(id, $"{prefix}：{FormatCardName(catalog, entries[i].Code)}"));
                payloads[id] = IdleCmdPrompt.BuildResponse(actionType, i);
            }
        }

        AddAction("通常召唤", 0, idle.Summonable);
        AddAction("特殊召唤", 1, idle.SpecialSummonable);
        AddAction("变更表示形式", 2, idle.Repositionable);
        AddAction("里侧守备放置", 3, idle.MonsterSettable);
        AddAction("盖放魔陷", 4, idle.SpellSettable);
        AddAction("发动效果", 5, idle.Activatable);

        if (idle.CanEnterBattlePhase)
        {
            options.Add(new ProjectedPromptOptionDto("bp", "进入战斗阶段"));
            payloads["bp"] = IdleCmdPrompt.BuildResponse(6, 0);
        }

        if (idle.CanEndTurn)
        {
            options.Add(new ProjectedPromptOptionDto("ep", "结束回合"));
            payloads["ep"] = IdleCmdPrompt.BuildResponse(7, 0);
        }

        var dto = new ProjectedPromptDto("主要阶段行动选择", issued.TicketId, "idleCmd", expiresAt, 1, 1, options);
        return new ActivePromptProjection(issued, dto, DuelWireFormat.ModernTlv, payloads);
    }

    private static ActivePromptProjection BuildBattleProjection(
        IssuedPromptTicket issued,
        BattleCmdPrompt battle,
        string expiresAt,
        CardCatalogSnapshot catalog)
    {
        var options = new List<ProjectedPromptOptionDto>();
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        int seq = 0;

        for (int i = 0; i < battle.Activatable.Count; i++)
        {
            string id = string.Create(CultureInfo.InvariantCulture, $"o{seq++}");
            options.Add(new ProjectedPromptOptionDto(id, $"发动效果：{FormatCardName(catalog, battle.Activatable[i].Code)}"));
            payloads[id] = BattleCmdPrompt.BuildResponse(0, i);
        }

        for (int i = 0; i < battle.Attackable.Count; i++)
        {
            string id = string.Create(CultureInfo.InvariantCulture, $"o{seq++}");
            string suffix = battle.Attackable[i].CanDirectAttack ? "（可直接攻击）" : string.Empty;
            options.Add(new ProjectedPromptOptionDto(id, $"攻击宣言：{FormatCardName(catalog, battle.Attackable[i].Code)}{suffix}"));
            payloads[id] = BattleCmdPrompt.BuildResponse(1, i);
        }

        if (battle.CanEnterMainPhase2)
        {
            options.Add(new ProjectedPromptOptionDto("mp2", "进入主要阶段 2"));
            payloads["mp2"] = BattleCmdPrompt.BuildResponse(2, 0);
        }

        if (battle.CanEndTurn)
        {
            options.Add(new ProjectedPromptOptionDto("ep", "结束回合"));
            payloads["ep"] = BattleCmdPrompt.BuildResponse(3, 0);
        }

        var dto = new ProjectedPromptDto("战斗阶段行动选择", issued.TicketId, "battleCmd", expiresAt, 1, 1, options);
        return new ActivePromptProjection(issued, dto, DuelWireFormat.ModernTlv, payloads);
    }

    private static ActivePromptProjection BuildChainProjection(
        IssuedPromptTicket issued,
        ChainPrompt chain,
        string expiresAt,
        CardCatalogSnapshot catalog)
    {
        var options = new List<ProjectedPromptOptionDto>(chain.Options.Count + 1);
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (int i = 0; i < chain.Options.Count; i++)
        {
            string id = string.Create(CultureInfo.InvariantCulture, $"c{i}");
            options.Add(new ProjectedPromptOptionDto(id, $"连锁发动：{FormatCardName(catalog, chain.Options[i].Code)}"));
            payloads[id] = ChainPrompt.BuildSelectResponse(i);
        }

        if (!chain.HasForced)
        {
            options.Add(new ProjectedPromptOptionDto("pass", "跳过连锁"));
            payloads["pass"] = ChainPrompt.BuildCancelResponse();
        }

        var dto = new ProjectedPromptDto("是否连锁发动效果？", issued.TicketId, "chain", expiresAt, 1, 1, options);
        return new ActivePromptProjection(issued, dto, DuelWireFormat.ModernTlv, payloads);
    }

    private static ActivePromptProjection BuildYesNoProjection(IssuedPromptTicket issued, string kind, string summary, string expiresAt)
    {
        var options = new List<ProjectedPromptOptionDto>
        {
            new("yes", "是"),
            new("no", "否"),
        };
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["yes"] = YesNoPrompt.BuildResponse(true),
            ["no"] = YesNoPrompt.BuildResponse(false),
        };
        return new ActivePromptProjection(issued, new ProjectedPromptDto(summary, issued.TicketId, kind, expiresAt, 1, 1, options), DuelWireFormat.ModernTlv, payloads);
    }

    private static ActivePromptProjection BuildOptionProjection(IssuedPromptTicket issued, OptionPrompt opt, string expiresAt)
    {
        var options = new List<ProjectedPromptOptionDto>(opt.Options.Count);
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (int i = 0; i < opt.Options.Count; i++)
        {
            string id = string.Create(CultureInfo.InvariantCulture, $"o{i}");
            options.Add(new ProjectedPromptOptionDto(id, string.Create(CultureInfo.InvariantCulture, $"选项 {i + 1}")));
            payloads[id] = OptionPrompt.BuildResponse(i);
        }

        return new ActivePromptProjection(issued, new ProjectedPromptDto("请选择效果分支", issued.TicketId, "option", expiresAt, 1, 1, options), DuelWireFormat.ModernTlv, payloads);
    }

    private static ActivePromptProjection BuildPlaceProjection(IssuedPromptTicket issued, PlacePrompt place, string expiresAt)
    {
        var options = new List<ProjectedPromptOptionDto>();
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        for (byte slot = 0; slot < 5; slot++)
        {
            if ((place.SelectableFieldMask & (1u << slot)) == 0)
            {
                string id = string.Create(CultureInfo.InvariantCulture, $"m{slot}");
                options.Add(new ProjectedPromptOptionDto(id, string.Create(CultureInfo.InvariantCulture, $"怪兽区 {slot + 1}")));
                payloads[id] = PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, SeatVisibilityContext.LocationMonsterZone, slot);
            }
        }

        for (byte slot = 0; slot < 5; slot++)
        {
            if ((place.SelectableFieldMask & (1u << (8 + slot))) == 0)
            {
                string id = string.Create(CultureInfo.InvariantCulture, $"s{slot}");
                options.Add(new ProjectedPromptOptionDto(id, string.Create(CultureInfo.InvariantCulture, $"魔陷区 {slot + 1}")));
                payloads[id] = PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, SeatVisibilityContext.LocationSpellZone, slot);
            }
        }

        return new ActivePromptProjection(issued, new ProjectedPromptDto("请选择放置格子", issued.TicketId, "place", expiresAt, 1, 1, options), DuelWireFormat.ModernTlv, payloads);
    }

    private static ActivePromptProjection BuildPositionProjection(IssuedPromptTicket issued, PositionPrompt pos, string expiresAt)
    {
        var options = new List<ProjectedPromptOptionDto>();
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        (byte Mask, string Id, string Label)[] choices =
        [
            (0x01, "faceup_atk", "表侧攻击表示"),
            (0x04, "faceup_def", "表侧守备表示"),
            (0x08, "facedown_def", "里侧守备表示"),
        ];

        foreach (var (mask, id, label) in choices)
        {
            if ((pos.AllowedPositionsMask & mask) != 0)
            {
                options.Add(new ProjectedPromptOptionDto(id, label));
                payloads[id] = PositionPrompt.BuildResponse(mask);
            }
        }

        return new ActivePromptProjection(issued, new ProjectedPromptDto("请选择表示形式", issued.TicketId, "position", expiresAt, 1, 1, options), DuelWireFormat.ModernTlv, payloads);
    }

    private static ActivePromptProjection BuildRpsProjection(IssuedPromptTicket issued, string expiresAt)
    {
        var options = new List<ProjectedPromptOptionDto>
        {
            new("scissors", "剪刀"),
            new("rock", "石头"),
            new("paper", "布"),
        };
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["scissors"] = RockPaperScissorsPrompt.BuildResponse(1),
            ["rock"] = RockPaperScissorsPrompt.BuildResponse(2),
            ["paper"] = RockPaperScissorsPrompt.BuildResponse(3),
        };
        return new ActivePromptProjection(issued, new ProjectedPromptDto("猜拳决定先后攻", issued.TicketId, "rps", expiresAt, 1, 1, options), DuelWireFormat.ModernTlv, payloads);
    }

    private static ActivePromptProjection BuildFallbackPassProjection(IssuedPromptTicket issued, string expiresAt)
    {
        var payloads = new Dictionary<string, byte[]>(StringComparer.Ordinal) { ["pass"] = BitConverter.GetBytes(-1) };
        return new ActivePromptProjection(issued, new ProjectedPromptDto("继续", issued.TicketId, "pass", expiresAt, 1, 1, [new("pass", "跳过")]), DuelWireFormat.ModernTlv, payloads);
    }

    private static byte[] BuildIndexListResponse(DuelWireFormat wireFormat, ReadOnlySpan<int> indices)
    {
        if (wireFormat == DuelWireFormat.ModernTlv)
        {
            byte[] buf = new byte[8 + indices.Length * 4];
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), (uint)indices.Length);
            for (int i = 0; i < indices.Length; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(8 + i * 4, 4), indices[i]);
            }

            return buf;
        }

        byte[] classic = new byte[1 + indices.Length];
        classic[0] = (byte)indices.Length;
        for (int i = 0; i < indices.Length; i++) classic[1 + i] = (byte)indices[i];
        return classic;
    }

    private static string FormatCardName(CardCatalogSnapshot catalog, uint code) =>
        code == 0 ? "暗牌" : catalog.TryGetCard(code)?.Name ?? string.Create(CultureInfo.InvariantCulture, $"#{code}");

    private static string FormatCardLabel(CardCatalogSnapshot catalog, uint code, byte location)
    {
        string zone = location switch
        {
            SeatVisibilityContext.LocationDeck => "卡组",
            SeatVisibilityContext.LocationHand => "手牌",
            SeatVisibilityContext.LocationMonsterZone => "怪兽区",
            SeatVisibilityContext.LocationSpellZone => "魔陷区",
            SeatVisibilityContext.LocationGrave => "墓地",
            SeatVisibilityContext.LocationRemoved => "除外",
            SeatVisibilityContext.LocationExtra => "额外",
            _ => "场上",
        };
        return $"{FormatCardName(catalog, code)}（{zone}）";
    }
}
