namespace WindBot.Game.AI.Decks;

internal partial class ZefraExecutor
{
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions)
    {
        NamedCard card = CardDatabase.Get(cardId);
        if (cardId == CardId.F_A_DawnDragster && Duel.Turn > 1) return CardPosition.FaceUpAttack;
        if (card.Attack <= 1000) return CardPosition.FaceUpDefence;
        return base.OnSelectPosition(cardId, positions);
    }

    public override int OnSelectOption(IList<int> options)
    {
        if (options.Contains(Util.GetStringId(CardId.MechaPhantomBeastAuroradon, 3)))
        {
            if (opt_1) return options.IndexOf(Util.GetStringId(CardId.MechaPhantomBeastAuroradon, 3));
            else if (opt_0) return 0;
            return options[options.Count - 1];
        }
        return base.OnSelectOption(options);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        NamedCard card = CardDatabase.Get(cardId);
        if (player == 0)
        {
            if (location == CardLocation.SpellZone)
            {
                if (card.HasType(CardType.Pendulum))
                {
                    if ((available & Zones.z4) > 0) return Zones.z4;
                    if ((available & Zones.z0) > 0) return Zones.z0;
                }
                else
                {
                    List<int> keys = new List<int>() { 1, 2, 3 };
                    while (keys.Count > 0)
                    {
                        int index = WindBotRuntime.Random.Next(keys.Count);
                        int key = keys[index];
                        int zone = 1 << key;
                        if ((zone & available) > 0) return zone;
                        keys.Remove(key);
                    }
                }
            }
            else if (location == CardLocation.MonsterZone)
            {
                if (card.HasType(CardType.Link))
                {
                    if ((available & Zones.z5) > 0) return Zones.z5;
                    if ((available & Zones.z6) > 0) return Zones.z6;
                }
            }
        }

        return base.OnSelectPlace(cardId, player, location, available);
    }
}
