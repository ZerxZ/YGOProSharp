namespace WindBot.Game.AI.Decks;

public partial class SuperheavySamuraiExecutor
{
    private bool ScarecrowLinkFunction()
    {
        if (turn.ScarecrowSummoned || turn.ScarecrowUsed ||
            Bot.GetMonstersInExtraZone().Any(card => card.Id == CardId.Scarecrow)) return false;
        if (!Bot.HasInGraveyard(new[] { CardId.Soulpiercer, CardId.Wakaushi, CardId.Benkei, CardId.Wagon })
            && !Bot.HasInMonstersZone(new[] { CardId.Soulpiercer, CardId.Wagon, CardId.Wakaushi })) return false;

        SelectScarecrowMaterial();
        turn.ScarecrowSummoned = true;
        return true;
    }

    private void SelectScarecrowMaterial()
    {
        if (Bot.MonsterZone[0] != null && Bot.MonsterZone[2] != null)
        {
            ClientCard[] blocking = [Bot.MonsterZone[0], Bot.MonsterZone[2]];
            var material = blocking.FirstOrDefault(card => card.Id == CardId.Soulpiercer)
                ?? blocking.FirstOrDefault(card => !IsEndBoardMonster(card.Id) && card.HasSetcode(SamuraiSetcode));
            if (material != null) AI.SelectMaterials(material);
        }
        else if (Bot.HasInMonstersZone(CardId.Soulpiercer))
            AI.SelectMaterials(CardId.Soulpiercer);
        else if (Bot.HasInMonstersZone(CardId.Wagon))
            AI.SelectMaterials(CardId.Wagon);
    }

    private bool ScarecrowFunction()
    {
        bool reviveDiscardedScales = CanDiscardScales();
        int target = reviveDiscardedScales ? CardId.Scales : ScarecrowRevivalTarget();
        AI.SelectCard(reviveDiscardedScales ? CardId.Scales : LinkDiscard());
        AI.SelectNextCard(target);
        if (target == CardId.Soulpiercer && NeedsAnotherScarecrow())
            turn.NeedSecondScarecrow = true;
        turn.ScarecrowUsed = true;
        return true;
    }

    private static readonly int[] DiscardOrder =
    [
        CardId.PsyFrameDriver, CardId.PsyFramegearGamma, CardId.Benkei, CardId.HauntedMansion,
        CardId.EffectVeiler, CardId.SnowRabbit, CardId.JoyousSpring, CardId.Booster, CardId.Wagon,
        CardId.Scales, CardId.LockBird, CardId.MaxxG
    ];

    private int LinkDiscard() => DiscardOrder.FirstOrDefault(Bot.HasInHand, -1);

    private bool CanDiscardScales()
    {
        if (turn.ScalesUsed || !Bot.HasInHand(CardId.Scales)) return false;
        return Bot.Hand.Concat(Bot.Graveyard).Concat(Bot.MonsterZone).Concat(Bot.SpellZone)
            .Count(card => card?.Id == CardId.Scales) == 2;
    }

    private int ScarecrowRevivalTarget()
    {
        if (Bot.HasInGraveyard(CardId.Soulpiercer))
            return Bot.HasInGraveyard(CardId.Scales) && !turn.ScalesUsed ? CardId.Scales : CardId.Soulpiercer;
        if (Bot.HasInGraveyard(CardId.Masurawo)) return CardId.Masurawo;
        if (Bot.HasInGraveyard(CardId.Sarutobi)) return CardId.Sarutobi;
        if (Bot.HasInMonstersZone(CardId.Soulpiercer))
        {
            if (Bot.HasInGraveyard(CardId.Motorbike)) return CardId.Motorbike;
            if (Bot.HasInGraveyard(CardId.Wakaushi)) return CardId.Wakaushi;
        }
        return -1;
    }

    private bool NeedsAnotherScarecrow() =>
        (!Bot.HasInHandOrInSpellZone(CardId.Wakaushi) || turn.WakaushiUsed)
        && (!Bot.HasInHand(CardId.Motorbike) || turn.MotorbikeUsed)
        && (!Bot.HasInHandOrInSpellZone(CardId.Soulpeacemaker) || turn.SoulpeacemakerUsed)
        && (!Bot.HasInSpellZone(CardId.Benkei) || turn.BenkeiUsed)
        && (!turn.WakaushiUsed || !turn.MotorbikeUsed || !turn.SoulpeacemakerUsed || !turn.BenkeiUsed);

    private bool ScarecrowLinkFunction2()
    {
        if (!turn.NeedSecondScarecrow) return false;
        turn.NeedSecondScarecrow = false;
        return true;
    }
}
