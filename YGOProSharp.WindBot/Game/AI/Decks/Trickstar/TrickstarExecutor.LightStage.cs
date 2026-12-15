namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Stage_Lock()
    {
        if (Card.Location != CardLocation.SpellZone) return false;
        List<ClientCard> spells = Util.ShuffleList(Enemy.GetSpells());
        if (spells.Count == 0) return false;
        foreach (ClientCard card in spells)
        {
            if (card.IsFacedown())
            {
                AI.SelectCard(card);
                stage_locked = card;
                return true;
            }
        }
        return false;
    }

    public bool Stage_act()
    {
        if (Card.Location == CardLocation.SpellZone && Card.HasPosition(CardPosition.FaceUp)) return false;
        if (!spell_trap_activate()) return false;
        int target = ChooseLightStageSearch();
        switch (target)
        {
            case CardId.Yellow: AI.SelectCard(CardId.Yellow, CardId.Pink, CardId.Red, CardId.White); break;
            case CardId.Pink: AI.SelectCard(CardId.Pink, CardId.Yellow, CardId.Red, CardId.White); break;
            case CardId.Red: AI.SelectCard(CardId.Red, CardId.Pink, CardId.Yellow, CardId.White); break;
            case CardId.White: AI.SelectCard(CardId.White, CardId.Yellow, CardId.Pink, CardId.Red); break;
            default: return false;
        }
        stage_locked = null;
        return true;
    }

    private int ChooseLightStageSearch()
    {
        bool HasStrongerEnemy() => Enemy.GetMonsterCount() > 0 && Util.GetBestEnemyMonster().Attack >= Util.GetBestAttack(Bot);
        if (!NormalSummoned)
        {
            if (!Bot.HasInHand(CardId.Yellow)) return CardId.Yellow;
            if (Enemy.LifePoints <= 1000 && Bot.HasInDeck(CardId.Pink)) return CardId.Pink;
            if (!Bot.HasInHand(CardId.Red)) return CardId.Red;
            if (HasStrongerEnemy()) return CardId.White;
            return Bot.HasInSpellZone(CardId.Stage) ? 0 : CardId.Yellow;
        }

        if (Enemy.LifePoints <= 1000 && !pink_ss && Bot.HasInDeck(CardId.Pink)) return CardId.Pink;
        if (HasStrongerEnemy() && !Bot.HasInHand(CardId.White) && !DefaultCheckWhetherCardIdIsNegated(CardId.White))
            return CardId.White;
        return Bot.HasInMonstersZone(CardId.Yellow) && !Bot.HasInHand(CardId.Red) ? CardId.Red : CardId.Yellow;
    }
}
