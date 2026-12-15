namespace WindBot.Game.AI.Decks;

internal partial class Rank8Executor
{
    private bool ShouldSummonArtemis()
    {
        if (!Bot.HasInHand(CardId.Invocation)
            || Bot.HasInMonstersZone(CardId.ArtemisTheMagistusMoonMaiden, faceUp: true))
            return false;

        bool hasAleisterOnField = Bot.GetMonsters().Any(c =>
            c.IsFaceup() && c.IsCode(CardId.AleisterTheInvoker));
        if (!hasAleisterOnField)
            return false;

        bool needsLightMaterial = !Bot.Graveyard.Concat(Enemy.Graveyard)
            .Any(c => c.HasAttribute(CardAttribute.Light));
        bool preparesMekkKnightColumn = HasMekkKnightSummonInHand()
            && GetMekkKnightSummonZones() == 0;
        return needsLightMaterial || preparesMekkKnightColumn;
    }

    private bool InvocationEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            AI.SelectCard(CardId.AleisterTheInvoker);
            return true;
        }

        if (ShouldDelayInvocation()) return false;
        var aleister = FindAleisterMaterial();
        var light = FindLightMaterial();
        if (aleister == null || light == null || aleister == light) return false;
        AI.SelectCard(CardId.InvokedMechaba);
        AI.SelectMaterials(new List<ClientCard> { aleister, light });
        AI.SelectPosition(CardPosition.FaceUpAttack);
        return true;
    }

    private bool ShouldDelayInvocation()
    {
        if (ShouldSummonArtemis()
            && (Duel.MainPhase.SpecialSummonableCards.Any(c => c.IsCode(CardId.ArtemisTheMagistusMoonMaiden))
                || Duel.MainPhase.SummonableCards.Any(c => c.IsCode(CardId.AleisterTheInvoker)))) return true;
        return Bot.HasInMonstersZone(CardId.ArtemisTheMagistusMoonMaiden, faceUp: true)
            && HasMekkKnightSummonInHand()
            && (GetMekkKnightSummonZones() != 0 || GetMekkKnightSetupSpellZones() != 0);
    }

    private ClientCard FindAleisterMaterial() =>
        Bot.Graveyard.FirstOrDefault(c => c.IsCode(CardId.AleisterTheInvoker))
        ?? Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsCode(CardId.AleisterTheInvoker))
        ?? Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.AleisterTheInvoker))
        ?? Enemy.Graveyard.FirstOrDefault(c => c.IsCode(CardId.AleisterTheInvoker));

    private ClientCard FindLightMaterial() =>
        Enemy.Graveyard.Where(c => c.HasAttribute(CardAttribute.Light)).MaxBy(c => c.Attack)
        ?? Bot.Graveyard.FirstOrDefault(c => c.HasAttribute(CardAttribute.Light))
        ?? Bot.MonsterZone.FirstOrDefault(c => c != null && c.IsCode(CardId.ArtemisTheMagistusMoonMaiden))
        ?? Bot.Hand.FirstOrDefault(c => c.HasAttribute(CardAttribute.Light))
        ?? Bot.MonsterZone.FirstOrDefault(c => c != null && c.HasAttribute(CardAttribute.Light));

    private bool InvokedMechabaEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Duel.LastChainPlayer != 1) return false;

        // 选择消息只会给出与被连锁效果同种类的手牌，按资源价值提供统一优先级即可。
        AI.SelectCard(
            CardId.Terraforming,
            CardId.WallsOfTheImperialTomb,
            CardId.MagicalMeltdown,
            CardId.TradeIn,
            CardId.NemesesCorridor,
            CardId.MekkKnightIndigoEclipse,
            CardId.HapiGuidanceOfHorus,
            CardId.DuamutefBlessingOfHorus,
            CardId.QebehsenuefProtectionOfHorus,
            CardId.MekkKnightPurpleNightfall,
            CardId.ImsetyGloryOfHorus,
            CardId.AleisterTheInvoker,
            CardId.Raigeki,
            CardId.HeavyStorm,
            CardId.HarpiesFeatherDuster,
            CardId.MonsterReborn,
            CardId.Invocation);
        return true;
    }

    private bool AleisterSummon()
    {
        // 若还未搜索召唤魔术，召唤阿莱斯特
        if (!_aleisterSearchedInvocation) return true;
        // 已经搜索过但还没使用召唤魔术，也可以召唤
        if (!Bot.HasInGraveyard(CardId.Invocation)
            && !Bot.HasInSpellZone(CardId.Invocation)
            && !Bot.HasInHand(CardId.Invocation))
            return false;
        return !Bot.HasInMonstersZone(CardId.InvokedMechaba);
    }

    private bool AleisterEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.Hand)
        {
            ClientCard fusion = Bot.BattlingMonster;
            ClientCard opponent = Enemy.BattlingMonster;
            if (fusion == null || !fusion.HasType(CardType.Fusion))
                return false;

            bool changesBattle = opponent != null
                && fusion.GetDefensePower() <= opponent.GetDefensePower()
                && fusion.GetDefensePower() + 1000 > opponent.GetDefensePower();
            bool enablesLethal = opponent == null
                && fusion.IsAttack()
                && fusion.Attack < Enemy.LifePoints
                && fusion.Attack + 1000 >= Enemy.LifePoints;
            if (!changesBattle && !enablesLethal)
                return false;

            AI.SelectCard(fusion);
            return true;
        }

        if (!_aleisterSearchedInvocation)
        {
            AI.SelectCard(CardId.Invocation);
            _aleisterSearchedInvocation = true;
            return true;
        }
        return false;
    }

    private bool ArtemisSummon()
    {
        if (!ShouldSummonArtemis())
            return false;

        AI.SelectMaterials(new[] { CardId.AleisterTheInvoker });
        return true;
    }
}
