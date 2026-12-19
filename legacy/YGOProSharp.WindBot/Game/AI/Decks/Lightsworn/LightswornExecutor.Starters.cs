namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private bool GoblindberghSummon() => HasGoblindberghTarget();

    private bool HasGoblindberghTarget() =>
        Bot.Hand.Any(card => card != null && card != Card && card.IsMonster() && card.Level <= 4);

    private bool GoblindberghEffect()
    {
        AI.SelectCard(
            CardId.PerformageTrickClown,
            CardId.Wulf,
            CardId.Felis,
            CardId.ThousandBlades,
            CardId.Raiden,
            CardId.Lyla,
            CardId.Garoth,
            CardId.Honest,
            CardId.Lumina,
            CardId.Minerva,
            CardId.Ryko,
            CardId.GlowUpBulb);
        return true;
    }

    private bool LuminaSummon() => HasDantePartner() ||
        (Bot.Hand.Any(card => card != null && card != Card) && HasLuminaReviveTarget());

    private bool HasDantePartner() =>
        Bot.HasInExtra(CardId.DanteTravelerOfTheBurningAbyss) && Bot.GetFaceupMonsters().Any(card => card.Level == 3);

    private bool LuminaEffect()
    {
        if (ActivateDescription != Util.GetStringId(CardId.Lumina, 0))
            return true;
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        List<ClientCard> discards = GetDiscardPriority(false);
        if (discards.Count == 0) return false;
        List<int> revivePriority = new();
        if (Enemy.GetSpellCount() > 0)
            revivePriority.Add(CardId.Lyla);
        if (Enemy.GetMonsterCount() > 0)
            revivePriority.Add(CardId.Felis);
        revivePriority.Add(CardId.Raiden);
        revivePriority.Add(CardId.Felis);
        revivePriority.Add(CardId.Lyla);
        revivePriority.Add(CardId.Garoth);
        revivePriority.Add(CardId.Wulf);
        revivePriority.Add(CardId.Lumina);
        revivePriority.Add(CardId.Minerva);
        revivePriority.Add(CardId.Ryko);

        AI.SelectCard(discards);
        AI.SelectNextCard(revivePriority);
        return true;
    }

    private bool LylaSummonFirst()
    {
        return Enemy.GetSpellCount() > 0;
    }

    private bool LylaEffect()
    {
        if (ActivateDescription != Util.GetStringId(CardId.Lyla, 0))
            return true;
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        ClientCard target = GetEnemyTargetPriority(Enemy.GetSpells()).FirstOrDefault();
        if (target == null)
            return false;

        AI.SelectCard(target);
        return true;
    }

    private bool RaidenSummon()
    {
        return Bot.Deck.Count >= 2;
    }

    private bool RaidenEffect()
    {
        if (ActivateDescription != Util.GetStringId(CardId.Raiden, 0))
            return true;
        return ShouldMillCards() && !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool MinervaSummon()
    {
        if (HasDantePartner() || CanSearchJudgmentDragon()) return true;
        var partners = Bot.GetFaceupMonsters()
            .Where(card => card.Level == 4 && !card.HasType(CardType.Tuner)).ToList();
        if (partners.Count == 0) return false;
        if (Bot.HasInExtra(CardId.PSYFramelordZeta) && SpecialSummonedAttackers().Any()) return true;
        return Bot.HasInExtra(CardId.Michael) && Bot.LifePoints > 1000 && Enemy.GetFieldCount() > 0
            && partners.Any(card => card.HasAttribute(CardAttribute.Light));
    }

    private bool CanSearchJudgmentDragon() =>
        Bot.GetGraveyardMonsters().Where(IsLightsworn)
            .Select(card => card.Alias > 0 ? card.Alias : card.Id)
            .Where(id => id != 0).Distinct().Count() >= 8;

    private bool MinervaEffect()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.Minerva, 0))
            AI.SelectCard(CardId.JudgmentDragon);
        return true;
    }
}
