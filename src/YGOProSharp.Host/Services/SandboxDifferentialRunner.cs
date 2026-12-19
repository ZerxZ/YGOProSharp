using System.Buffers.Binary;
using System.Globalization;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Engines.Managed;
using YGOProSharp.Engines.Managed.State;
using YGOProSharp.Engines.Native;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Host.Services;

public sealed record SandboxRunRequestDto(
    string? SnapshotId,
    uint CardCode,
    string? Native,
    IReadOnlyList<string>? Seed,
    BlueprintDto? Blueprint = null);

public sealed record SandboxRunResponseDto(IReadOnlyList<SandboxComparisonRowDto> Frames);

/// <summary>
/// 隔离双核同种子实时对拍执行器（对接 POST /api/sandbox/run）。
/// 复用同一只读卡库快照、隔离脚本覆盖、非全零 Xoshiro256** 种子与统一决策序列，
/// 将原生核（ygo / edo / kcg）与纯 C# 托管核（ego）的公开脱敏事件帧逐项对齐比较。
/// </summary>
public static class SandboxDifferentialRunner
{
    public static (SandboxRunResponseDto? Response, int HttpStatus, string? ErrorCode, string? ErrorMessage, string? Field) Run(
        SandboxRunRequestDto request,
        CardCatalogSnapshot currentCatalog,
        IReadOnlyDictionary<string, byte[]>? publishedScripts = null)
    {
        if (string.IsNullOrWhiteSpace(request.SnapshotId) ||
            !string.Equals(request.SnapshotId, currentCatalog.SnapshotId, StringComparison.Ordinal))
        {
            return (null, StatusCodes.Status409Conflict, "snapshot_changed", "卡库快照已变更，请刷新后再运行对拍。", "snapshotId");
        }

        if (!TryParseNativeCore(request.Native, out DuelCoreKind nativeCore))
        {
            return (null, StatusCodes.Status400BadRequest, "invalid_engine", "原生对照核仅支持 ygo、edo 或 kcg。", "native");
        }

        IDuelEngineFactory? nativeFactory = NativeDuelEngineCatalog.CreateFactories()
            .FirstOrDefault(f => f.CoreKind == nativeCore);
        if (nativeFactory is null || !nativeFactory.IsAvailable)
        {
            return (null, StatusCodes.Status503ServiceUnavailable, "engine_unavailable", "当前平台未找到所选原生决斗内核运行库。", "native");
        }

        if (!TryParseSeed(request.Seed, out Xoshiro256Seed seed))
        {
            return (null, StatusCodes.Status400BadRequest, "invalid_seed", "种子必须为 4 个十进制无符号 64 位整数且不可全为零。", "seed");
        }

        CardDefinition? baseCard = currentCatalog.TryGetCard(request.CardCode);
        if (baseCard is null)
        {
            return (null, StatusCodes.Status404NotFound, "card_not_found", "当前快照中不存在指定卡号。", "cardCode");
        }

        bool specialSummonScenario = false;
        bool needEnemyTarget = false;
        string? compiledCardLua = null;

        if (request.Blueprint is BlueprintDto bp)
        {
            if (bp.CardCode != request.CardCode)
            {
                return (null, StatusCodes.Status400BadRequest, "card_code_mismatch", "蓝图卡号与试玩目标卡号不一致。", "blueprint");
            }

            var (preview, status, code, msg) = DiyBlueprintPreviewService.Evaluate(new PreviewRequestDto("blueprint", bp));
            if (preview is null)
            {
                return (null, status, code, msg, "blueprint");
            }

            bool hasEgoHook = bp.Blocks.Any(b => string.Equals(b.Id, "charge", StringComparison.Ordinal));
            if (hasEgoHook)
            {
                return (null, StatusCodes.Status422UnprocessableEntity, "ego_only", "包含 Ego 专属能力（charge），禁止跨核对拍，请在托管核单卡模式验证。", "blueprint");
            }

            PreviewDiagnosticDto? firstError = preview.Diagnostics.FirstOrDefault(d => d.Severity == "error");
            if (firstError is not null || string.IsNullOrWhiteSpace(preview.Lua))
            {
                return (null, StatusCodes.Status422UnprocessableEntity, "invalid_blueprint", firstError?.Message ?? "蓝图存在编译错误，无法进入对拍。", "blueprint");
            }

            compiledCardLua = preview.Lua;
            specialSummonScenario = bp.Blocks.Any(b => string.Equals(b.Id, "special", StringComparison.Ordinal));
            needEnemyTarget = bp.Blocks.Any(b => string.Equals(b.Id, "enemy", StringComparison.Ordinal));
        }

        CardDefinition effectiveTrialCard = SandboxTrialFixtures.EnsureRunnableTrialCard(baseCard);
        IDuelCardProvider overlayCards = SandboxTrialFixtures.CreateOverlayCardProvider(currentCatalog, effectiveTrialCard);
        IDuelScriptProvider scriptProvider = SandboxTrialFixtures.BuildScriptProvider(request.CardCode, compiledCardLua, publishedScripts);

        var nativeRun = ExecuteIsolatedTrial(nativeFactory, overlayCards, scriptProvider, seed, effectiveTrialCard, specialSummonScenario, needEnemyTarget);
        if (nativeRun.FaultMessage is not null)
        {
            return (null, StatusCodes.Status422UnprocessableEntity, "sandbox_script_fault", $"原生核执行熔断：{nativeRun.FaultMessage}", null);
        }

        var egoFactory = new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv);
        var egoRun = ExecuteIsolatedTrial(egoFactory, overlayCards, scriptProvider, seed, effectiveTrialCard, specialSummonScenario, needEnemyTarget);
        if (egoRun.FaultMessage is not null)
        {
            return (null, StatusCodes.Status422UnprocessableEntity, "sandbox_script_fault", $"托管核执行熔断：{egoRun.FaultMessage}", null);
        }

        IReadOnlyList<SandboxComparisonRowDto> comparison = SandboxEventNormalizer.AlignAndCompare(nativeRun.Events, egoRun.Events);
        return (new SandboxRunResponseDto(comparison), StatusCodes.Status200OK, null, null, null);
    }

    private static (List<NormalizedSandboxEvent> Events, string? FaultMessage) ExecuteIsolatedTrial(
        IDuelEngineFactory factory,
        IDuelCardProvider cards,
        IDuelScriptProvider scripts,
        Xoshiro256Seed seed,
        CardDefinition trialCard,
        bool specialSummonScenario,
        bool needEnemyTarget)
    {
        var events = new List<NormalizedSandboxEvent>(32);
        var options = new DuelEngineOptions
        {
            CoreKind = factory.CoreKind,
            Seed = seed,
            StartLpTeamA = 8000,
            StartLpTeamB = 8000,
            StartHand = 5,
            DrawCount = 1,
        };

        using IDuelEngine engine = factory.Create(options, cards, scripts);

        // 两侧装载纯一色测试卡组，确保 Classic/EDO/KCG/Ego 在不同起手抽卡顺序下完全确定性同步
        for (byte i = 0; i < 15; i++)
        {
            engine.AddCard(trialCard.Code, 0, 0, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
            engine.AddCard(SandboxTrialFixtures.HelperDummyMonsterCode, 1, 1, OcgConstants.LocationDeck, i, OcgConstants.PosFaceDownDefense);
        }

        if (specialSummonScenario)
        {
            engine.AddCard(SandboxTrialFixtures.HelperSpecialSummonSpellCode, 0, 0, OcgConstants.LocationHand, 0, OcgConstants.PosFaceDown);
        }

        if (needEnemyTarget)
        {
            engine.AddCard(SandboxTrialFixtures.HelperDummyMonsterCode, 1, 1, OcgConstants.LocationMonsterZone, 0, OcgConstants.PosFaceUpAttack);
        }

        if (!specialSummonScenario && trialCard.Level is >= 5)
        {
            int fodder = trialCard.Level >= 7 ? 2 : 1;
            for (byte slot = 0; slot < fodder; slot++)
            {
                engine.AddCard(SandboxTrialFixtures.HelperDummyMonsterCode, 0, 0, OcgConstants.LocationMonsterZone, slot, OcgConstants.PosFaceUpAttack);
            }
        }

        engine.StartDuel();

        bool primaryActionDone = false;
        bool endedTurn = false;
        int turnCount = 0;

        for (int step = 0; step < 64; step++)
        {
            DuelStepResult res = engine.Process();
            events.AddRange(SandboxEventNormalizer.ProjectAndNormalize(res.RawMessages, engine.WireFormat));

            if (res.Status == DuelStepStatus.Faulted)
            {
                return (events, res.FaultDiagnostic ?? "脚本沙箱执行异常。");
            }

            if (res.Status == DuelStepStatus.Completed)
            {
                break;
            }

            IReadOnlyList<DecodedDuelMessage> frames = engine.WireFormat == DuelWireFormat.Classic
                ? ClassicMessageReader.ParseAll(res.RawMessages)
                : ModernTlvFrameReader.ParseAll(res.RawMessages);

            foreach (DecodedDuelMessage f in frames)
            {
                if (f.Id == DuelMessageId.NewTurn) turnCount++;
            }

            if (res.Status != DuelStepStatus.AwaitingPrompt || frames.Count == 0)
            {
                continue;
            }

            DecodedDuelMessage prompt = frames[^1];
            if (turnCount >= 2 && prompt.Id == DuelMessageId.SelectIdleCmd)
            {
                return (events, null);
            }
            switch (prompt.Id)
            {
                case DuelMessageId.SelectPlace:
                {
                    var place = (PlacePrompt)DuelPromptDecoder.Decode(prompt.Id, prompt.Body.Span, engine.WireFormat);
                    var (loc, slot) = PickFirstSelectableZone(place.SelectableFieldMask);
                    engine.SetResponse(PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, loc, slot));
                    break;
                }

                case DuelMessageId.SelectTribute:
                {
                    int req = trialCard.Level >= 7 ? 2 : 1;
                    int[] picks = Enumerable.Range(0, req).ToArray();
                    engine.SetResponse(BuildCardPickResponse(engine.WireFormat, picks));
                    break;
                }

                case DuelMessageId.SelectEffectYn:
                    engine.SetResponse(EffectYesNoPrompt.BuildResponse(accept: true));
                    break;

                case DuelMessageId.SelectChain:
                {
                    var chain = (ChainPrompt)DuelPromptDecoder.Decode(prompt.Id, prompt.Body.Span, engine.WireFormat);
                    engine.SetResponse(chain.Options.Count > 0 ? ChainPrompt.BuildSelectResponse(0) : ChainPrompt.BuildCancelResponse());
                    break;
                }

                case DuelMessageId.SelectCard:
                {
                    var sel = EphemeralCardSelectionPrompt.DecodeSelectCard(prompt.Body.Span, engine.WireFormat);
                    int pick = Math.Min(sel.MinCount, sel.Candidates.Count);
                    engine.SetResponse(sel.BuildResponse(engine.WireFormat, Enumerable.Range(0, pick).ToArray()));
                    break;
                }

                case DuelMessageId.SelectPosition:
                    engine.SetResponse(PositionPrompt.BuildResponse(OcgConstants.PosFaceUpAttack));
                    break;

                case DuelMessageId.SelectIdleCmd:
                {
                    var idle = (IdleCmdPrompt)DuelPromptDecoder.Decode(prompt.Id, prompt.Body.Span, engine.WireFormat);
                    if (!primaryActionDone && specialSummonScenario && idle.Activatable.Count > 0)
                    {
                        primaryActionDone = true;
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 5, index: 0));
                    }
                    else if (!primaryActionDone && !specialSummonScenario && idle.Summonable.Count > 0)
                    {
                        int idx = FindCandidateIndexByCode(idle.Summonable, trialCard.Code);
                        primaryActionDone = true;
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 0, index: idx));
                    }
                    else if (!endedTurn)
                    {
                        endedTurn = true;
                        engine.SetResponse(IdleCmdPrompt.BuildResponse(actionType: 7, index: 0));
                    }
                    else
                    {
                        return (events, null);
                    }

                    break;
                }

                default:
                    return (events, null);
            }
        }

        return (events, null);
    }

    private static int FindCandidateIndexByCode(IReadOnlyList<IdleActionEntry> entries, uint code)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Code == code) return i;
        }

        return 0;
    }

    private static (byte Location, byte Sequence) PickFirstSelectableZone(uint unavailableMask)
    {
        for (byte slot = 0; slot < 5; slot++)
        {
            if ((unavailableMask & (1u << slot)) == 0)
            {
                return (OcgConstants.LocationMonsterZone, slot);
            }
        }

        for (byte slot = 0; slot < 5; slot++)
        {
            if ((unavailableMask & (1u << (8 + slot))) == 0)
            {
                return (OcgConstants.LocationSpellZone, slot);
            }
        }

        return (OcgConstants.LocationMonsterZone, 0);
    }

    private static byte[] BuildCardPickResponse(DuelWireFormat format, int[] indices)
    {
        if (format == DuelWireFormat.ModernTlv)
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

    private static bool TryParseNativeCore(string? raw, out DuelCoreKind kind)
    {
        switch (raw?.Trim())
        {
            case "ygo": kind = DuelCoreKind.YgoClassic; return true;
            case "edo": kind = DuelCoreKind.Edo; return true;
            case "kcg": kind = DuelCoreKind.Kcg; return true;
            default: kind = default; return false;
        }
    }

    private static bool TryParseSeed(IReadOnlyList<string>? seedStrings, out Xoshiro256Seed seed)
    {
        seed = default;
        if (seedStrings is null || seedStrings.Count != 4) return false;
        Span<ulong> words = stackalloc ulong[4];
        for (int i = 0; i < 4; i++)
        {
            if (!ulong.TryParse(seedStrings[i], NumberStyles.None, CultureInfo.InvariantCulture, out words[i]))
            {
                return false;
            }
        }

        if (words[0] == 0 && words[1] == 0 && words[2] == 0 && words[3] == 0)
        {
            return false;
        }

        seed = new Xoshiro256Seed(words[0], words[1], words[2], words[3]);
        return true;
    }
}
