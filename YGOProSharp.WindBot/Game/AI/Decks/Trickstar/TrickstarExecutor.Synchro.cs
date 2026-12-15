namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Crystal_ss()
    {
        if (crystal_eff_used) return false;
        if (Bot.HasInMonstersZone(CardId.BF) && Bot.HasInMonstersZone(CardId.BF + 1))
        {
            AI.SelectCard(CardId.BF, CardId.BF + 1);
            return true;
        }
        foreach (ClientCard extra_card in Bot.GetMonstersInExtraZone())
        {
            if (getLinkMarker(extra_card.Id) >= 5) return false;
        }
        IList<ClientCard> targets = new List<ClientCard>();
        foreach (ClientCard t_check in Bot.GetMonsters())
        {
            if (t_check.IsFacedown()) continue;
            if (t_check.IsCode(CardId.BF, CardId.Tuner, CardId.Urara, CardId.Ghost))
            {
                targets.Add(t_check);
                break;
            }
        }
        if (targets.Count == 0) return false;
        List<ClientCard> m_list = new List<ClientCard>(Bot.GetMonsters());
        m_list.Sort(CardContainer.CompareCardAttack);
        foreach (ClientCard e_check in m_list)
        {
            if (e_check.IsFacedown()) continue;
            if (targets[0] != e_check && getLinkMarker(e_check.Id) <= 2 && !e_check.IsCode(CardId.Eater, CardId.Crystal))
            {
                targets.Add(e_check);
                break;
            }
        }
        if (targets.Count <= 1) return false;
        AI.SelectMaterials(targets);
        return true;
    }

    public bool Crystal_eff()
    {
        if (Duel.Player == 0)
        {
            crystal_eff_used = true;
            AI.SelectCard(CardId.Tuner, CardId.Ghost, CardId.Urara);
            return true;
        }
        else if (Util.IsChainTarget(Card) || Util.GetProblematicEnemySpell() != null) return true;
        else if (Duel.Player == 1 && Duel.Phase == DuelPhase.BattleStart && Util.IsOneEnemyBetterThanValue(1500, true))
        {
            if (Util.IsOneEnemyBetterThanValue(1900, true))
            {
                AI.SelectPosition(CardPosition.FaceUpDefence);
            }
            else
            {
                AI.SelectPosition(CardPosition.FaceUpAttack);
            }
            return true;
        }
        return false;
    }

    public bool TG_eff()
    {
        if (Card.Location != CardLocation.MonsterZone) return true;
        ClientCard target = Util.GetProblematicEnemySpell();
        IList<ClientCard> list = new List<ClientCard>();
        if (target != null) list.Add(target);
        foreach (ClientCard spells in Enemy.GetSpells())
        {
            if (spells != null && !list.Contains(spells)) list.Add(spells);
        }
        AI.SelectCard(list);
        return true;
    }
}
