namespace WindBot.Game.AI.Decks;

public partial class TimeThiefExecutor
{
    private bool PerpetuaEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (ActivateDescription == Util.GetStringId(XYZs.TimeThiefPerpetua, 0) ||
            Duel.Phase == DuelPhase.Standby)
        {
            return true;
        }

        if (ActivateDescription == Util.GetStringId(XYZs.TimeThiefPerpetua, 1) ||
            ActivateDescription == -1)
        {
            return Bot.GetMonsters().Any(card =>
                card != Card &&
                card.IsFaceup() &&
                card.HasType(CardType.Xyz));
        }

        return false;
    }

    private bool RetrograteEffect()
    {
        ClientCard lastChainCard = Util.GetLastChainCard();
        return Duel.LastChainPlayer == 1 &&
            lastChainCard != null &&
            (lastChainCard.IsSpell() || lastChainCard.IsTrap()) &&
            !DefaultTrapWillBeNegated();
    }

    private bool TimeThiefStartupEffect()
    {
        if (Card.Location == CardLocation.Hand)
        {
            return !DefaultSpellWillBeNegated();
        }

        if (Card.Location == CardLocation.Grave)
        {
            return true;
        }

        return false;
    }

    private bool TimeThiefHackEffect()
    {
        if (Card.Location == CardLocation.SpellZone && Card.IsFaceup())
        {
            return Duel.Player == 0 &&
                Duel.Phase == DuelPhase.Main1 &&
                Bot.GetMonsters().Any(card => card.IsFaceup() &&
                    card.HasType(CardType.Xyz) && card.Overlays.Count > 0);
        }

        return !DefaultSpellWillBeNegated() &&
            !Bot.HasInSpellZone(Spells.TimeThiefHack, true);
    }

    private bool TimeThiefFlyBackEffect()
    {
        if (Card.Location == CardLocation.Grave)
            return Enemy.Graveyard.Count > 0;

        return Card.Location == CardLocation.SpellZone &&
            !DefaultTrapWillBeNegated();
    }

    private bool TimeThiefWinderEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (Card.Location == CardLocation.Hand)
        {
            return Bot.GetMonsters().Any(card =>
                card.IsFaceup() && card.HasType(CardType.Xyz) && card.Overlays.Count > 0);
        }

        return Card.Location == CardLocation.MonsterZone;
    }

    private bool TimeThiefBezelShipEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (Card.Location == CardLocation.Grave)
            return true;

        if (Card.Location == CardLocation.MonsterZone)
        {
            return DefaultOnBecomeTarget() ||
                Duel.Player == 1 ||
                Duel.Phase >= DuelPhase.Main2;
        }

        return false;
    }

    private bool TimeThiefCronocorderEffect()
    {
        if (Card.Location == CardLocation.Grave)
            return true;

        return Card.Location == CardLocation.MonsterZone &&
            !DefaultCheckWhetherCardIsNegated(Card) &&
            Bot.UnderAttack;
    }

    private bool FoolishBurialTarget()
    {
        if (Bot.LifePoints > 1000)
        {
            AI.SelectCard(
                Monsters.PerformTrickClown,
                Monsters.TimeThiefBezelShip,
                Monsters.TimeThiefCronocorder,
                Monsters.TimeThiefRegulator);
        }
        else
        {
            AI.SelectCard(
                Monsters.TimeThiefBezelShip,
                Monsters.TimeThiefCronocorder,
                Monsters.TimeThiefRegulator);
        }
        return true;
    }
}
