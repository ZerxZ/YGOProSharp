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
        _cardHint = hint;
        _cancelableSummon = prompt.Cancelable && !prompt.Finishable &&
            (window.Tribute ? _ai.TagSummons.HasPending : _ai.SelectingTagMaterials(hint));
        int[] safe = null;
        using var candidates = new SelectionCandidates(_duel, attackTarget: hint == HintMsg.AttackTarget);
        var cards = candidates.Resolve(prompt, window.Tribute);
        var targets = window.Tribute ? default : EffectIntent.Targets(_ai, hint, cards);
        var fallback = window.Tribute ? cards : ResourceSelection.Order(cards, hint);
        if (fallback != cards)
        {
            // 重试沿用资源顺序。只改变尝试顺序，卡组回调和回包仍对应原始候选。
            safe = fallback.Where(c => !_ai.IsTag || !TagCardSelection.ConsumesResource(c, hint))
                .Select(c => Array.IndexOf(cards, c)).ToArray();
        }
        else if (!targets.Active && _ai.IsTag && (window.Tribute || _ai.ShouldProtectCards(hint)))
            safe = TagCardSelection.SafeIndices(cards, hint);
        window.RegisterChoices(_responses, safe, targets);
        if (!_responses.HasChoices)
        {
            Reject("没有符合要求的选卡组合");
            return;
        }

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

        var selected = window.Tribute
            ? _ai.OnSelectTribute(cards, window.Min, window.Max, hint, window.CanStop)
            : _ai.SelectCards(cards, window.Min, window.Max, hint, window.CanStop, targets, fallback, prompt.Finishable);
        if (SelectionCandidates.Indices(cards, selected) is { } indices && window.Encode(indices) is { } answer)
            SendResponse(answer);
        else
            TrySendNextFallbackResponse();
    }
}
