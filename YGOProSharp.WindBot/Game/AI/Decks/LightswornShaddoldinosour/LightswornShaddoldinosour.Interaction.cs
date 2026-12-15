namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool MaxxC()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        return Duel.Player == 1;
    }

    private bool SetIsFieldEmpty()
    {
        return !Bot.IsFieldEmpty();
    }

    private bool SpellSetZone()
    {
        return (Bot.GetHandCount() > 6 && Duel.Phase == DuelPhase.Main2);
    }

    private bool LostWindeff()
    {
        if (Card.Location == CardLocation.Grave)
            return true;
        List<ClientCard> check = Enemy.GetMonsters();
        foreach (ClientCard m in check)
        {
            if (m.Attack >= 2000) return DefaultBreakthroughSkill();
        }
        return false;
    }

    public bool Hand_act_eff()
    {
        //if (Card.IsCode(CardId.Urara) && Bot.HasInHand(CardId.LockBird) && Bot.HasInSpellZone(CardId.Re)) return false;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.IsCode(CardId.GhostOgre) && Card.Location == CardLocation.Hand && Bot.HasInMonstersZone(CardId.GhostOgre)) return false;
        return (Duel.LastChainPlayer == 1);
    }
}
