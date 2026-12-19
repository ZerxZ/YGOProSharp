namespace WindBot.Game;

internal sealed partial class DuelEvents
{
    private void TrackDeckMove(int cardId, int previousController, CardLocation previousLocation, int currentController, CardLocation currentLocation)
    {
        if (!_botDeckActive)
            return;

        bool leavesBotDeck = previousController == 0 && previousLocation == CardLocation.Deck;
        bool entersBotDeck = currentController == 0 && currentLocation == CardLocation.Deck;
        if (leavesBotDeck == entersBotDeck)
            return;

        if (leavesBotDeck)
            _duel.Fields[0].TrackRemoveFromDeck(cardId);
        else
            _duel.Fields[0].TrackAddToDeck(cardId);
    }

    private void ValidateBotDeckCount()
    {
        if (_botDeckActive)
            _duel.Fields[0].ValidateTrackedDeckCount(_duel.Fields[0].Deck.Count);
    }

    // 这些消息的列表元素都是四字节卡号或地址。整批收全后才能改动牌堆和执子席位。
    private static bool HasWords(BinaryReader packet, int count) =>
        packet.BaseStream.Length - packet.BaseStream.Position >= count * sizeof(int);

    private bool CanSeePrivateCards(int player) => player == 0 && _botDeckActive;

    private int VisibleCode(int player, uint encoded, bool faceUp = false) =>
        CanSeePrivateCards(player) || faceUp || (encoded & 0x80000000) != 0
            ? (int)(encoded & 0x7fffffff) : 0;

    private void OnDraw(BinaryReader packet)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        int count = packet.ReadByte();
        if ((uint)player > 1u || !HasWords(packet, count))
            return;

        if (_debug)
            Logger.WriteLine($"({player} draw {count} card)");
        var deck = _duel.Fields[player].Deck;
        for (int i = 0; i < count; ++i)
        {
            uint encoded = packet.ReadUInt32();
            int id = VisibleCode(player, encoded);
            var card = deck.Count > 0 ? deck[^1] : new ClientCard(id, CardLocation.Deck, 0) { Owner = player };
            if (deck.Count > 0)
                deck.RemoveAt(deck.Count - 1);
            Duel.PrepareMove(card, CardLocation.Deck, CardLocation.Hand);
            int position = (int)((encoded & 0x80000000) != 0 ? CardPosition.FaceUp : CardPosition.FaceDown);
            _duel.AddCard(CardLocation.Hand, card, player, -1, position, id);
            TrackDeckMove(id, player, CardLocation.Deck, player, CardLocation.Hand);
        }
        ValidateBotDeckCount();
        _ai.OnDraw(player);
    }

    private void OnShuffleDeck(BinaryReader packet)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        if ((uint)player <= 1u)
            foreach (var card in _duel.Fields[player].Deck)
                card.SetId(0);
    }

    private void OnShuffleHidden(BinaryReader packet, CardLocation location)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        int count = packet.ReadByte();
        if ((uint)player > 1u || !HasWords(packet, count))
            return;

        // 洗手牌和里侧额外会复用槽位对象，旧卡的取消记录不能留给新卡。
        if (player == 0 && count > 0)
            _ai.TagSummons.Reset();
        foreach (var card in _duel.Fields[player].CardsAt(location))
        {
            if (count == 0)
                break;
            if (card == null || location == CardLocation.Extra && card.IsFaceup())
                continue;
            card.SetId(VisibleCode(player, packet.ReadUInt32()));
            count--;
        }
    }

    private void OnShuffleSetCard(BinaryReader packet)
    {
        var location = (CardLocation)packet.ReadByte();
        int count = packet.ReadByte();
        if (location is not (CardLocation.MonsterZone or CardLocation.SpellZone) || !HasWords(packet, count * 2))
            return;

        var shuffled = new ClientCard[count];
        for (int i = 0; i < count; i++)
        {
            var from = ReadAddress(packet);
            if (from.Location != location)
                continue;
            shuffled[i] = from.Resolve(_duel);
            shuffled[i]?.SetId(0);
        }

        // 暗牌洗切后无法分辨原卡。混有队友卡时保守保护整组，不追踪暗牌顺序。
        if (_ai.IsTag && shuffled.Any(card => card is { Controller: 0, IsTeammateCard: true }))
            foreach (var card in shuffled)
                if (card is { Controller: 0 })
                    card.IsTeammateCard = true;

        for (int i = 0; i < count; i++)
        {
            var to = ReadAddress(packet);
            var card = shuffled[i];
            // 普通暗牌的目的地址为零。带公开素材的宿主需要同步新格位。
            if (card == null || to.Location != location || to.Player != card.Controller)
                continue;
            var zone = _duel.Fields[to.Player].CardsAt(location);
            int previous = card.Sequence;
            if ((uint)to.Sequence >= zone.Count || (uint)previous >= zone.Count)
                continue;
            var other = zone[to.Sequence];
            zone[previous] = other;
            zone[to.Sequence] = card;
            card.Sequence = to.Sequence;
            if (other != null)
                other.Sequence = previous;
        }
    }

    private void OnSwapGraveDeck(BinaryReader packet)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        ClientField field = _duel.Fields[player];
        IList<ClientCard> oldDeck = field.Deck.ToList();
        IList<ClientCard> oldGraveyard = field.Graveyard.ToList();
        if (player == 0 && _botDeckActive)
            field.TrackReplaceDeck(oldGraveyard.Where(card => card != null && !card.IsExtraCard()));
        field.Deck.Clear();
        field.Graveyard.Clear();

        int deckSequence = 0;
        int extraSequence = field.ExtraDeck.TakeWhile(card => !card.IsFaceup()).Count();
        foreach (ClientCard card in oldGraveyard)
        {
            card.LastLocation = CardLocation.Grave;
            if (card.IsExtraCard())
            {
                _duel.AddCard(CardLocation.Extra, card, player, extraSequence++,
                    (int)CardPosition.FaceDownDefence, card.Id);
            }
            else
            {
                _duel.AddCard(CardLocation.Deck, card, player, deckSequence++,
                    (int)CardPosition.FaceDownDefence, card.Id);
            }
        }

        int graveSequence = 0;
        foreach (ClientCard card in oldDeck)
        {
            card.LastLocation = CardLocation.Deck;
            _duel.AddCard(CardLocation.Grave, card, player, graveSequence++,
                (int)CardPosition.FaceUp, card.Id);
        }
        ValidateBotDeckCount();
    }

    private void OnTagSwap(BinaryReader packet)
    {
        int player = _duel.GetLocalPlayer(packet.ReadByte());
        int mainCount = packet.ReadByte();
        int extraCount = packet.ReadByte();
        int faceUpCount = packet.ReadByte();
        int handCount = packet.ReadByte();
        packet.ReadInt32(); // 不保留牌顶卡号。
        if ((uint)player > 1u || faceUpCount > extraCount || !HasWords(packet, handCount + extraCount))
            return;

        var field = _duel.Fields[player];
        if (player == 0)
        {
            ValidateBotDeckCount();
            _botDeckActive = !_botDeckActive;
            _ai.TagSummons.Reset();
            _ai.ClearCommandSelections();
            _ai.ResetPlans();
            field.DeckTrackingActive = _botDeckActive;
        }

        field.Deck.Clear();
        for (int i = 0; i < mainCount; i++)
            field.Deck.Add(new ClientCard(0, CardLocation.Deck, i, (int)CardPosition.FaceDownDefence)
                { Owner = player, Controller = player });

        field.Hand.Clear();
        for (int i = 0; i < handCount; i++)
        {
            uint encoded = packet.ReadUInt32();
            int code = VisibleCode(player, encoded);
            // 后执子的开局手牌没有 DRAW 消息，仅首次接手时扣除。
            if (CanSeePrivateCards(player) && _botDeckNeedsInitialHandSync)
                field.TrackRemoveFromDeck(code);
            var position = (encoded & 0x80000000) != 0 ? CardPosition.FaceUp : CardPosition.FaceDown;
            field.Hand.Add(new ClientCard(code, CardLocation.Hand, i, (int)position)
                { Owner = player, Controller = player });
        }

        field.ExtraDeck.Clear();
        for (int i = 0; i < extraCount; i++)
        {
            uint encoded = packet.ReadUInt32();
            bool faceUp = i >= extraCount - faceUpCount || (encoded & 0x80000000) != 0;
            int code = VisibleCode(player, encoded, faceUp);
            var position = faceUp ? CardPosition.FaceUpDefence : CardPosition.FaceDownDefence;
            field.ExtraDeck.Add(new ClientCard(code, CardLocation.Extra, i, (int)position)
                { Owner = player, Controller = player });
        }
        if (CanSeePrivateCards(player))
        {
            _botDeckNeedsInitialHandSync = false;
            ValidateBotDeckCount();
        }
    }
}
