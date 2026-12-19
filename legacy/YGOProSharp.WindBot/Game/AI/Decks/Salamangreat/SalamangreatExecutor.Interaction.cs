namespace WindBot.Game.AI.Decks;

internal partial class SalamangreatExecutor
{
    private static readonly int[] NormalCounters =
    {
        53262004, 98338152, 32617464, 45041488, CardId.SolemnStrike,
        61257789, 23440231, 27354732, 12408276, 82419869, CardId.Impermanence,
        49680980, 18621798, 38814750, 17266660, 94689635,CardId.AshBlossom,
        74762582, 75286651, 4810828,  44665365, 21123811, _CardId.CrystalWingSynchroDragon,
        82044279, 82044280, 79606837, 10443957, 1621413,
        90809975, 8165596,  9753964,  53347303, 88307361, _CardId.GamecieltheSeaTurtleKaiju,
        5818294,  2948263,  6150044,  26268488, 51447164, _CardId.JizukirutheStarDestroyingKaiju,
        97268402
    };

    private static readonly int[] SkipNegation =
    {
        81275020, 28985331
    };

    public bool G_activate()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return (Duel.Player == 1);
    }

    public bool Hand_act_eff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return (Duel.LastChainPlayer == 1);
    }

    public bool Impermanence_activate() =>
        Should_counter() && spell_trap_activate()
        && TryCounterWithImpermanence(is_should_not_negate, preferSafeColumn: false);
    public bool is_should_not_negate() =>
        Util.GetLastChainCard() is { Controller: 1 } last && last.IsCode(SkipNegation);

    public bool SolemnStrike_activate()
    {
        if (!Should_counter()) return false;
        return (DefaultSolemnStrike() && spell_trap_activate(true));
    }

    public bool SolemnJudgment_activate()
    {
        return !Util.IsChainTargetOnly(Card)
                &&
                !(Duel.Player == 0
                && Duel.LastChainPlayer == -1)
                && DefaultTrap() && spell_trap_activate(true);
    }

    public bool spell_trap_activate(bool isCounter = false, ClientCard target = null)
    {
        target ??= Card;
        if (target.Location is not (CardLocation.SpellZone or CardLocation.Hand)) return true;
        if (target.IsTrap())
            return !Enemy.HasInSpellZone(CardId.RoyalDecreel, true) && !Bot.HasInSpellZone(CardId.RoyalDecreel, true);
        if (!target.IsSpell()) return false;
        if (!isCounter && Enemy.HasInMonstersZone(CardId.NaturalBeast, true)
            && !Bot.HasInHandOrHasInMonstersZone(CardId.GO_SR) && !Bot.HasInSpellZone(CardId.SolemnStrike))
            return false;
        return !Enemy.HasInSpellZone(CardId.ImperialOrder, true) && !Bot.HasInSpellZone(CardId.ImperialOrder, true)
            && !Enemy.HasInMonstersZone(CardId.SwordsmanLV7, true) && !Bot.HasInMonstersZone(CardId.SwordsmanLV7, true);
    }

    public bool Should_counter()
    {
        if (Duel.CurrentChain.Count < 2) return true;
        var previous = Duel.CurrentChain[^2];
        var last = Duel.CurrentChain[^1];
        return previous?.Controller != 0 || previous.Location is not (CardLocation.MonsterZone or CardLocation.SpellZone)
            || last?.Controller != 1 || !last.IsCode(NormalCounters);
    }

    public bool Called_activate()
    {
        if (!DefaultUniqueTrap()) return false;
        var target = CalledByTarget();
        if (target == null) return false;
        AI.SelectCard(target.Id);
        return true;
    }

    private ClientCard CalledByTarget()
    {
        if (Duel.Player == 1)
        {
            var threat = Enemy.MonsterZone.GetShouldBeDisabledBeforeItUseEffectMonster();
            if (threat != null && Enemy.HasInGraveyard(threat.Id)) return threat;
        }

        var last = Util.GetLastChainCard();
        if (last is { Controller: 1, Location: CardLocation.Grave or CardLocation.Hand or CardLocation.MonsterZone or CardLocation.Removed }
            && !last.IsDisabled() && !last.IsShouldNotBeTarget() && !last.IsShouldNotBeSpellTrapTarget()
            && Enemy.HasInGraveyard(last.Id))
            return last;

        var opponent = Enemy.BattlingMonster;
        if (Bot.BattlingMonster != null && opponent != null && !opponent.IsDisabled()
            && opponent.IsCode(_CardId.EaterOfMillions) && Enemy.HasInGraveyard(_CardId.EaterOfMillions))
            return opponent;

        if (Duel.Phase == DuelPhase.BattleStart && Duel.Player == 1
            && Enemy.HasInMonstersZone(_CardId.NumberS39UtopiaTheLightning, true))
            return Enemy.Graveyard.FirstOrDefault(c => c.IsCode(_CardId.NumberS39UtopiaTheLightning));
        return null;
    }
}
