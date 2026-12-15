namespace WindBot.Game.AI.Decks;

internal partial class Monarch506Executor
{
    private bool ElementalHEROStratosSummon()
    {
        return !OwnLightAndDarknessDragonCanNegate();
    }

    private bool ElementalHEROStratosActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate())
            return false;

        List<int> searchPriority = [];
        bool maliciousInGrave =
            Bot.HasInGraveyard(CardId.DestinyHEROMalicious);
        int maliciousInDeck =
            Bot.GetCardCountInDeck(CardId.DestinyHEROMalicious);
        bool preserveLastMalicious =
            maliciousInDeck == 1 &&
            !Bot.HasInBanished(CardId.DestinyHEROMalicious);
        bool hasDestinyDraw =
            Bot.HasInHandOrInSpellZone(CardId.DestinyDraw);
        bool hasPhoenixWingWindBlast =
            Bot.HasInHandOrInSpellZone(CardId.PhoenixWingWindBlast);

        if (preserveLastMalicious)
        {
            if (Bot.HasInDeck(CardId.DestinyHERODiskCommander))
                searchPriority.Add(CardId.DestinyHERODiskCommander);
            if (Bot.HasInDeck(CardId.DestinyHEROFearMonger))
                searchPriority.Add(CardId.DestinyHEROFearMonger);
            if (searchPriority.Count == 0 && !hasDestinyDraw)
                return false;
        }

        if (hasDestinyDraw &&
            !maliciousInGrave &&
            maliciousInDeck > 0 &&
            (!preserveLastMalicious || searchPriority.Count == 0))
            searchPriority.Add(CardId.DestinyHEROMalicious);
        if (DiskCommanderEffectAvailable &&
            Bot.HasInGraveyard(CardId.DestinyHERODiskCommander) &&
            Bot.HasInDeck(CardId.DestinyHEROFearMonger))
            searchPriority.Add(CardId.DestinyHEROFearMonger);
        if (hasDestinyDraw &&
            Bot.HasInDeck(CardId.DestinyHERODiskCommander))
            searchPriority.Add(CardId.DestinyHERODiskCommander);
        if (!hasDestinyDraw &&
            !hasPhoenixWingWindBlast &&
            DiskCommanderEffectAvailable &&
            Bot.HasInDeck(CardId.DestinyHERODiskCommander))
        {
            searchPriority.Add(CardId.DestinyHERODiskCommander);
        }
        if (!maliciousInGrave &&
            maliciousInDeck > 0 &&
            !preserveLastMalicious)
            searchPriority.Add(CardId.DestinyHEROMalicious);
        if (Bot.HasInDeck(CardId.DestinyHEROFearMonger))
            searchPriority.Add(CardId.DestinyHEROFearMonger);

        if (TryStratosRemoval(searchPriority.Count == 0)) return true;

        if (searchPriority.Count == 0)
            return false;

        AI.SelectOption(1);
        AI.SelectCard(searchPriority);
        return true;
    }

    private bool TryStratosRemoval(bool noSearch)
    {
        int otherHeroCount = Bot.GetMonsters().Count(card =>
            !card.Equals(Card) &&
            card.IsFaceup() &&
            card.HasSetcode(HeroSetcode));
        List<ClientCard> enemySpells = Enemy.GetSpells();
        ClientCard floodgate = Enemy.SpellZone.GetFloodgate();
        if (otherHeroCount > 0 &&
            enemySpells.Count > 0 &&
            (noSearch ||
            floodgate != null ||
            enemySpells.Count >= 2))
        {
            AI.SelectOption(0);
            List<ClientCard> targets = [];
            if (floodgate != null)
                targets.Add(floodgate);
            targets.AddRange(enemySpells
                .Where(card => card.IsFacedown() && !targets.Contains(card)));
            targets.AddRange(enemySpells
                .Where(card => !targets.Contains(card)));
            AI.SelectCard(targets);
            return true;
        }
        return false;
    }

    private bool DestinyHEROMaliciousActivate()
    {
        if (OwnLightAndDarknessDragonCanNegate() ||
            _normalSummoned)
            return false;

        // 按魔性人已经特殊召唤后的场面判断，避免拉出后又放弃上级召唤。
        List<ClientCard> projectedTributes = Bot.GetMonsters()
            .Concat(new[] { Card })
            .OrderBy(card => card.Attack)
            .ToList();

        if (Bot.HasInHand(CardId.LightAndDarknessDragon) &&
            ShouldSummonLightAndDarknessDragon(
                projectedTributes.Take(2).ToList()))
            return true;

        if (Bot.HasInHand(CardId.RaizaTheStormMonarch) &&
            ShouldSummonRaizaTheStormMonarch(
                projectedTributes.Take(1).ToList()))
            return true;

        return false;
    }

    private bool DestinyHERODiskCommanderActivate()
    {
        // 原版是必发效果；削弱版才可以为了避开光暗龙无效而不发动。
        if (UseNerfedCardEffects && OwnLightAndDarknessDragonCanNegate())
            return false;

        if (UseNerfedCardEffects)
            _diskCommanderEffectUsed = true;
        return true;
    }
}
