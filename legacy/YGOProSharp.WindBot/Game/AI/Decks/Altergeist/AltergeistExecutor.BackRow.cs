namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool SpellSet()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        if (Card.IsCode(CardId.EvenlyMatched) && !Bot.HasInHandOrInSpellZone(CardId.Spoofing)
            && !Bot.HasInHandOrInSpellZone(CardId.Protocol) && !Bot.HasInHandOrInSpellZone(CardId.ImperialOrder)) return false;
        if (Card.IsCode(CardId.EvenlyMatched) && Bot.HasInSpellZone(CardId.EvenlyMatched)) return false;
        if (Card.IsCode(CardId.SolemnStrike) && Bot.LifePoints <= 1500) return false;
        if (Card.IsCode(CardId.Spoofing) && Bot.HasInSpellZone(CardId.Spoofing)) return false;
        if (Card.IsCode(CardId.Manifestation) && Bot.HasInHandOrInSpellZone(CardId.Spoofing))
        {
            bool can_activate = false;
            foreach (ClientCard g in Bot.GetGraveyardMonsters())
            {
                if (g.IsMonster() && isAltergeist(g))
                {
                    can_activate = true;
                    break;
                }
            }
            Logger.DebugWriteLine("Manifestation_set: " + can_activate.ToString());
            if (!can_activate) return false;
        }
        if ((Card.IsTrap() || Card.HasType(CardType.QuickPlay)))
        {
            List<int> avoid_list = [];
            int Impermanence_set = 0;
            for (int i = 0; i < 5; ++i)
            {
                if (Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFaceup() && Bot.SpellZone[4 - i] == null)
                {
                    avoid_list.Add(4 - i);
                    Impermanence_set += (int)System.Math.Pow(2, 4 - i);
                }
            }
            if (Bot.HasInHand(CardId.Impermanence))
            {
                if (Card.IsCode(CardId.Impermanence))
                {
                    AI.SelectPlace(Impermanence_set);
                    return true;
                }
                else
                {
                    AI.SelectPlace(SelectSetPlace(avoid_list));
                    return true;
                }
            }
            else
            {
                AI.SelectPlace(SelectSTPlace());
            }
            return true;
        }
        else if (Enemy.HasInSpellZone(CardId.Anti_Spell, true) || Bot.HasInSpellZone(CardId.Anti_Spell, true))
        {
            if (Card.IsSpell() && (!Card.IsCode(CardId.OneForOne) || Bot.HasInDeck(CardId.Meluseek)))
            {
                AI.SelectPlace(SelectSTPlace());
                return true;
            }
        }
        return false;
    }

    public bool field_activate()
    {
        if (Card.HasPosition(CardPosition.FaceDown) && Card.HasType(CardType.Field) && Card.Location == CardLocation.SpellZone)
        {
            // field spells that forbid other fields' activate
            return !Card.IsCode(71650854, 78082039);
        }
        return false;
    }

    public bool ChickenGame()
    {
        Logger.DebugWriteLine("Use override");
        if (!spell_trap_activate()) return false;
        if (Bot.LifePoints <= 1000)
            return false;
        if (Bot.LifePoints - 1000 <= Enemy.LifePoints && ActivateDescription == Util.GetStringId(_CardId.ChickenGame, 0))
        {
            return true;
        }
        if (Bot.LifePoints - 1000 > Enemy.LifePoints && ActivateDescription == Util.GetStringId(_CardId.ChickenGame, 1))
        {
            return true;
        }
        return false;
    }

    public bool Anti_Spell_activate()
    {
        foreach (ClientCard card in Bot.GetSpells())
        {
            if (card.IsCode(CardId.Anti_Spell) && card.IsFaceup() && Duel.LastChainPlayer == 0) return false;
        }
        return true;
    }

    public bool SecretVillage_activate()
    {
        if (!spell_trap_activate()) return false;
        if (Bot.SpellZone[5] != null && Bot.SpellZone[5].IsFaceup() && Bot.SpellZone[5].IsCode(CardId.SecretVillage) && Bot.SpellZone[5].Disabled == 0) return false;

        if (Multifaker_can_ss() && Bot.HasInHand(CardId.Multifaker)) return true;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card != null && card.IsFaceup() && (card.Race & (int)CardRace.SpellCaster) != 0 && !card.IsCode(CardId.Meluseek)) return true;
        }
        return false;
    }

    public bool ImperialOrder_activate()
    {
        if (!Card.HasPosition(CardPosition.FaceDown)) return true;
        foreach (ClientCard card in Enemy.GetSpells())
        {
            if (card.IsSpell() && spell_trap_activate()) return true;
        }
        if (Duel.Player == 1 && Duel.Phase > DuelPhase.Main2 && Bot.HasInHand(CardId.Multifaker) && (!Multifaker_ssfromhand && Multifaker_candeckss())) return true;
        return false;
    }

    public bool Feather_activate()
    {
        if (!spell_trap_activate()) return false;
        if (Util.GetProblematicEnemySpell() != null)
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
            return true;
        }
        // activate when more than 2 cards
        if (Enemy.GetSpellCount() <= 1)
            return false;
        AI.SelectPlace(SelectSTPlace(Card, true));
        return true;
    }

    public bool Storm_activate()
    {
        if (!spell_trap_activate()) return false;
        List<ClientCard> select_list = [];
        int activate_immediately = 0;
        List<ClientCard> spells = Enemy.GetSpells();
        Util.ShuffleListInPlace(spells);
        foreach (ClientCard card in spells)
        {
            if (card != null)
            {
                if (card.IsFaceup())
                {
                    if (card.HasType(CardType.Equip) || card.HasType(CardType.Pendulum) || card.HasType(CardType.Field) || card.HasType(CardType.Continuous))
                    {
                        select_list.Add(card);
                        activate_immediately += 1;
                    }
                }
            }
        }
        foreach (ClientCard card in spells)
        {
            if (card != null && card.IsFacedown())
            {
                select_list.Add(card);
            }
        }
        foreach (ClientCard card in spells)
        {
            if (card != null && card.IsFaceup() && !select_list.Contains(card))
            {
                select_list.Add(card);
            }
        }
        if (Duel.Phase == DuelPhase.End
            || activate_immediately >= 2
            || (Util.IsChainTarget(Card)
                || (Util.GetLastChainCard() != null && Util.GetLastChainCard().Controller == 1 && Util.GetLastChainCard().IsCode(_CardId.HarpiesFeatherDuster))))
        {
            if (select_list.Count > 0)
            {
                AI.SelectCard(select_list);
                return true;
            }
        }
        return false;
    }

    public bool PotofDesires_activate()
    {
        if (Bot.Deck.Count > 15 && spell_trap_activate())
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
            return true;
        }
        return false;
    }

    public bool PotofIndulgence_activate()
    {
        if (!spell_trap_activate()) return false;
        if (!Bot.HasInGraveyard(CardId.Linkuriboh) && !Bot.HasInGraveyard(CardId.Hexstia))
        {
            int important_count = 0;
            foreach (ClientCard card in Bot.ExtraDeck)
            {
                if (card.Id == CardId.Linkuriboh || card.Id == CardId.Hexstia)
                {
                    important_count++;
                }
            }
            if (important_count > 0)
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
                AI.SelectOption(1);
                return true;
            }
            return false;
        }
        AI.SelectPlace(SelectSTPlace(Card, true));
        AI.SelectOption(1);
        return true;
    }

    protected override bool DefaultSetForDiabellze()
    {
        if (base.DefaultSetForDiabellze())
        {
            AI.SelectPlace(SelectSTPlace(Card, true));
            return true;
        }
        return false;
    }
}
