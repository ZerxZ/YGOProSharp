namespace WindBot.Game;

/// <summary>将协议候选映射到当前席位。只有确实属于场面的候选才复用卡片引用。</summary>
internal sealed class ActionCards(Duel duel)
{
    private readonly HashSet<ClientCard> _previous = [];

    // 旧执行器可从 ClientCard 读取当前菜单的数据。新菜单不能继承上一轮的索引或直攻权限。
    internal void Reset()
    {
        foreach (var card in _previous)
        {
            Array.Clear(card.ActionIndex);
            card.ActionActivateIndex.Clear();
            card.CanDirectAttack = false;
            card.IsLastAttacker = false;
        }
        _previous.Clear();
    }

    internal void BeginBattle()
    {
        Reset();
        foreach (var card in duel.Fields[0].MonsterZone)
            if (card != null)
            {
                card.CanDirectAttack = false;
                card.Attacked = true;
            }
    }

    internal ClientCard Command(int code, int controller, CardLocation location, int sequence, bool allowMissing)
    {
        var card = Resolve(code, controller, location, sequence, allowMissing: allowMissing);
        if (card != null)
            _previous.Add(card);
        return card;
    }

    internal ClientCard Resolve(int code, int controller, CardLocation location, int sequence,
        int subSequence = 0, bool allowMissing = true)
    {
        int side = duel.GetLocalPlayer(controller);
        // 牌堆序号与选项序号无关。不同选项即使同址，也不能共用牌堆的占位对象。
        if (location == CardLocation.Deck)
            return new ClientCard(code, location, 0) { Controller = side };

        bool material = (location & CardLocation.Overlay) != 0;
        var logical = material ? CardLocation.Overlay : location;
        int slot = material ? subSequence : sequence;
        if (side != 0 && code == 0)
            return new ClientCard(0, logical, slot) { Controller = side };

        var card = duel.GetCard(side, (int)location, sequence, subSequence);
        if (card == null)
            return allowMissing ? new ClientCard(code, logical, slot) { Controller = side } : null;
        if (card.Id == 0 && code > 0)
            card.SetId(code);
        return card;
    }
}
