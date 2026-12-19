namespace WindBot.Game.AI.Decks;

internal partial class OrcustExecutor
{
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions) =>
        SummonPlacement.DefendLowAttack(cardId, positions);

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (location == CardLocation.SpellZone)
        {
            if (cardId is CardId.KnightmarePhoenix or CardId.CrystronNeedlefiber)
            {
                int equip = SummonPlacement.EquipInSameColumn(Bot, CardId.BorreloadSavageDragon, available);
                if (equip != 0) return equip;
            }
            return SummonPlacement.FirstAvailable(available, Zones.z0, Zones.z1, Zones.z2, Zones.z3, Zones.z4);
        }
        if (location != CardLocation.MonsterZone) return 0;

        int preferred = PreferredLinkedZone(cardId, available);
        return preferred != 0 ? preferred : SummonPlacement.FirstAvailable(available,
            Zones.z6, Zones.z5, Zones.z1, Zones.z3, Zones.z0, Zones.z4, Zones.z2);
    }

    private int PreferredLinkedZone(int cardId, int available)
    {
        switch (cardId)
        {
            case CardId.SheorcustDingirsu:
                var bardiche = Bot.MonsterZone.FirstOrDefault(card => card?.Id == CardId.ThePhantomKnightsofRustyBardiche);
                return SummonPlacement.FirstAvailable(available & (bardiche?.GetLinkedZones() ?? 0),
                    Zones.z4, Zones.z3, Zones.z2, Zones.z1, Zones.z0);
            case CardId.GalateaTheOrcustAutomaton:
                return SummonPlacement.FirstAvailable(available & Bot.GetLinkedZones(),
                    Zones.z0, Zones.z2, Zones.z1, Zones.z3, Zones.z4);
            case CardId.KnightmarePhoenix:
                if (Enemy.MonsterZone[5]?.HasLinkMarker(CardLinkMarker.Top) == true && (available & Zones.z3) != 0)
                    return Zones.z3;
                if (Enemy.MonsterZone[6]?.HasLinkMarker(CardLinkMarker.Top) == true && (available & Zones.z1) != 0)
                    return Zones.z1;
                return 0;
            default:
                return 0;
        }
    }
}
