namespace WindBot.Game.AI.Decks;

public partial class TimeThiefExecutor
{
    private IList<ClientCard> SelectRedoerReturn(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        ClientCard target = Util.GetProblematicEnemyCard();
        if (target == null || !cards.Contains(target))
        {
            target = cards
                .OrderByDescending(card => card.IsMonster() ? card.GetDefensePower() : 0)
                .FirstOrDefault();
        }
        return SelectOneCard(target, cards, min, max);
    }

    private IList<ClientCard> SelectRedoerMaterials(ClientCard redoer, CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> selected = new List<ClientCard>();
        ClientCard trap = cards.FirstOrDefault(card => card.IsTrap());
        ClientCard spell = cards.FirstOrDefault(card => card.IsSpell());
        ClientCard monster = cards.FirstOrDefault(card => card.IsMonster());
        bool needsProtection = ShouldUseRedoerMonsterMaterial(redoer);
        if (trap != null)
            selected.Add(trap);
        if (spell != null)
            selected.Add(spell);
        if (monster != null && needsProtection)
            selected.Add(monster);
        return Util.CheckSelectCount(selected, cards, min, max);
    }

    private bool ShouldUseRedoerMonsterMaterial(ClientCard redoer)
    {
        if (redoer == null)
            return false;

        if (DefaultOnBecomeTarget(redoer) ||
            Duel.Player == 0 && Duel.Phase == DuelPhase.Main2)
        {
            return true;
        }

        ClientCard opponent = Enemy.BattlingMonster;
        if (Bot.BattlingMonster != redoer || opponent == null)
            return false;

        bool willBeDestroyed = Duel.Player == 0
            ? opponent.IsAttack() && opponent.Attack >= redoer.Attack
            : redoer.IsAttack()
                ? opponent.Attack >= redoer.Attack
                : opponent.Attack > redoer.Defense;
        if (!willBeDestroyed)
            return false;

        return Bot.GetMonsters().Any(card => card != redoer) ||
            Bot.LifePoints > opponent.Attack;
    }

    private bool RedoerEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;

        if (Duel.Phase == DuelPhase.Standby &&
            (ActivateDescription == -1 ||
             ActivateDescription == Util.GetStringId(XYZs.TimeThiefRedoer, 0)))
        {
            return true;
        }

        List<NamedCard> materials = Card.Overlays
            .Select(CardDatabase.Get)
            .Where(material => material != null)
            .ToList();
        bool hasMonsterMaterial = materials.Any(material => material.HasType(CardType.Monster));
        bool hasSpellMaterial = materials.Any(material => material.HasType(CardType.Spell));
        bool hasTrapMaterial = materials.Any(material => material.HasType(CardType.Trap));

        if (hasMonsterMaterial && ShouldUseRedoerMonsterMaterial(Card))
            return true;

        if (hasTrapMaterial && Util.GetProblematicEnemyCard() != null)
            return true;

        if (hasSpellMaterial && Duel.Player == 0 &&
            (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2))
            return true;

        return Duel.Player == 1 && Duel.Phase == DuelPhase.End &&
            (hasSpellMaterial || hasTrapMaterial);
    }
}
