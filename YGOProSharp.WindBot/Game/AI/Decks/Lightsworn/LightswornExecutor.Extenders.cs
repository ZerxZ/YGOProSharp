namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private bool Level4ExtenderSummon()
    {
        return Bot.GetMonsters().Any(card => card.IsFaceup() && card.Level == 4);
    }

    private bool ThousandBladesEffect()
    {
        return Card.Location == CardLocation.Grave &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool RykoSet()
    {
        return Enemy.GetFieldCount() > 0 || Bot.GetMonsterCount() == 0;
    }

    private bool GarothEffect()
    {
        return ShouldMillCards();
    }

    private bool FelisSpecialSummonEffect()
    {
        return Card.Location == CardLocation.Grave ||
            ActivateDescription == Util.GetStringId(CardId.Felis, 0);
    }

    private bool FelisDestroyEffect()
    {
        if (Card.Location != CardLocation.MonsterZone ||
            ActivateDescription != Util.GetStringId(CardId.Felis, 1) ||
            !ShouldMillCards() ||
            DefaultCheckWhetherCardIsNegated(Card))
        {
            return false;
        }

        ClientCard target = GetEnemyTargetPriority(Enemy.GetMonsters()).FirstOrDefault();
        if (target == null)
            return false;
        if (Util.GetProblematicEnemyMonster() == null &&
            target.GetDefensePower() < 1800 &&
            Enemy.GetMonsterCount() < 2)
        {
            return false;
        }

        AI.SelectCard(target);
        return true;
    }

    private bool PerformageTrickClownEffect()
    {
        if (_clownUsed || Bot.LifePoints <= 1000 || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        AI.SelectCard(CardId.PerformageTrickClown);
        AI.SelectPosition(CardPosition.FaceUpDefence);
        _clownUsed = true;
        return true;
    }

    private bool GlowUpBulbEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        List<ClientCard> level4NonTuners = Bot.GetMonsters()
            .Where(card =>
                card.IsFaceup() &&
                card.Level == 4 &&
                !card.HasType(CardType.Tuner) &&
                !card.IsMonsterNotBeSynchroMaterial())
            .ToList();
        bool canMakeNaturiaBeast =
            Bot.HasInExtra(CardId.NaturiaBeast) &&
            // 鳞茎先送墓 1 张，之后自然兽仍需 2 张卡支付无效费用。
            Bot.Deck.Count >= 3 &&
            level4NonTuners.Any(card =>
                card.HasAttribute(CardAttribute.Earth));
        return canMakeNaturiaBeast || (Bot.HasInExtra(CardId.TrishulaDragonOfTheIceBarrier)
            && HasTrishulaTargets() && level4NonTuners.Count >= 2);
    }
}
