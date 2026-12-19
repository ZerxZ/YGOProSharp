namespace WindBot.Game.AI.Decks;

/// <summary>手牌发动后，先选择要盖放的陷阱，再处理弃牌。中途其他区域的送墓询问不消耗计划。</summary>
internal sealed class PumpkingHandPlan
{
    private ClientCard _source;
    private bool _callSelected;
    private bool _discardSelf;

    public bool IsPending => _source != null;

    public void Begin(ClientCard source, bool discardSelf)
    {
        _source = source;
        _discardSelf = discardSelf;
        _callSelected = false;
    }

    public void Reset()
    {
        _source = null;
        _discardSelf = false;
        _callSelected = false;
    }

    // 返回 true 但没有指定卡片时，由执行器根据当前手牌决定弃牌。
    public bool TryChoose(CardSelectionPrompt prompt, out ClientCard preferred)
    {
        preferred = null;
        var cards = prompt.Cards;
        if (!IsPending || cards == null || cards.Count == 0)
            return false;

        if (!_callSelected && prompt.Hint is HintMsg.Set or 0)
        {
            preferred = cards.FirstOrDefault(c => c.Controller == 0
                && c.Location is CardLocation.Deck or CardLocation.Grave
                && c.IsCode(PumpkingExecutor.CardId.CallOfTheHaunted));
            if (preferred != null)
            {
                _callSelected = true;
                return true;
            }
        }

        // 盖放后的弃牌可以没有第二次 Hint。明确指定其他目的的手牌询问要留给对应效果。
        bool discard = prompt.Hint is HintMsg.Discard or HintMsg.ToGrave || (_callSelected && prompt.Hint == 0);
        if (!discard || !prompt.AllFromOurHand)
            return false;

        if (_discardSelf)
        {
            // 同名卡可能有多张，优先丢掉发动效果的那一张。
            preferred = cards.FirstOrDefault(c => c == _source)
                ?? cards.FirstOrDefault(c => c.MatchesSnapshot(_source))
                ?? cards.FirstOrDefault(c => c.IsCode(PumpkingExecutor.CardId.PumpkingTheKingOfGraveGhosts));
        }
        Reset();
        return true;
    }
}
