namespace WindBot.Game.AI.Decks;

internal partial class TearlamentsExecutor
{
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        NamedCard card = CardDatabase.Get(cardId);
        if (Duel.Turn > 1 && Enemy.GetMonsterCount() <= 0 && (card.Attack > 0 || cardId == CardId.FADawnDragster)
            && Duel.Player == 0)
        {
            return CardPosition.FaceUpAttack;
        }
        else if (Duel.Player == 1)
        {
            if (card.Attack < 2000) return CardPosition.FaceUpDefence;
            int eatk = Util.GetBestAttack(Enemy);
            if (eatk > card.Attack) return CardPosition.FaceUpDefence;
            return CardPosition.FaceUpAttack;
        }
        else
        {
            if (card.Attack <= 1000) return CardPosition.FaceUpDefence;
        }
        return base.OnSelectPosition(cardId, positions);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            if (cardId == CardId.SprightElf)
            {
                if ((Zones.z5 & available) > 0) return Zones.z5;
                if ((Zones.z6 & available) > 0) return Zones.z6;
            }
            if (cardId == CardId.TearlamentsRulkallos && Bot.HasInExtra(CardId.SprightElf))
            {
                if ((Zones.z2 & available) > 0) return Zones.z2;
                if ((Zones.z0 & available) > 0) return Zones.z0;
            }
            ClientCard card = Bot.MonsterZone[5];
            if (card != null && card.Id == CardId.SprightElf)
            {
                if ((Zones.z0 & available) > 0) return Zones.z0;
                if ((Zones.z2 & available) > 0) return Zones.z2;
            }
            card = Bot.MonsterZone[6];
            if (card != null && card.Id == CardId.SprightElf)
            {
                if ((Zones.z4 & available) > 0) return Zones.z4;
                if ((Zones.z2 & available) > 0) return Zones.z2;
            }
        }
        if (player == 0 && location == CardLocation.SpellZone && location != CardLocation.FieldZone)
        {
            List<int> keys = [0, 1, 2, 3, 4];
            while (keys.Count > 0)
            {
                int index = WindBotRuntime.Random.Next(keys.Count);
                int key = keys[index];
                int zone = 1 << key;
                if ((zone & available) > 0) return zone;
                keys.Remove(key);
            }
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override int OnSelectOption(IList<int> options)
    {
        if (options.Count == 2 && (isYgoPro ? options.Contains(1190) : options.Contains(573)))
        {
            return kitkallosToHand ? 0 : 1;
        }
        return base.OnSelectOption(options);
    }

    public override bool OnSelectYesNo(int desc)
    {
        if (desc == 1233663200) pendingPerlereinoSearch = true;
        return base.OnSelectYesNo(desc);
    }
}
