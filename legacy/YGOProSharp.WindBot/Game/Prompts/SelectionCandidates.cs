using YGOProSharp.Core;

namespace WindBot.Game;

/// <summary>保留本次询问的原始顺序。执行器可对传入的副本排序，但不能改变回包下标。</summary>
internal sealed class SelectionCandidates(Duel duel, bool attackTarget = false) : IDisposable
{
    private readonly HashSet<ClientCard> _used = new(ReferenceEqualityComparer.Instance);
    private readonly List<(ClientCard Card, int Index, int First, int Second)> _saved = [];

    internal ClientCard[] Resolve(ClassicCardPrompt prompt, bool tribute)
    {
        var cards = new ClientCard[prompt.Cards.Length];
        for (int i = 0; i < cards.Length; ++i)
        {
            var entry = prompt.Cards[i];
            var card = Resolve(entry.Code, entry.Controller, entry.Location, entry.Sequence,
                tribute ? null : (CardPosition)entry.Parameter);
            if (tribute)
                Bind(card, i, entry.Parameter == 0 ? 0 : 1, entry.Parameter);
            cards[i] = card;
        }
        return cards;
    }

    internal ClientCard[] Resolve(ReadOnlySpan<ClassicSumCard> entries)
    {
        var cards = new ClientCard[entries.Length];
        for (int i = 0; i < cards.Length; ++i)
        {
            var entry = entries[i];
            var card = Resolve(entry.Code, entry.Controller, entry.Location, entry.Sequence, null);
            var values = entry.Values;
            int first = values.Value1, second = values.Value2;
            if (second > 0 && first > second)
                (first, second) = (second, first);
            Bind(card, i, first, second);
            cards[i] = card;
        }
        return cards;
    }

    private ClientCard Resolve(int code, int controller, CardLocation location, int sequence, CardPosition? position)
    {
        int side = duel.GetLocalPlayer(controller);
        if ((location & CardLocation.Overlay) != 0)
        {
            var material = new ClientCard(code, CardLocation.Overlay, -1) { Controller = side };
            if (duel.GetCard(side, location & ~CardLocation.Overlay, sequence) is { } host)
                material.OwnTargets.Add(host);
            return material;
        }

        // 检索序号不代表牌堆顺序。解放与选和的末字段是贡献值，只能从公开局面读取表示形式。
        bool deck = location == CardLocation.Deck;
        var card = deck ? null : duel.GetCard(side, location, sequence);
        bool faceUp = position.HasValue ? (position.Value & CardPosition.FaceUp) != 0 : card?.IsFaceup() == true;
        if (!BotPerspective.IsSelectionVisible(side, location, faceUp))
            code = 0;

        // 同址条目也有各自的下标与贡献值。匿名条目不能从旧对象补出对方卡号。
        // 攻击询问中的表示形式与场面不符时，不用旧攻守值替代本次候选。
        if (card != null && (!attackTarget || (CardPosition)card.Position == position)
            && (card.Id == code || side == 0 && (code == 0 || card.Id == 0)) && _used.Add(card))
        {
            if (card.Id == 0 && code > 0)
                card.SetId(code);
            return card;
        }
        return new ClientCard(code, location, deck ? 0 : sequence, (int)(position ?? 0))
            { Controller = side, Owner = side, IsTeammateCard = card?.IsTeammateCard == true };
    }

    private void Bind(ClientCard card, int index, int first, int second)
    {
        _saved.Add((card, card.SelectSeq, card.OpParam1, card.OpParam2));
        card.SelectSeq = index;
        card.OpParam1 = first;
        card.OpParam2 = second;
    }

    public void Dispose()
    {
        foreach (var (card, index, first, second) in _saved)
            (card.SelectSeq, card.OpParam1, card.OpParam2) = (index, first, second);
    }

    internal static int[] Indices(ClientCard[] original, IList<ClientCard> selected)
    {
        if (selected == null || selected.Count > 63)
            return null;
        int[] indices = new int[selected.Count];
        for (int i = 0; i < indices.Length; ++i)
        {
            int index = Array.IndexOf(original, selected[i]);
            if (index < 0 || indices.AsSpan(0, i).Contains(index))
                return null;
            indices[i] = index;
        }
        return indices;
    }
}
