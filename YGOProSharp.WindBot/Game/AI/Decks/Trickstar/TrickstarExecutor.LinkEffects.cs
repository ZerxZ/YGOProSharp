namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Snake_ss()
    {
        IList<ClientCard> targets = new List<ClientCard>();
        // exzone fo first
        foreach (ClientCard e_m in Bot.GetMonstersInExtraZone())
        {
            if (e_m.Attack < 1900 && !targets.ContainsCardWithId(e_m.Id) && e_m.IsFaceup())
            {
                targets.Add(e_m);
            }
        }
        List<ClientCard> sort_main_list = new List<ClientCard>(Bot.GetMonstersInMainZone());
        sort_main_list.Sort(CardContainer.CompareCardAttack);
        foreach (ClientCard m in sort_main_list)
        {
            if (m.Attack < 1900 && !targets.ContainsCardWithId(m.Id) && m.IsFaceup())
            {
                targets.Add(m);
            }
            if (targets.Count >= 4)
            {
                if (Enemy.LifePoints <= GetTotalATK(targets) && Enemy.GetMonsterCount() == 0) return false;
                AI.SelectMaterials(targets);
                AI.SelectYesNo(true);
                snake_four_s = true;
                return true;
            }
        }
        return false;
    }

    public bool Snake_eff()
    {
        if (snake_four_s)
        {
            snake_four_s = false;
            AI.SelectCard(Useless_List());
            return true;
        }
        //if (ActivateDescription == Util.GetStringId(CardId.Snake, 2)) return true;
        if (ActivateDescription == Util.GetStringId(CardId.Snake, 1))
        {
            foreach (ClientCard hand in Bot.Hand)
            {
                if (hand.IsCode(CardId.Red, CardId.Pink))
                {
                    AI.SelectCard(hand);
                    return true;
                }
                if (hand.IsCode(CardId.Urara, CardId.Ghost))
                {
                    if (Tuner_ss())
                    {
                        AI.SelectCard(hand);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    public bool Missus_ss()
    {
        List<ClientCard> candidates = Bot.GetFaceupMonsters();
        List<ClientCard> material_list = Util.GetLinkMaterials(candidates, 2, 2, 2,
            monster => monster.HasAttribute(CardAttribute.Earth) && getLinkMarker(monster.Id) == 1).FirstOrDefault();
        if (material_list == null) return false;
        if (Enemy.GetMonsterCount() == 0 || Util.GetProblematicEnemyMonster(2000) == null)
        {
            AI.SelectMaterials(material_list);
            return true;
        }
        else if (Util.GetProblematicEnemyMonster(2000) != null && Bot.HasInExtra(CardId.Borrel) && !Bot.HasInMonstersZone(CardId.Missus))
        {
            AI.SelectMaterials(material_list);
            return true;
        }
        return false;
    }

    public bool Missus_eff()
    {
        AI.SelectCard(CardId.MG, CardId.Missus, CardId.Snake);
        return true;
    }

    public bool Borrel_ss()
    {
        if (Util.GetProblematicEnemyMonster(2000) == null) Logger.DebugWriteLine("***borrel:null");
        else Logger.DebugWriteLine("***borrel:" + (Util.GetProblematicEnemyMonster(2000).Name ?? "unknown"));
        if (Util.GetProblematicEnemyMonster(2000) != null || (Enemy.GetMonsterCount() == 0 && Duel.Phase == DuelPhase.Main1 && Enemy.LifePoints <= 3000))
        {
            List<ClientCard> candidates = [];
            foreach (ClientCard e_m in Bot.GetMonstersInExtraZone())
            {
                if (e_m.IsFaceup() && getLinkMarker(e_m.Id) < 3)
                    candidates.Add(e_m);
            }
            List<ClientCard> sort_list = new List<ClientCard>(Bot.GetMonstersInMainZone());
            sort_list.Sort(CardContainer.CompareCardAttack);

            foreach (ClientCard m in sort_list)
            {
                if (m.IsFaceup() && getLinkMarker(m.Id) < 3 && !m.IsCode(CardId.Sheep + 1, CardId.Eater))
                    candidates.Add(m);
            }
            List<ClientCard> materials = Util.GetLinkMaterials(candidates, 4, 3, 4,
                card => card.HasType(CardType.Effect)).FirstOrDefault();
            if (materials != null)
            {
                if (Enemy.GetMonsterCount() == 0 && Duel.Phase == DuelPhase.Main1 && Enemy.LifePoints <= 3000)
                {
                    if (GetTotalATK(materials) >= 3000) return false;
                }
                AI.SelectMaterials(materials);
                return true;
            }
        }
        return false;
    }

    public bool Borrel_eff()
    {
        if (ActivateDescription == -1)
        {
            ClientCard enemy_monster = Enemy.BattlingMonster;
            if (enemy_monster != null && enemy_monster.HasPosition(CardPosition.Attack))
            {
                return (Card.Attack - enemy_monster.Attack < Enemy.LifePoints);
            }
            return true;
        }
        ;
        ClientCard BestEnemy = Util.GetBestEnemyMonster(true);
        ClientCard WorstBot = Bot.GetMonsters().GetLowestAttackMonster();
        if (BestEnemy == null || BestEnemy.HasPosition(CardPosition.FaceDown)) return false;
        if (WorstBot == null || WorstBot.HasPosition(CardPosition.FaceDown)) return false;
        if (BestEnemy.Attack >= WorstBot.RealPower)
        {
            AI.SelectCard(BestEnemy);
            return true;
        }
        return false;
    }
}
