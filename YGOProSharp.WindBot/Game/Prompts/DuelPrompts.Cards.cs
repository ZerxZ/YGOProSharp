using WindBot.Game.AI;
using YGOProSharp.Core;

namespace WindBot.Game;

internal sealed partial class DuelPrompts
{
    private void OnSelectCard(BinaryReader packet, GameMessage message)
    {
        if (!ClassicCardPrompt.TryRead(packet, message == GameMessage.SelectUnselect, out var prompt))
        {
            Reject("选卡询问不完整");
            return;
        }

        var window = new CardSelectionWindow(prompt, message);
        int hint = TakeHint();
        int[] safe = null;
        var targets = window.Tribute ? default : EffectIntent.Targets(_ai, hint,
            prompt.Cards.All(c => c.Location is CardLocation.MonsterZone or CardLocation.SpellZone));
        using var candidates = new SelectionCandidates(_duel);
        var cards = targets.Active ? candidates.Resolve(prompt, tribute: false) : null;
        if (targets.Active)
            RegisterTargetChoices(window, targets, cards);
        else if (_ai.IsTag && (window.Tribute || _ai.ShouldProtectCards(hint)))
            safe = SafeIndices(prompt.Cards.Select(c => (c.Controller, c.Location, c.Sequence)), hint);
        window.RegisterChoices(_responses, safe);
        if (!_responses.HasChoices)
        {
            Reject("没有符合要求的选卡组合");
            return;
        }

        if (window.Stepwise)
            _stepHint = hint;
        bool fieldFirst = !window.Stepwise && hint == 575 && window.CanStop; // HINTMSG_FIELD_FIRST
        if (prompt.Cards.IsEmpty || fieldFirst)
        {
            _ai.SkipSelection();
            TrySendNextFallbackResponse();
            return;
        }

        if (window.Tribute)
            _ai.SkipSelection();
        else if (_ai.SelectWithSkills(prompt, hint, window.Stepwise) is { } planned
            && window.Encode(planned.AsSpan()) is { } response)
        {
            if (targets.Active && !planned.IsEmpty)
            {
                var adjusted = targets.Choose(cards, planned.Select(i => cards[i]).ToList(), window.Min, window.CanStop);
                if (SelectionCandidates.Indices(cards, adjusted) is { } mapped && window.Encode(mapped) is { } replacement)
                    response = replacement;
            }
            SendResponse(response);
            return;
        }

        cards ??= candidates.Resolve(prompt, window.Tribute);
        var selected = window.Tribute
            ? _ai.OnSelectTribute(cards, window.Min, window.Max, hint, window.CanStop)
            : _ai.SelectCards(cards, window.Min, window.Max, hint, window.CanStop, targets);
        if (SelectionCandidates.Indices(cards, selected) is { } indices && window.Encode(indices) is { } answer)
            SendResponse(answer);
        else
            TrySendNextFallbackResponse();
    }

    // 回调抛错或重试时也应先用对方目标。映射只改变尝试顺序，回包仍用原始下标。
    private void RegisterTargetChoices(CardSelectionWindow window, FieldTargets targets, ClientCard[] cards)
    {
        int[] order = targets.Order(cards, out int safe);
        int min = Math.Max(1, window.Min);
        if (safe >= min)
            _responses.AddCardGroups(safe, min, window.Max, order);
        if (window.CanStop)
            _responses.Add(-1);
        // 强制多选时先固定全部对方目标，只替换为凑齐下限所需的那部分己方卡。
        if (window.Min > safe && window.Min <= window.Max && window.Min <= order.Length)
        {
            var required = order.Take(safe).Select(i => (byte)i);
            var remaining = order.Skip(safe).Select(i => (byte)i).ToArray();
            foreach (var extra in CardContainer.Choose(remaining, window.Min - safe).Take(PromptResponses.MaxRetries + 1))
                _responses.Add([(byte)window.Min, .. required, .. extra]);
        }
        _responses.AddCardGroups(order.Length, window.Stepwise ? 1 : window.Min, window.Max, order);
    }

    private int[] SafeIndices(IEnumerable<(byte Controller, CardLocation Location, byte Sequence)> entries, int hint = 0)
    {
        bool needsProtection = false;
        List<int> safe = [];
        int index = 0;
        foreach (var (controller, location, sequence) in entries)
        {
            if (_duel.GetLocalPlayer(controller) == 0
                && location is CardLocation.MonsterZone or CardLocation.SpellZone or CardLocation.Grave
                && TagCardSelection.ConsumesResource(_duel.GetCard(0, location, sequence), hint))
                needsProtection = true;
            else
                safe.Add(index);
            index++;
        }
        return needsProtection ? safe.ToArray() : null;
    }
}
