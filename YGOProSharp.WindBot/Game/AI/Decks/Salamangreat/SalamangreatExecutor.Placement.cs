namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    public int get_Wolf_linkzone() => Bot.GetMonstersInExtraZone()
        .FirstOrDefault(card => card.IsCode(CardId.SunlightWolf))?.Sequence switch
    {
        5 => 1,
        6 => 3,
        _ => -1
    };
    public int SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false) =>
        PickOpenSpellZone(card ?? Card, avoid_Impermanence);

    public bool SpellSet()
    {
        if (Card.IsCode(CardId.Circle)) return false;
        if (Card.IsCode(CardId.SolemnStrike) && Bot.LifePoints <= 1500) return false;
        return SetWithImpermanence(avoidNegatedColumns: false);
    }

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (player == 0 && location == CardLocation.MonsterZone)
        {
            int linked = get_Wolf_linkzone();
            if (linked >= 0 && (available & (1 << linked)) != 0)
                return 1 << linked;
        }
        return base.OnSelectPlace(cardId, player, location, available);
    }

    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions) =>
        Util.IsTurn1OrMain2() && cardId is CardId.Gazelle or CardId.Spinny or CardId.Foxy
            && positions.Contains(CardPosition.FaceUpDefence) ? CardPosition.FaceUpDefence : 0;

    public int SelectSetPlace(List<int> avoid_list = null, bool avoid = true)
    {
        List<int> zones = [5, 6];
        Util.ShuffleListInPlace(zones);
        foreach (int sequence in zones)
        {
            bool listed = avoid_list?.Contains(sequence) == true;
            if (avoid ? !listed && Bot.MonsterZone[sequence] == null : listed)
                return 1 << sequence;
        }
        return 0;
    }
}
