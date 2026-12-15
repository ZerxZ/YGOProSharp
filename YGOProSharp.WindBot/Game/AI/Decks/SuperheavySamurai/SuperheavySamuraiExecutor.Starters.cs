namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private bool MotorbikeFunction()
    {
        if (Card.Location == CardLocation.Hand && !DefaultCheckWhetherCardIsNegated(Card))
        {
            AI.SelectCard(MotorbikeSearchTarget());
            turn.MotorbikeUsed = true;
            return true;
        }
        if (Card.Location != CardLocation.MonsterZone || !turn.RaiseMotorbikeLevel) return false;
        AI.SelectCard(Card);
        turn.RaiseMotorbikeLevel = false;
        return true;
    }

    private int MotorbikeSearchTarget()
    {
        if (NeedsWakaushi()) return CardId.Wakaushi;
        if (!turn.NormalSummoned && Bot.GetFaceupMonsters().Count == 0) return CardId.Soulpiercer;
        if (!Bot.HasInHandOrInSpellZone(CardId.Soulpeacemaker) && !turn.SoulpeacemakerUsed &&
            (turn.NormalSummoned || Bot.HasInMonstersZone(CardId.Scarecrow)))
            return CardId.Soulpeacemaker;
        return CardId.Soulpiercer;
    }

    private bool BoosterNormalSummonFunction() =>
        !turn.BoosterUsed && Bot.Hand.Count(card => card?.Id == CardId.Booster) >= 2 && NormalSummonFunction();
    private static readonly int[] ScalesTargets =
        [CardId.Soulpiercer, CardId.Motorbike, CardId.Wakaushi, CardId.Wagon, CardId.Booster];

    private bool ScalesNormalSummonFunction() =>
        (Bot.HasInGraveyard(ScalesTargets) || (Bot.HasInHand(CardId.Booster) && !turn.BoosterUsed))
        && NormalSummonFunction();

    private bool NormalSummonFunction()
    {
        if (!DefaultMonsterSummon()) return false;
        turn.NormalSummoned = true;
        return true;
    }

    private bool ScalesFunction()
    {
        AI.SelectCard(ScalesTargets);
        turn.ScalesUsed = true;
        return true;
    }

    private bool WagonFunction()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.Wagon, 0))
            return Card.IsAttack();
        if (ActivateDescription != Util.GetStringId(CardId.Wagon, 1)) return false;
        SelectEquipment(!Bot.HasInHandOrHasInMonstersZone(CardId.Soulpiercer));
        turn.WagonUsed = true;
        return true;
    }

    private void SelectEquipment(bool preferSoulpiercer)
    {
        if (preferSoulpiercer)
            AI.SelectCard(CardId.Soulpiercer);
        else if (!Bot.HasInHand(CardId.Soulpeacemaker) && !turn.SoulpeacemakerUsed)
            AI.SelectCard(CardId.Soulpeacemaker);
        else if (!Bot.HasInHand(CardId.Booster) && !turn.BoosterUsed)
            AI.SelectCard(CardId.Booster);
    }

    private bool SoulpiercerFunction()
    {
        if (Card.Location != CardLocation.Grave) return false;
        AI.SelectCard(SoulpiercerSearchTarget());
        return true;
    }

    private int SoulpiercerSearchTarget()
    {
        if (!Bot.HasInHand(CardId.Motorbike) && !turn.MotorbikeUsed) return CardId.Motorbike;
        if (NeedsWakaushi()) return CardId.Wakaushi;
        if (!Bot.HasInHand(CardId.Soulpeacemaker) && !turn.SoulpeacemakerUsed) return CardId.Soulpeacemaker;
        if (CanExtendWithScales()) return CardId.Scales;
        if (!Bot.HasInHand(CardId.Wagon) && !turn.WagonUsed) return CardId.Wagon;
        if (!turn.PendulumSummoned && Bot.Hand.Count(IsPendulumCandidate) < 2) return CardId.Wakaushi;
        if (!Bot.HasInHand(CardId.Booster) && !turn.BoosterUsed) return CardId.Booster;
        if (!Bot.HasInHandOrInSpellZone(CardId.Soulhorns)
            && (Bot.HasInMonstersZone(CardId.Sarutobi) || Bot.HasInMonstersZone(CardId.Masurawo)))
            return CardId.Soulhorns;
        return CardId.Wakaushi;
    }

    private bool CanExtendWithScales() =>
        !Bot.HasInHand(CardId.Scales) && !turn.ScalesUsed && (!turn.NormalSummoned || !turn.PendulumSummoned)
        && (turn.SoulpeacemakerUsed || !Bot.HasInHandOrInSpellZone(CardId.Soulpeacemaker));
}
