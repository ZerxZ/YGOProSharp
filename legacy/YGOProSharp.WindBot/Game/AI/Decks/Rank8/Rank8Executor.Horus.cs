namespace WindBot.Game.AI.Decks;

internal partial class Rank8Executor
{
    // 荷鲁斯族 Level 8 怪兽 ID 列表
    private static readonly int[] HorusMonsterIds = {
        CardId.ImsetyGloryOfHorus,
        CardId.QebehsenuefProtectionOfHorus,
        CardId.HapiGuidanceOfHorus,
        CardId.DuamutefBlessingOfHorus,
    };

    private bool HasActiveKingsSarcophagus()
    {
        return Bot.HasInSpellZone(CardId.KingsSarcophagus, true, true)
            || Bot.HasInSpellZone(CardId.WallsOfTheImperialTomb, true, true);
    }

    private ClientCard GetHorusEngineDiscard(ClientCard excluded = null)
    {
        int[] priority = {
            CardId.HapiGuidanceOfHorus,
            CardId.DuamutefBlessingOfHorus,
            CardId.QebehsenuefProtectionOfHorus,
            CardId.ImsetyGloryOfHorus,
            CardId.Terraforming,
            CardId.WallsOfTheImperialTomb,
            CardId.MagicalMeltdown,
            CardId.TradeIn,
            CardId.MekkKnightIndigoEclipse,
            CardId.MekkKnightPurpleNightfall,
            CardId.NemesesCorridor,
            CardId.AleisterTheInvoker,
            CardId.Raigeki,
            CardId.HeavyStorm,
            CardId.HarpiesFeatherDuster,
        };
        foreach (int id in priority)
        {
            ClientCard discard = Bot.Hand.FirstOrDefault(c => c != excluded && c.IsCode(id));
            if (discard != null)
                return discard;
        }
        return Bot.Hand.FirstOrDefault(c =>
            c != excluded
            && !c.IsCode(CardId.MonsterReborn)
            && !c.IsCode(CardId.Invocation));
    }

    private List<int> GetHorusMonsterPriority()
    {
        return HorusMonsterIds
            .OrderBy(id => Bot.HasInHand(id)
                || Bot.HasInGraveyard(id)
                || Bot.HasInMonstersZone(id) ? 1 : 0)
            .ToList();
    }

    private bool KingsSarcophagusActivate()
    {
        if (Card.Location != CardLocation.Hand)
            return false;

        bool hasKingsSarcophagus = Bot.SpellZone.Take(5).Any(c =>
            c != null
            && c.IsCode(CardId.KingsSarcophagus)
            && c.IsFaceup()
            && !c.IsDisabled());
        if (hasKingsSarcophagus)
            return false;

        if (HasMekkKnightSummonInHand())
        {
            int zones = GetMekkKnightSetupSpellZones();
            if (zones != 0)
                AI.SelectPlace(zones);
        }
        return true;
    }

    private bool KingsSarcophagusEffect()
    {
        if (Card.Location != CardLocation.SpellZone || DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Duel.Phase is not (DuelPhase.Main1 or DuelPhase.Main2))
            return RemoveBattleOpponent();

        if (Bot.GetMonsterCount() >= 5) return false;
        var monsters = HorusMonsterIds.Where(id => !_horusSpecialSummonedThisTurn.Contains(id)
            && !Bot.HasInGraveyard(id) && Bot.HasInDeck(id)).ToList();
        if (monsters.Count == 0 || GetHorusEngineDiscard() is not { } discard) return false;

        AI.SelectCard(discard);
        AI.SelectNextCard(monsters);
        return true;
    }

    private bool RemoveBattleOpponent()
    {
        var own = Bot.BattlingMonster;
        var enemy = Enemy.BattlingMonster;
        if (own == null || enemy == null) return false;
        if (!enemy.IsFacedown() && !enemy.IsMonsterInvincible() && own.GetDefensePower() > enemy.GetDefensePower())
            return false;
        _kingsSarcophagusBattleEffectUsed = true;
        return true;
    }

    private bool CanReplaceFieldSpell()
    {
        var field = Bot.GetFieldSpellCard();
        if (field == null) return true;
        // 暴走魔法阵已经完成检索后，换成石壁。
        return field.IsCode(CardId.MagicalMeltdown)
            && (HasAleisterAccess() || _aleisterSearchedInvocation);
    }

    private bool HasAleisterAccess() => Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.AleisterTheInvoker);

    private bool WallsOfTheImperialTombEffect()
    {
        if (Card.Location == CardLocation.Hand) return CanReplaceFieldSpell();

        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (Bot.Hand.Count < 2)
            return false;

        bool searchImsety = !Bot.HasInHand(CardId.ImsetyGloryOfHorus)
            && !Bot.HasInGraveyard(CardId.ImsetyGloryOfHorus);

        bool needLevel8 = Bot.HasInHand(CardId.TradeIn)
            && !Bot.Hand.IsExistingMatchingCard(c => c.Level == 8);

        if (!searchImsety && !needLevel8)
            return false;

        AI.SelectCard(GetHorusMonsterPriority());
        AI.SelectNextCard(
            CardId.WallsOfTheImperialTomb,
            CardId.HeavyStorm,
            CardId.HarpiesFeatherDuster,
            CardId.Raigeki,
            CardId.QebehsenuefProtectionOfHorus,
            CardId.HapiGuidanceOfHorus,
            CardId.DuamutefBlessingOfHorus
        );
        return true;
    }

    private bool HorusMonsterSpSummon()
    {
        if (Card.IsCode(CardId.DuamutefBlessingOfHorus))
            AI.SelectPosition(CardPosition.FaceUpAttack);
        _horusSpecialSummonedThisTurn.Add(Card.Id);
        return true;
    }

    private bool ImsetyEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;

        if (Card.Location == CardLocation.Hand)
        {
            ClientCard discard = GetHorusEngineDiscard(Card)
                ?? Bot.Hand.FirstOrDefault(c => c != Card);
            if (discard == null)
                return false;
            AI.SelectCard(discard);
            return true;
        }

        ClientCard target = Util.GetProblematicEnemyCard(0, true)
            ?? Util.GetBestEnemyMonster(true, true)
            ?? Enemy.GetSpells().FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool HapiEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;

        List<ClientCard> ownTargets = Bot.Graveyard.Concat(Bot.Banished)
            .Where(c => !HasActiveKingsSarcophagus() || !c.IsCode(HorusMonsterIds))
            .OrderByDescending(c => c.IsCode(
                CardId.HarpiesFeatherDuster,
                CardId.HeavyStorm,
                CardId.Raigeki,
                CardId.MonsterReborn,
                CardId.Invocation,
                CardId.AleisterTheInvoker))
            .ThenByDescending(c => c.Attack)
            .Take(2)
            .ToList();
        if (ownTargets.Count == 2)
        {
            AI.SelectCard(ownTargets);
            AI.SelectOption(0);
            return true;
        }

        List<ClientCard> enemyTargets = Enemy.Graveyard.Concat(Enemy.Banished)
            .OrderByDescending(c => c.IsMonsterDangerous() || c.IsMonsterInvincible())
            .ThenByDescending(c => c.Attack)
            .Take(2 - ownTargets.Count)
            .ToList();
        if (ownTargets.Count + enemyTargets.Count < 2)
            return false;

        AI.SelectCard(ownTargets.Concat(enemyTargets).ToList());
        AI.SelectOption(1);
        return true;
    }
}
