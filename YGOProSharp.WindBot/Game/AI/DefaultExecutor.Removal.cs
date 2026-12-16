namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    /// <summary>
    /// Destroy face-down cards first, in our turn.
    /// </summary>
    protected bool DefaultMysticalSpaceTyphoon()
    {
        if (Duel.CurrentChain.Any(card => card.IsCode(_CardId.MysticalSpaceTyphoon)))
        {
            return false;
        }

        var selected = RemovalPolicy.SpellTarget(Enemy, allowFacedown: Duel.Player == 0);
        if (selected == null)
            return false;
        AI.SelectCard(selected);
        return true;
    }

    /// <summary>
    /// Destroy face-down cards first, in our turn.
    /// </summary>
    protected bool DefaultCosmicCyclone()
    {
        foreach (ClientCard card in Duel.CurrentChain)
            if (card.IsCode(_CardId.CosmicCyclone))
                return false;
        return (Bot.LifePoints > 1000) && DefaultMysticalSpaceTyphoon();
    }

    /// <summary>
    /// Activate if avail.
    /// </summary>
    protected bool DefaultGalaxyCyclone()
    {
        var selected = Card.Location == CardLocation.Grave
            ? RemovalPolicy.SpellTarget(Enemy, allowFacedown: false)
            : Enemy.SpellZone.FirstOrDefault(card => card?.IsFacedown() == true);
        if (selected == null)
            return false;

        AI.SelectCard(selected);
        return true;
    }

    /// <summary>
    /// Set the highest ATK level 4+ effect enemy monster.
    /// </summary>
    protected bool DefaultBookOfMoon()
    {
        if (Util.IsAllEnemyBetter(true))
        {
            ClientCard monster = Enemy.GetMonsters()
                .Where(card => !IsCardAlreadyHandledInCurrentChain(card))
                .GetHighestAttackMonster(true);
            if (monster != null && monster.HasType(CardType.Effect) && !monster.HasType(CardType.Link) && (monster.HasType(CardType.Xyz) || monster.Level > 4))
            {
                AI.SelectCard(monster);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Return problematic monster, and if this card become target, return any enemy monster.
    /// </summary>
    protected bool DefaultCompulsoryEvacuationDevice()
    {
        ClientCard target = Util.GetProblematicEnemyMonster(0, true);
        if (target != null && !IsCardAlreadyHandledInCurrentChain(target))
        {
            AI.SelectCard(target);
            return true;
        }
        if (Util.IsChainTarget(Card))
        {
            ClientCard monster = Util.GetBestEnemyMonster(false, true);
            if (monster != null && !IsCardAlreadyHandledInCurrentChain(monster))
            {
                AI.SelectCard(monster);
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Revive the best monster when we don't have better one in field.
    /// </summary>
    protected bool DefaultCallOfTheHaunted()
    {
        if (!Util.IsAllEnemyBetter(true))
            return false;
        ClientCard selected = Bot.Graveyard.GetMatchingCards(card => card.IsCanRevive()).OrderByDescending(card => card.Attack).FirstOrDefault();
        AI.SelectCard(selected);
        return true;
    }

    /// <summary>
    /// Default Scapegoat effect
    /// </summary>
    protected bool DefaultScapegoat()
    {
        if (DefaultSpellWillBeNegated()) return false;
        if (Duel.Player == 0) return false;
        if (Duel.Phase == DuelPhase.End) return true;
        if (DefaultOnBecomeTarget()) return true;
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            if (Enemy.HasInMonstersZone(new[]
            {
                _CardId.UltimateConductorTytanno,
                _CardId.InvokedPurgatrio,
                _CardId.ChaosAncientGearGiant,
                _CardId.UltimateAncientGearGolem,
                _CardId.RedDragonArchfiend
            }, true)) return false;
            if (Util.GetTotalAttackingMonsterAttack(1) >= Bot.LifePoints) return true;
        }
        return false;
    }
}
