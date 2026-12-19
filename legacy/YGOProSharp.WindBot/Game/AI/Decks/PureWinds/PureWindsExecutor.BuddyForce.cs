namespace WindBot.Game.AI.Decks;

internal partial class PureWindsExecutor
{
    // 先选场上的同种族怪兽，结算时再选手牌或墓地中的另一张怪兽。
    private static readonly (int Field, int Revive)[] GustoRevivalPairs =
    [
        (CardId.DaigustoSphreez, CardId.PilicaDescendantOfGusto),
        (CardId.DaigustoSphreez, CardId.WindaPriestessOfGusto),
        (CardId.PilicaDescendantOfGusto, CardId.DaigustoSphreez),
        (CardId.WindaPriestessOfGusto, CardId.DaigustoSphreez),
        (CardId.WindaPriestessOfGusto, CardId.DaigustoGulldos),
        (CardId.PilicaDescendantOfGusto, CardId.DaigustoGulldos),
        (CardId.DaigustoGulldos, CardId.DaigustoSphreez)
    ];

    private bool SuperTeamBuddyForceUniteeff()
    {
        if (Duel.CurrentChain.Any(card => card.IsCode(CardId.SuperTeamBuddyForceUnite)))
            return false;
        if (Card.Location == CardLocation.Grave)
        {
            AI.SelectCard(CardId.SuperTeamBuddyForceUnite);
            return true;
        }

        foreach (var (field, revive) in GustoRevivalPairs)
        {
            if (Bot.HasInMonstersZone(field, faceUp: true) && Bot.HasInGraveyard(revive))
                return SelectBuddyForcePair(field, revive, CardPosition.FaceUpAttack);
        }
        if (Bot.HasInGraveyard(CardId.PilicaDescendantOfGusto) &&
            Bot.HasInMonstersZone(CardId.WindaPriestessOfGusto, faceUp: true))
            return SelectBuddyForcePair(CardId.WindaPriestessOfGusto, CardId.PilicaDescendantOfGusto, CardPosition.FaceUpDefence);

        return SelectOtherBuddyForcePair();
    }

    private bool SelectBuddyForcePair(int field, int revive, CardPosition position)
    {
        AI.SelectCard(field);
        AI.SelectNextCard(revive);
        AI.SelectPosition(position);
        return true;
    }

    private bool SelectOtherBuddyForcePair()
    {
        var partners = Bot.GetMonsters().Where(c => c.IsFaceup() && c.Race != 0).ToList();
        foreach (int id in BuddyForceTargets)
        {
            var revive = Bot.Graveyard.FirstOrDefault(c => c.IsCode(id) && c.IsCanRevive());
            if (revive == null)
                continue;
            var partner = partners.FirstOrDefault(c => c.Race == revive.Race && !c.IsCode(id));
            if (partner != null)
                return SelectBuddyForcePair(partner.Id, id, CardPosition.FaceUpAttack);
        }

        if (Util.GetBotAvailZonesFromExtraDeck() == 0 || Bot.HasInHand(CardId.SpeedroidTaketomborg))
            return false;
        var speedroid = partners.FirstOrDefault(c => c.IsCode(CardId.SpeedroidTerrortop,
            CardId.SpeedroidRedEyedDice, CardId.HiSpeedroidChanbara));
        if (speedroid == null)
            return false;
        AI.SelectCard(speedroid);
        AI.SelectNextCard(CardId.SpeedroidRedEyedDice, CardId.SpeedroidTerrortop, CardId.SpeedroidTaketomborg);
        return true;
    }
}
