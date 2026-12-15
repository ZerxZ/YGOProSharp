namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public ClientCard GetFloodgate_Alter(bool canBeTarget = false, bool is_bounce = true)
    {
        foreach (ClientCard card in Enemy.GetSpells())
        {
            if (card != null && card.IsFloodgate() && card.IsFaceup() &&
                !card.IsCode(CardId.Anti_Spell, CardId.ImperialOrder)
                && (!is_bounce || card.IsTrap())
                && (!canBeTarget || !card.IsShouldNotBeTarget()))
                return card;
        }
        return null;
    }

    public ClientCard GetProblematicEnemyCard_Alter(bool canBeTarget = false, bool is_bounce = true)
    {
        ClientCard card = Enemy.MonsterZone.GetFloodgate(canBeTarget);
        if (card != null)
            return card;

        card = GetFloodgate_Alter(canBeTarget, is_bounce);
        if (card != null)
            return card;

        card = Enemy.MonsterZone.GetDangerousMonster(canBeTarget);
        if (card != null
            && (Duel.Player == 0 || (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)))
            return card;

        card = Enemy.MonsterZone.GetInvincibleMonster(canBeTarget);
        if (card != null)
            return card;
        List<ClientCard> enemy_monsters = Enemy.GetMonsters();
        enemy_monsters.Sort(CardContainer.CompareCardAttack);
        enemy_monsters.Reverse();
        foreach (ClientCard target in enemy_monsters)
        {
            if (target.HasType(CardType.Fusion) || target.HasType(CardType.Ritual) || target.HasType(CardType.Synchro) || target.HasType(CardType.Xyz) || (target.HasType(CardType.Link) && target.LinkCount >= 2))
            {
                if (target.IsCode(CardId.Kagari, CardId.Shizuku)) continue;
                if (!canBeTarget || !(target.IsShouldNotBeTarget() || target.IsShouldNotBeMonsterTarget())) return target;
            }
        }

        return null;
    }

    public ClientCard GetBestEnemyCard_random()
    {
        // monsters
        ClientCard card = Util.GetProblematicEnemyMonster(0, true);
        if (card != null)
            return card;
        if (Util.GetOneEnemyBetterThanMyBest() != null)
        {
            card = Enemy.MonsterZone.GetHighestAttackMonster(true);
            if (card != null)
                return card;
        }

        // spells
        List<ClientCard> enemy_spells = Enemy.GetSpells();
        Util.ShuffleListInPlace(enemy_spells);
        foreach (ClientCard sp in enemy_spells)
        {
            if (sp.IsFaceup() && !sp.IsDisabled()) return sp;
        }
        if (enemy_spells.Count > 0) return enemy_spells[0];

        List<ClientCard> monsters = Enemy.GetMonsters();
        if (monsters.Count > 0)
        {
            Util.ShuffleListInPlace(monsters);
            return monsters[0];
        }

        return null;
    }

    public bool bot_can_s_Meluseek()
    {
        if (Duel.Player != 0) return false;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card.IsCode(CardId.Meluseek) && !card.IsDisabled() && !card.Attacked) return true;
        }
        if (Bot.HasInMonstersZone(CardId.Meluseek)) return true;
        if (Bot.HasInMonstersZone(CardId.Marionetter) && !Marionetter_reborn && Bot.HasInGraveyard(CardId.Meluseek)) return true;
        if (!summoned
            && (Bot.HasInHand(CardId.Meluseek)
            || (Bot.HasInHand(CardId.Marionetter) && Bot.HasInGraveyard(CardId.Meluseek)))
            ) return true;
        return false;
    }
}
