namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool isAltergeist(int id)
    {
        return (id == CardId.Marionetter || id == CardId.Hexstia || id == CardId.Protocol
            || id == CardId.Multifaker || id == CardId.Meluseek || id == CardId.Kunquery
            || id == CardId.Manifestation || id == CardId.Silquitous);
    }

    public bool isAltergeist(ClientCard card)
    {
        return card != null && card.HasSetcode(0x103);
    }

    public int GetSequence(ClientCard card)
    {
        if (Card.Location != CardLocation.MonsterZone) return -1;
        for (int i = 0; i < 7; ++i)
        {
            if (Bot.MonsterZone[i] == card) return i;
        }
        return -1;
    }

    public bool trap_can_activate(int id)
    {
        if (id == CardId.WakingtheDragon || id == CardId.EvenlyMatched) return false;
        if (id == CardId.SolemnStrike && Bot.LifePoints <= 1500) return false;
        return true;
    }

    public bool Should_counter()
    {
        if (Duel.CurrentChain.Count < 2) return true;
        if (!Protocol_activing()) return true;
        ClientCard self_card = Duel.CurrentChain[Duel.CurrentChain.Count - 2];
        if (self_card?.Controller != 0
            || !(self_card.Location == CardLocation.MonsterZone || self_card.Location == CardLocation.SpellZone)
            || !isAltergeist(self_card)) return true;
        ClientCard enemy_card = Duel.CurrentChain[Duel.CurrentChain.Count - 1];
        if (enemy_card?.Controller != 1
            || !enemy_card.IsCode(normal_counter)) return true;
        return false;
    }

    public bool Should_activate_Protocol()
    {
        if (Duel.CurrentChain.Count < 2) return false;
        if (Protocol_activing()) return false;
        ClientCard self_card = Duel.CurrentChain[Duel.CurrentChain.Count - 2];
        if (self_card?.Controller != 0
            || !(self_card.Location == CardLocation.MonsterZone || self_card.Location == CardLocation.SpellZone)
            || !isAltergeist(self_card)) return false;
        ClientCard enemy_card = Duel.CurrentChain[Duel.CurrentChain.Count - 1];
        if (enemy_card?.Controller != 1
            || !enemy_card.IsCode(normal_counter)) return false;
        return true;
    }

    public bool is_should_not_negate()
    {
        ClientCard last_card = Util.GetLastChainCard();
        if (last_card != null
            && last_card.Controller == 1 && last_card.IsCode(should_not_negate))
            return true;
        return false;
    }

    public bool Multifaker_can_ss()
    {
        foreach (ClientCard sp in Bot.GetSpells())
        {
            if (sp.IsTrap() && sp.IsFacedown() && trap_can_activate(sp.Id))
            {
                return true;
            }
        }
        foreach (ClientCard h in Bot.Hand)
        {
            if (h.IsTrap() && trap_can_activate(h.Id))
            {
                return true;
            }
        }
        return false;
    }

    public bool Multifaker_candeckss()
    {
        return (!Multifaker_ssfromdeck && !ss_other_monster);
    }

    public bool Protocol_activing()
    {
        foreach (ClientCard card in Bot.GetSpells())
        {
            if (card.IsCode(CardId.Protocol) && card.IsFaceup() && !card.IsDisabled() && !Duel.CurrentChain.Contains(card)) return true;
        }
        return false;
    }

    public int GetTotalATK(IList<ClientCard> list)
    {
        int atk = 0;
        foreach (ClientCard c in list)
        {
            if (c == null) continue;
            atk += c.Attack;
        }
        return atk;
    }

    public bool spell_trap_activate(bool isCounter = false, ClientCard target = null)
    {
        if (target == null) target = Card;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (target.Location != CardLocation.SpellZone && target.Location != CardLocation.Hand) return true;
        if (Enemy.HasInMonstersZone(CardId.NaturalExterio, true) && !Bot.HasInHandOrHasInMonstersZone(CardId.GO_SR) && !isCounter && !Bot.HasInSpellZone(CardId.SolemnStrike)) return false;
        if (target.IsSpell())
        {
            if (Enemy.HasInMonstersZone(CardId.NaturalBeast, true) && !Bot.HasInHandOrHasInMonstersZone(CardId.GO_SR) && !isCounter && !Bot.HasInSpellZone(CardId.SolemnStrike)) return false;
            if (Enemy.HasInSpellZone(CardId.ImperialOrder, true) || Bot.HasInSpellZone(CardId.ImperialOrder, true)) return false;
            if (Enemy.HasInMonstersZone(CardId.SwordsmanLV7, true) || Bot.HasInMonstersZone(CardId.SwordsmanLV7, true)) return false;
            return true;
        }
        if (target.IsTrap())
        {
            if (Enemy.HasInSpellZone(CardId.RoyalDecreel, true) || Bot.HasInSpellZone(CardId.RoyalDecreel, true)) return false;
            return true;
        }
        // how to get here?
        return false;
    }
}
