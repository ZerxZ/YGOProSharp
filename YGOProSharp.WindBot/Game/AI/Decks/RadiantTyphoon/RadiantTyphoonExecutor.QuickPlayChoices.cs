namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    // 选项按卡片脚本的描述编号识别，不假设服务器返回的选项顺序。
    private static readonly int[] QuickPlayOptionOrder =
        [CardId.RadiantTyphoonVision, CardId.RadiantTyphoonChant, CardId.RadiantTyphoonAscendance];

    private int SelectQuickPlayOption(IList<int> options, int cardId)
    {
        int offset = cardId switch
        {
            CardId.RadiantTyphoonVision => GetPreferredVisionEffectOffset(),
            CardId.RadiantTyphoonChant => GetPreferredChantEffectOffset(),
            CardId.RadiantTyphoonAscendance => GetPreferredAscendanceEffectOffset(),
            _ => -1
        };
        if (offset < 0) return -1;

        int index = GetOptionIndex(options, cardId, offset);
        if (index < 0)
        {
            offset = offset == 2 ? 3 : 2;
            if (_quickPlay.Used(cardId, offset)) return -1;
            index = GetOptionIndex(options, cardId, offset);
        }
        if (index >= 0)
            _quickPlay.Record(Duel.GetCurrentSolvingChainInfo() ?? GetBuildingChainInfo(), cardId, offset);
        return index;
    }

    private bool ShouldUseChantMstSearch()
    {
        if (_quickPlay.Used(CardId.RadiantTyphoonChant, 3))
        {
            return false;
        }
        if (_quickPlay.Used(CardId.RadiantTyphoonChant, 2) && IsRadiantExpansionComplete())
        {
            return true;
        }
        return Enemy.GetSpellCount() > 0 && !Bot.HasInGraveyard(CardId.MysticalSpaceTyphoon);
    }

    private int GetPreferredVisionEffectOffset()
    {
        bool canDraw = !_quickPlay.Used(CardId.RadiantTyphoonVision, 2);
        bool canSearchMst = !_quickPlay.Used(CardId.RadiantTyphoonVision, 3);
        if (!canDraw)
        {
            return canSearchMst ? 3 : -1;
        }
        if (!canSearchMst)
        {
            return 2;
        }

        if (NeedMstStarter() || ShouldPrioritizeMstAgainstBackrow())
        {
            return 3;
        }
        // When there is no opposing backrow, Vision's draw-two/discard-one
        // effect is the engine action. Its MST search is a later resource
        // action, after the current expansion has finished.
        return 2;
    }

    private int GetPreferredChantEffectOffset()
    {
        bool canSearchMonster = !_quickPlay.Used(CardId.RadiantTyphoonChant, 2);
        bool canSearchMst = !_quickPlay.Used(CardId.RadiantTyphoonChant, 3);
        if (!canSearchMonster)
        {
            return canSearchMst ? 3 : -1;
        }
        if (!canSearchMst)
        {
            return 2;
        }
        return ShouldUseChantMstSearch() ? 3 : 2;
    }

    private int GetPreferredAscendanceEffectOffset()
    {
        bool canRevive = !_quickPlay.Used(CardId.RadiantTyphoonAscendance, 2);
        bool canSearchMst = !_quickPlay.Used(CardId.RadiantTyphoonAscendance, 3);
        if (Duel.Player != 0)
        {
            return canRevive ? 2 : -1;
        }
        if (!canRevive)
        {
            return canSearchMst ? 3 : -1;
        }
        if (!canSearchMst)
        {
            return 2;
        }
        if (NeedMstStarter() || ShouldPrioritizeMstAgainstBackrow())
        {
            return 3;
        }
        return CanUseAscendanceReviveNow() ? 2 : 3;
    }

    private bool IsRadiantResolutionEffect(int cardId, int offset) =>
        _quickPlay.IsResolving(Duel.GetCurrentSolvingChainInfo(), cardId, offset);
}
