namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool SoulExchangeActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate() ||
            Enemy.GetMonsterCount() == 0)
            return false;

        bool enablesRaiza =
            Bot.GetMonsterCount() == 0 &&
            Bot.HasInHand(CardId.RaizaTheStormMonarch);
        bool enablesLightAndDarknessDragon =
            Bot.GetMonsterCount() == 1 &&
            Bot.HasInHand(CardId.LightAndDarknessDragon);
        if (!enablesRaiza && !enablesLightAndDarknessDragon)
            return false;

        List<ClientCard> targets = Enemy.GetMonsters()
            .OrderByDescending(card =>
                enablesRaiza &&
                card.HasType(CardType.Token))
            .ThenByDescending(card => card.IsMonsterDangerous())
            .ThenByDescending(card => card.IsMonsterInvincible())
            .ThenByDescending(card => card.IsFaceup())
            .ThenByDescending(card => card.GetDefensePower())
            .ToList();
        AI.SelectCard(targets);
        _soulExchangeTurn = Duel.Turn;
        return true;
    }

    private bool BrainControlActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate() ||
            Bot.LifePoints <= 800)
            return false;

        List<ClientCard> targets = Enemy.GetMonsters()
            .Where(card => card.IsFaceup() &&
                (!UseNerfedCardEffects ||
                !card.IsExtraCard() &&
                !card.HasType(
                    CardType.Ritual |
                    CardType.SpSummon |
                    CardType.Token)) &&
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeSpellTrapTarget())
            .OrderByDescending(card => card.IsMonsterDangerous())
            .ThenByDescending(card => card.GetDefensePower())
            .ToList();
        if (targets.Count == 0)
            return false;

        ClientCard target = targets.First();
        List<ClientCard> projectedTributes = Bot.GetMonsters()
            .Concat(new[] { target })
            .OrderBy(card => card.Attack)
            .ToList();
        bool raizaHasTargetAfterControl =
            Enemy.GetMonsters().Any(card =>
                card != target &&
                !card.HasType(CardType.Token) &&
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeMonsterTarget()) ||
            Enemy.GetSpells().Any(card =>
                !card.IsShouldNotBeTarget() &&
                !card.IsShouldNotBeMonsterTarget());
        bool enablesRaiza =
            Bot.GetMonsterCount() == 0 &&
            Bot.HasInHand(CardId.RaizaTheStormMonarch) &&
            raizaHasTargetAfterControl &&
            ShouldSummonRaizaTheStormMonarch(
                projectedTributes.Take(1).ToList());
        bool enablesLightAndDarknessDragon =
            Bot.GetMonsterCount() == 1 &&
            Bot.HasInHand(CardId.LightAndDarknessDragon) &&
            ShouldSummonLightAndDarknessDragon(
                projectedTributes.Take(2).ToList());
        if (Duel.Phase == DuelPhase.Main2 &&
            !enablesRaiza &&
            !enablesLightAndDarknessDragon)
            return false;

        int currentAttack = Bot.GetMonsters()
            .Where(card => card.IsFaceup() && card.IsAttack())
            .Sum(card => card.Attack);
        bool clearsForLethal =
            Enemy.GetMonsterCount() == 1 &&
            currentAttack + target.Attack >= Enemy.LifePoints;
        bool worthwhile =
            enablesRaiza ||
            enablesLightAndDarknessDragon ||
            clearsForLethal ||
            target.IsMonsterDangerous() ||
            target.GetDefensePower() >= 2100;
        if (!worthwhile)
            return false;

        AI.SelectCard(targets);
        return true;
    }
}
