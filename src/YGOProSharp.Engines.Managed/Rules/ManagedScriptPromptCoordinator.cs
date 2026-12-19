using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>
/// 脚本协程询问与重发协调器（Layer 2: Rules）。
/// 负责选卡/是非/多选项脚本询问的发起、Classic/Modern 选卡回包解析与失败重发。
/// </summary>
internal sealed class ManagedScriptPromptCoordinator(ManagedDuelRulesEngine rules)
{
    private readonly List<ManagedCardInstance> _lastScriptSelection = [];

    public IReadOnlyList<ManagedCardInstance> ConsumeLastSelection()
    {
        ManagedCardInstance[] result = [.. _lastScriptSelection];
        _lastScriptSelection.Clear();
        return result;
    }

    public int BeginCardSelection(
        byte player,
        IReadOnlyList<ManagedCardInstance> candidates,
        int minCount,
        int maxCount,
        bool cancelable,
        bool registerAsChainTargets)
    {
        int reqId = rules.AllocateScriptPromptId();
        rules.SetPendingPrompt(
            new PendingScriptCardSelectPrompt(player, reqId, cancelable, minCount, maxCount, candidates, registerAsChainTargets),
            new SelectCardPromptEvent(player, cancelable, minCount, maxCount, candidates));
        return reqId;
    }

    public int BeginYesNo(byte player, ulong description)
    {
        int reqId = rules.AllocateScriptPromptId();
        rules.SetPendingPrompt(
            new PendingScriptYesNoPrompt(player, reqId, description),
            new SelectYesNoPromptEvent(player, description));
        return reqId;
    }

    public int BeginOption(byte player, IReadOnlyList<ulong> options)
    {
        int reqId = rules.AllocateScriptPromptId();
        rules.SetPendingPrompt(
            new PendingScriptOptionPrompt(player, reqId, options),
            new SelectOptionPromptEvent(player, options));
        return reqId;
    }

    public bool TryHandleCardSelectResponse(PendingScriptCardSelectPrompt prompt, ReadOnlySpan<byte> response, DuelWireFormat wireFormat)
    {
        if (!TryParseCardSelectionIndices(response, wireFormat, prompt.Cancelable, prompt.MinCount, prompt.MaxCount, prompt.Candidates.Count, out int[]? indices))
        {
            return false;
        }

        _lastScriptSelection.Clear();
        if (indices is not null)
        {
            foreach (int idx in indices)
            {
                ManagedCardInstance card = prompt.Candidates[idx];
                _lastScriptSelection.Add(card);
                if (prompt.RegisterAsChainTargets)
                {
                    rules.Chains.AttachBuildingTarget(card);
                }
            }
        }

        rules.ClearPendingPrompt();
        rules.Chains.ResumeActiveScriptCoroutine(prompt.RequestId);
        return true;
    }

    public bool TryHandleYesNoResponse(PendingScriptYesNoPrompt prompt, ReadOnlySpan<byte> response)
    {
        if (response.Length < 4) return false;
        int value = BinaryPrimitives.ReadInt32LittleEndian(response[..4]);
        if (value is not (0 or 1)) return false;

        rules.ClearPendingPrompt();
        rules.Chains.ResumeActiveScriptCoroutine(value == 1);
        return true;
    }

    public bool TryHandleOptionResponse(PendingScriptOptionPrompt prompt, ReadOnlySpan<byte> response)
    {
        if (response.Length < 4) return false;
        int value = BinaryPrimitives.ReadInt32LittleEndian(response[..4]);
        if ((uint)value >= (uint)prompt.Options.Count) return false;

        rules.ClearPendingPrompt();
        rules.Chains.ResumeActiveScriptCoroutine(value);
        return true;
    }

    public void ReemitPrompt(ManagedPendingPrompt active)
    {
        switch (active)
        {
            case PendingIdleCmdPrompt idle:
                rules.Emit(new SelectIdleCmdPromptEvent(
                    idle.WaitingPlayer, idle.Summonable, idle.SpSummonable, idle.Reposable,
                    idle.MonsterSetable, idle.SpellSetable, idle.Activatable,
                    idle.CanEnterBattlePhase, idle.CanEndTurn, rules.State.Players[idle.WaitingPlayer].Hand.Count > 1));
                break;
            case PendingBattleCmdPrompt battle:
                rules.Emit(new SelectBattleCmdPromptEvent(battle.WaitingPlayer, battle.Activatable, battle.Attackable, battle.CanEnterMain2, battle.CanEndTurn));
                break;
            case PendingPlaceSelectionPrompt place:
                rules.Emit(new SelectPlacePromptEvent(place.WaitingPlayer, 1, place.UnavailableZoneMask));
                break;
            case PendingTributeSelectionPrompt tribute:
                rules.Emit(new SelectTributePromptEvent(tribute.WaitingPlayer, Cancelable: true, tribute.RequiredTributes, tribute.RequiredTributes, tribute.Candidates));
                break;
            case PendingAttackTargetPrompt atk:
                rules.Emit(new SelectCardPromptEvent(atk.WaitingPlayer, Cancelable: true, MinCount: 1, MaxCount: 1, atk.Candidates));
                break;
            case PendingChainPrompt chain:
                rules.Emit(new SelectChainPromptEvent(chain.WaitingPlayer, chain.Options, chain.Forced));
                break;
            case PendingEffectYnPrompt eyn:
                rules.Emit(new SelectEffectYnPromptEvent(eyn.WaitingPlayer, eyn.Effect));
                break;
            case PendingScriptCardSelectPrompt cs:
                rules.Emit(new SelectCardPromptEvent(cs.WaitingPlayer, cs.Cancelable, cs.MinCount, cs.MaxCount, cs.Candidates));
                break;
            case PendingScriptYesNoPrompt yn:
                rules.Emit(new SelectYesNoPromptEvent(yn.WaitingPlayer, yn.Description));
                break;
            case PendingScriptOptionPrompt opt:
                rules.Emit(new SelectOptionPromptEvent(opt.WaitingPlayer, opt.Options));
                break;
        }
    }

    internal static bool TryParseCardSelectionIndices(
        ReadOnlySpan<byte> response,
        DuelWireFormat wireFormat,
        bool cancelable,
        int minCount,
        int maxCount,
        int candidateCount,
        out int[]? indices)
    {
        indices = null;
        if (response.Length >= 4 && BinaryPrimitives.ReadInt32LittleEndian(response[..4]) == -1)
        {
            return cancelable;
        }

        var chosen = new HashSet<int>();
        if (wireFormat == DuelWireFormat.ModernTlv)
        {
            if (response.Length < 8) return false;
            int type = BinaryPrimitives.ReadInt32LittleEndian(response[..4]);
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(response.Slice(4, 4));
            if (type != 0 || count < (uint)minCount || count > (uint)maxCount || response.Length < 8 + (int)count * 4)
            {
                return false;
            }

            indices = new int[count];
            for (int i = 0; i < count; i++)
            {
                int idx = BinaryPrimitives.ReadInt32LittleEndian(response.Slice(8 + i * 4, 4));
                if ((uint)idx >= (uint)candidateCount || !chosen.Add(idx)) return false;
                indices[i] = idx;
            }

            return true;
        }

        if (response.IsEmpty) return false;
        int classicCount = response[0];
        if (classicCount < minCount || classicCount > maxCount || response.Length < 1 + classicCount) return false;

        indices = new int[classicCount];
        for (int i = 0; i < classicCount; i++)
        {
            int idx = response[1 + i];
            if ((uint)idx >= (uint)candidateCount || !chosen.Add(idx)) return false;
            indices[i] = idx;
        }

        return true;
    }
}
