namespace WindBot.Game.AI.Decks;

internal partial class EnneacraftExecutor
{
    private int RouteScalePriority(ClientCard card)
    {
        if (card == null)
            return Int32.MaxValue;
        int index = Array.IndexOf(RouteLevel1Priority, card.Id);
        if (index >= 0)
            return index;
        index = Array.IndexOf(BonusPriority, card.Id);
        if (index >= 0)
            return 100 + index;
        return 1000;
    }

    private int FinalScalePriority(ClientCard card)
    {
        if (card == null || !IsLevel1(card.Id))
            return Int32.MaxValue;
        int baseScore = 0;
        if (IsCore(card.Id) && !HasCoreOnMonsterZone(card.Id))
            baseScore += 50;
        return baseScore + RouteScalePriority(card);
    }

    private int DeploymentPriority(ClientCard card)
    {
        if (card == null)
            return Int32.MaxValue;
        int index = Array.IndexOf(CoreFourIds, card.Id);
        if (index >= 0 && !HasCoreOnMonsterZone(card.Id))
            return index;
        index = Array.IndexOf(BonusPriority, card.Id);
        if (index >= 0)
            return 100 + index;
        return 1000;
    }

    private int FlipPriority(ClientCard card)
    {
        if (card == null)
            return Int32.MaxValue;
        int index = Array.IndexOf(CoreFourIds, card.Id);
        if (index >= 0)
            return index;
        index = Array.IndexOf(BonusPriority, card.Id);
        if (index >= 0)
            return 100 + index;
        return 1000;
    }

    private int PolisRecyclePriority(ClientCard card)
    {
        if (card == null)
            return Int32.MaxValue;
        if (!IsCore(card.Id) && IsLevel1(card.Id) && PendulumScaleCount() < 2)
            return 0;
        int index = Array.IndexOf(CoreFourIds, card.Id);
        if (index >= 0)
            return 100 + index;
        return 200 + FlipPriority(card);
    }

    private int CoreKeepLocationPriority(ClientCard card)
    {
        if (card == null)
            return Int32.MaxValue;
        if (card.Location == CardLocation.Hand)
            return 0;
        if (card.Location == CardLocation.MonsterZone)
            return 1;
        if (IsPendulumScale(card))
            return 2;
        return 3;
    }

    private int ReverthShufflePriority(ClientCard card)
    {
        if (card == null)
            return Int32.MaxValue;
        if (IsLevel9(card.Id) && card.Location == CardLocation.SpellZone)
            return 0;
        if (IsPendulumScale(card))
            return 1;
        if (!IsCore(card.Id))
            return 10 + RouteScalePriority(card);
        return 100 + DeploymentPriority(card);
    }

    private int PreferredMonsterZone(int id)
    {
        if (id == CardId.Asta)
            return 0;
        if (id == CardId.Atori)
            return 1;
        if (id == CardId.Deftero)
            return 2;
        if (id == CardId.Proto)
            return 3;
        return 4;
    }
}
