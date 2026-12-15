namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public int getLinkMarker(int id)
    {
        if (id == CardId.Borrel || id == CardId.Snake) return 4;
        else if (id == CardId.Abyss || id == CardId.Beelze || id == CardId.Exterio || id == CardId.Ultimate || id == CardId.Cardian) return 5;
        else if (id == CardId.Unicorn) return 3;
        else if (id == CardId.Crystal || id == CardId.Phoneix || id == CardId.SafeDra || id == CardId.Missus) return 2;
        return 1;
    }

    public bool Linkuri_ss()
    {
        foreach (ClientCard c in Bot.GetMonsters())
        {
            if (!c.IsCode(CardId.Eater, CardId.Linkuri, CardId.Linkspi) && c.Level == 1)
            {
                AI.SelectCard(c);
                return true;
            }
        }
        return false;
    }

    public bool Linkuri_eff()
    {
        if (Duel.LastChainPlayer == 0 && Util.GetLastChainCard().IsCode(CardId.Linkuri)) return false;
        AI.SelectCard(CardId.Tuner, CardId.BF + 1);
        return true;
    }

    public bool Safedragon_ss()
    {
        if (Util.IsTurn1OrMain2()) return false;
        ClientCard m = Util.GetProblematicEnemyMonster();
        foreach (ClientCard ex_m in Bot.GetMonstersInExtraZone())
        {
            if (getLinkMarker(ex_m.Id) >= 4) return false;
        }
        if ((m == null || m.HasPosition(CardPosition.FaceDown)) && Enemy.LifePoints <= 1100)
        {
            if (Enemy.GetMonsterCount() == 0 && Duel.Phase < DuelPhase.Battle)
            {
                List<ClientCard> candidates = Bot.GetFaceupMonsters()
                    .Where(card => getLinkMarker(card.Id) <= 2).ToList();
                List<ClientCard> list = Util.GetLinkMaterials(candidates, 2, 2, 2).FirstOrDefault();
                if (list != null && GetTotalATK(list) <= 1100)
                {
                    AI.SelectMaterials(list);
                    return true;
                }
                return false;
            }
        }
        ClientCard ex_1 = Bot.MonsterZone[5];
        ClientCard ex_2 = Bot.MonsterZone[6];
        ClientCard ex = null;
        if (ex_1 != null && ex_1.Controller == 0) ex = ex_1;
        if (ex_2 != null && ex_2.Controller == 0) ex = ex_2;
        if (ex == null) return false;
        if (!ex.HasLinkMarker(2)) return false;
        IList<ClientCard> targets = new List<ClientCard>();
        foreach (ClientCard s_m in Bot.GetMonsters())
        {
            if (s_m.IsCode(CardId.Eater)) continue;
            if (s_m != Bot.MonsterZone[5] && s_m != Bot.MonsterZone[6]) targets.Add(s_m);
            if (targets.Count == 2) break;
        }
        if (targets.Count == 2)
        {
            AI.SelectMaterials(targets);
            return true;
        }
        return false;
    }
}
