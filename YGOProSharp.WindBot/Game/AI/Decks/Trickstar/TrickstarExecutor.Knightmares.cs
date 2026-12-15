namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Phoneix_ss()
    {
        ClientCard m = Util.GetProblematicEnemySpell();
        if (m == null)
        {
            if (Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 1900 && Duel.Phase == DuelPhase.Main1)
            {
                List<ClientCard> list = Bot.GetFaceupMonsters()
                    .Where(card => getLinkMarker(card.Id) == 1).ToList();
                list.Sort(CardContainer.CompareCardAttack);
                List<ClientCard> materials = Util.GetLinkMaterials(list, 2, 2, 2)
                    .FirstOrDefault(selected => selected.Select(card => card.Id).Distinct().Count() == selected.Count);
                if (materials != null && GetTotalATK(materials) <= 1900)
                {
                    AI.SelectMaterials(materials);
                    return true;
                }
            }
            return false;
        }
        if (Bot.Hand.Count == 0) return false;
        IList<ClientCard> targets = new List<ClientCard>();
        List<ClientCard> main_list = new List<ClientCard>(Bot.GetMonstersInMainZone());
        main_list.Sort(CardContainer.CompareCardAttack);
        foreach (ClientCard s_m in main_list)
        {
            if (s_m.IsFacedown()) continue;
            if ((!s_m.IsCode(CardId.Eater) || (s_m.IsCode(CardId.Eater) && s_m.IsDisabled())) && !targets.ContainsCardWithId(s_m.Id))
            {
                targets.Add(s_m);
            }
            ;
            if (targets.Count == 2) break;
        }
        if (targets.Count < 2)
        {
            foreach (ClientCard s_m in Bot.GetMonstersInExtraZone())
            {
                if (s_m.IsFacedown()) continue;
                if (!s_m.IsCode(CardId.Eater) && !targets.ContainsCardWithId(s_m.Id))
                {
                    targets.Add(s_m);
                }
                ;
                if (targets.Count == 2) break;
            }
        }
        if (targets.Count < 2) return false;
        AI.SelectMaterials(targets);
        return true;
    }

    public bool Phoneix_eff()
    {
        AI.SelectCard(Useless_List());
        ClientCard target = Util.GetProblematicEnemySpell();
        if (target != null)
        {
            AI.SelectNextCard(target);
        }
        else
        {
            List<ClientCard> spells = Util.ShuffleList(Enemy.GetSpells());
            foreach (ClientCard card in spells)
            {
                if ((card != stage_locked || card.HasPosition(CardPosition.FaceUp)) && !(card.IsShouldNotBeTarget() || card.IsShouldNotBeMonsterTarget())) AI.SelectNextCard(card);
            }
        }
        return true;
    }

    public bool Unicorn_ss()
    {
        ClientCard m = Util.GetProblematicEnemyCard();
        if (m == null)
        {
            if (Enemy.GetMonsterCount() == 0 && Enemy.LifePoints <= 2200 && Duel.Phase == DuelPhase.Main1)
            {
                List<ClientCard> _sort_list = Bot.GetFaceupMonsters()
                    .Where(card => getLinkMarker(card.Id) <= 2).ToList();
                _sort_list.Sort(CardContainer.CompareCardAttack);
                List<ClientCard> materials = Util.GetLinkMaterials(_sort_list, 3, 2, 3)
                    .FirstOrDefault(list => list.Select(card => card.Id).Distinct().Count() == list.Count);
                if (materials != null && GetTotalATK(materials) <= 2200)
                {
                    AI.SelectMaterials(materials);
                    return true;
                }
            }
            return false;
        }
        if (Bot.Hand.Count == 0) return false;
        List<ClientCard> sort_list = Bot.GetFaceupMonsters()
            .Where(card => getLinkMarker(card.Id) <= 2).ToList();
        sort_list.Sort(CardContainer.CompareCardAttack);
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(sort_list, 3, 2, 3,
            card => !card.IsCode(CardId.Eater) || m.IsMonsterHasPreventActivationEffectInBattle())
            .FirstOrDefault(list => list.Select(card => card.Id).Distinct().Count() == list.Count);
        if (selectedMaterials == null) return false;
        AI.SelectMaterials(selectedMaterials);
        return true;
    }

    public bool Unicorn_eff()
    {
        ClientCard m = Util.GetProblematicEnemyCard();
        if (m == null) return false;
        // avoid cards that cannot target.
        AI.SelectCard(Useless_List());
        IList<ClientCard> enemy_list = new List<ClientCard>();
        if (!m.IsShouldNotBeMonsterTarget() && !m.IsShouldNotBeTarget()) enemy_list.Add(m);
        foreach (ClientCard enemy in Enemy.GetMonstersInExtraZone())
        {
            if (enemy != null && !enemy_list.Contains(enemy) && !enemy.IsShouldNotBeMonsterTarget() && !enemy.IsShouldNotBeTarget()) enemy_list.Add(enemy);
        }
        foreach (ClientCard enemy in Enemy.GetMonstersInMainZone())
        {
            if (enemy != null && !enemy_list.Contains(enemy) && !enemy.IsShouldNotBeMonsterTarget() && !enemy.IsShouldNotBeTarget()) enemy_list.Add(enemy);
        }
        foreach (ClientCard enemy in Enemy.GetSpells())
        {
            if (enemy != null && !enemy_list.Contains(enemy) && !enemy.IsShouldNotBeMonsterTarget() && !enemy.IsShouldNotBeTarget()) enemy_list.Add(enemy);
        }
        if (enemy_list.Count > 0)
        {
            AI.SelectNextCard(enemy_list);
            return true;
        }
        else
        {
            return false;
        }
    }
}
