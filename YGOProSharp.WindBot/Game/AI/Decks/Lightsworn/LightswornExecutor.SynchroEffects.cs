namespace WindBot.Game.AI.Decks;

public partial class LightswornExecutor
{
    private bool MichaelEffect()
    {
        if (Card.Location == CardLocation.Grave) return RecycleLightsworn();
        if (Card.Location != CardLocation.MonsterZone) return false;
        if (ActivateDescription == Util.GetStringId(CardId.Michael, 2)) return true;
        if (ActivateDescription != Util.GetStringId(CardId.Michael, 0) || Bot.LifePoints <= 1000 ||
            DefaultCheckWhetherCardIsNegated(Card)) return false;

        var target = GetEnemyTargetPriority(Enemy.GetMonsters().Concat(Enemy.GetSpells())).FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool RecycleLightsworn()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        var targets = Bot.GetGraveyardMonsters()
            .Where(card => IsLightsworn(card) && card != Card)
            .OrderByDescending(card => Bot.Graveyard.Count(other => other.IsCode(card.Id)) > 1)
            .ThenBy(GetMaterialPriority).ToList();
        if (targets.Count == 0 || (Bot.Deck.Count > 10 && Bot.LifePoints > 3000 && targets.Count <= 4))
            return false;
        AI.SelectCard(targets.Take(Bot.Deck.Count <= 10 ? 3 : 1).ToList());
        return true;
    }

    private bool NaturiaBeastEffect()
    {
        return Duel.LastChainPlayer == 1 &&
            ShouldMillCards() &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool PSYFramelordZetaEffect()
    {
        if (Card.Location != CardLocation.MonsterZone || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        ClientCard target = GetEnemyTargetPriority(SpecialSummonedAttackers()).FirstOrDefault();
        if (target == null)
            return false;
        if (Duel.Player == 0 &&
            Duel.Phase != DuelPhase.Main2 &&
            !DefaultOnBecomeTarget() &&
            target.GetDefensePower() < Card.Attack &&
            !target.Equals(Util.GetProblematicEnemyMonster()))
        {
            return false;
        }

        AI.SelectCard(target);
        return true;
    }

    private bool TrishulaEffect()
    {
        return !DefaultCheckWhetherCardIsNegated(Card);
    }
}
