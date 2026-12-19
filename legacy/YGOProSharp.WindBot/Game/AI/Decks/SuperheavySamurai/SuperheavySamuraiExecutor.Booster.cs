namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private bool BoosterEquipFunction()
    {
        if (Card.Location != CardLocation.Hand || turn.BoosterUsed || HasPendingStarter()) return false;
        var levelFour = Bot.GetFaceupMonsters().Where(card => card.Level == 4).ToList();
        if (levelFour.Count == 0 || levelFour.Any(card => card.Id == CardId.Soulpiercer)) return false;
        if (CanReviveInsteadOfBooster()) return false;
        if (!Bot.HasInExtra(CardId.IP) || !turn.PendulumSummoned) turn.NeedGearGigant = true;
        return true;
    }

    private bool HasPendingStarter()
    {
        bool IsPending(ClientCard card) => card.Id switch
        {
            CardId.Soulpiercer => true,
            CardId.Soulpeacemaker => !turn.SoulpeacemakerUsed,
            CardId.Wakaushi => !turn.WakaushiUsed,
            CardId.Benkei => !turn.BenkeiUsed,
            _ => false
        };
        return Bot.Hand.GetMonsters().Any(card => IsPending(card)
            || (card.Id == CardId.Motorbike && !turn.MotorbikeUsed)
            || (card.Id == CardId.Wagon && (!turn.WagonUsed || !turn.NormalSummoned)))
            || Bot.GetSpells().Any(card => card.IsFaceup() && IsPending(card));
    }

    private bool CanReviveInsteadOfBooster()
    {
        if (Bot.HasInGraveyard(CardId.Soulpiercer)
            && (Bot.HasInMonstersZone(CardId.Scarecrow) || Bot.HasInExtra(CardId.Scarecrow))) return true;
        return !turn.NormalSummoned && Bot.HasInHand(CardId.Scales)
            && Bot.Graveyard.Any(card => card?.Level == 4 && card.HasRace(CardRace.Machine));
    }

    private bool BoosterEquipFunction2() =>
        Bot.HasInExtra(CardId.IP) && turn.PendulumSummoned && !turn.BoosterUsed;
    private bool BoosterEquipFunction3() =>
        Bot.HasInMonstersZone(CardId.IP) && turn.PendulumSummoned && !turn.BoosterUsed
        && !Bot.GetFaceupMonsters().Any(card => !IsEndBoardMonster(card.Id) && card.Id != CardId.Scarecrow);

    private bool BoosterFunction()
    {
        if (Card.Location == CardLocation.SpellZone)
        {
            turn.BoosterUsed = true;
            return true;
        }
        return false;
    }

    private bool GearGigantXyzFunction()
    {
        if (turn.NeedGearGigant)
        {
            turn.NeedGearGigant = false;
            return true;
        }
        return false;
    }

    private bool GearGigantFunction()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (!Bot.HasInHand(CardId.Motorbike) && !turn.MotorbikeUsed)
            AI.SelectCard(CardId.Motorbike);
        else if (!Bot.HasInHandOrInSpellZone(CardId.Wakaushi) && !turn.WakaushiUsed)
            AI.SelectCard(CardId.Wakaushi);
        else if (!Bot.HasInHand(CardId.Soulpiercer)
            && (!turn.NormalSummoned || Bot.GetFaceupMonsters().Any(card => card.HasSetcode(SamuraiSetcode))))
            AI.SelectCard(CardId.Soulpiercer);
        return true;
    }
}
