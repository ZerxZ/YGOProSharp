namespace WindBot.Game.AI.Decks;

internal partial class Level8Executor
{
    public override CardPosition OnSelectPosition(int cardId, IList<CardPosition> positions) =>
        SummonPlacement.DefendLowAttack(cardId, positions);

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (location == CardLocation.MonsterZone)
            return SummonPlacement.FirstAvailable(available,
                Zones.z6, Zones.z5, Zones.z0, Zones.z2, Zones.z4, Zones.z1, Zones.z3);
        if (location != CardLocation.SpellZone) return 0;

        if (cardId is CardId.MekkKnightCrusadiaAstram or CardId.ScrapWyvern or CardId.CrystronNeedlefiber)
        {
            int equip = SummonPlacement.EquipInSameColumn(Bot, CardId.BorreloadSavageDragon, available);
            if (equip != 0) return equip;
        }
        return SummonPlacement.FirstAvailable(available, Zones.z4, Zones.z3, Zones.z2, Zones.z1, Zones.z0);
    }

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        bool gainsAttack = attacker.IsCode(CardId.MekkKnightCrusadiaAstram) && defender.IsSpecialSummoned
            || attacker.IsCode(CardId.CrystalWingSynchroDragon) && defender.Level >= 5;
        if (gainsAttack && !attacker.IsDisabled() && !defender.IsMonsterHasPreventActivationEffectInBattle())
            attacker.RealPower += defender.Attack;
        return base.OnPreBattleBetween(attacker, defender);
    }

    private bool Number41BagooskaTheTerriblyTiredTapirSummon()
    {
        if (!Util.IsTurn1OrMain2())
            return false;
        if (Bot.GetMonsterCount() > 3)
            return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool MonsterRepos()
    {
        if (Card.IsFacedown())
            return true;
        if (Card.IsCode(CardId.Number41BagooskaTheTerriblyTiredTapir) && Card.IsDefense())
            return Card.Overlays.Count == 0;
        return DefaultMonsterRepos();
    }
}
