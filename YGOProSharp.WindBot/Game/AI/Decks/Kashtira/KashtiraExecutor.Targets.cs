namespace WindBot.Game.AI.Decks;

internal partial class KashtiraExecutor
{
    private List<ClientCard> GetEnemyOnFields()
    {
        List<ClientCard> res = new List<ClientCard>();
        List<ClientCard> m_cards = Enemy.GetMonsters();
        List<ClientCard> s_cards = Enemy.GetSpells();
        if (m_cards.Count > 0) res.AddRange(m_cards);
        if (s_cards.Count > 0) res.AddRange(s_cards);
        return res;
    }

    private bool SelectEnemyCard(bool faceUp = true, bool isXyz = false)
    {
        ClientCard card = Util.GetLastChainCard();
        if (card != null && card.Controller == 1 && card.IsFaceup() && (card.HasType(CardType.Monster)
            || card.HasType(CardType.Continuous) || card.HasType(CardType.Equip) || card.HasType(CardType.Field))
            && (card.Location & CardLocation.Onfield) > 0 && !card.IsShouldNotBeTarget())
        { AI.SelectCard(card); if (isXyz) AI.SelectNextCard(card); return true; }
        if (GetEnemyOnFields().Count(_card => _card != null && !_card.IsShouldNotBeTarget() && !(faceUp & !_card.IsFaceup()) && !_card.HasType(CardType.Token)) <= 0) return false;
        ClientCard dcard = GetEnemyOnFields().GetDangerousMonster(true);
        if (Duel.Phase >= DuelPhase.BattleStart || Util.GetBestAttack(Enemy) >= Util.GetBestAttack(Bot) || dcard != null)
        {
            if (dcard != null) { AI.SelectCard(dcard); if (isXyz) AI.SelectNextCard(dcard); return true; }
            List<ClientCard> cards = GetEnemyOnFields().Where(_card => _card != null && !_card.IsShouldNotBeTarget() && !(!_card.IsFaceup() & faceUp)).ToList();
            cards.Sort(CardContainer.CompareCardAttack);
            cards.Reverse();
            if (cards.Count <= 0) return false;
            AI.SelectCard(cards);
            if (isXyz) AI.SelectNextCard(cards);
            return true;
        }
        return false;
    }
}
