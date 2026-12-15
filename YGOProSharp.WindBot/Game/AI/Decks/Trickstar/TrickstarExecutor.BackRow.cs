namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Five_Rainbow()
    {
        if (Enemy.HasInSpellZone(19619755, true) || Bot.HasInSpellZone(19619755, true))
        {
            if (Card.HasType(CardType.Field)) return false;
            bool has_setcard = false;
            for (int i = 0; i < 5; ++i)
            {
                ClientCard sp = Bot.SpellZone[i];
                if (sp != null && sp.HasPosition(CardPosition.FaceDown))
                {
                    has_setcard = true;
                    break;
                }
            }
            if (has_setcard) return false;
            AI.SelectPlace(SelectSTPlace());
            return true;
        }
        return false;
    }

    public int SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false) =>
        PickOpenSpellZone(card ?? Card, avoid_Impermanence, preferSafeColumn: true);

    public bool SpellSet()
    {
        if (Card.IsCode(CardId.Sheep) && Bot.HasInSpellZone(CardId.Sheep)) return false;
        if (DefaultSpellSet())
        {
            AI.SelectPlace(SelectSTPlace());
            return true;
        }
        else if (Enemy.HasInSpellZone(58921041, true) || Bot.HasInSpellZone(58921041, true))
        {
            if (Card.IsCode(CardId.Stage)) return !Bot.HasInSpellZone(CardId.Stage);
            if (Card.IsSpell())
            {
                AI.SelectPlace(SelectSTPlace());
                return true;
            }
        }
        return false;
    }

    public bool IsTrickstar(ClientCard card)
    {
        return card.HasSetcode(0x8d);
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

    public bool spell_trap_activate()
    {
        if (Card.Location != CardLocation.SpellZone && Card.Location != CardLocation.Hand) return true;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Enemy.HasInMonstersZone(CardId.Exterio, true) && !Bot.HasInHandOrHasInMonstersZone(CardId.Ghost)) return false;
        if (Card.IsSpell())
        {
            if (Enemy.HasInMonstersZone(_CardId.NaturiaBeast, true) && !Bot.HasInHandOrHasInMonstersZone(CardId.Ghost)) return false;
            if (Enemy.HasInSpellZone(_CardId.ImperialOrder, true) || Bot.HasInSpellZone(_CardId.ImperialOrder, true)) return false;
            if (Enemy.HasInMonstersZone(37267041, true) || Bot.HasInMonstersZone(37267041, true)) return false;
            return true;
        }
        if (Card.IsTrap())
        {
            if (Enemy.HasInSpellZone(_CardId.RoyalDecreel, true) || Bot.HasInSpellZone(_CardId.RoyalDecreel, true)) return false;
            return true;
        }
        // how to get here?
        return false;
    }

    public bool GalaxyCyclone()
    {
        if (!Bot.HasInSpellZone(CardId.Stage)) stage_locked = null;
        List<ClientCard> spells = Enemy.GetSpells();
        if (spells.Count == 0)
            return false;
        ClientCard selected = null;
        if (Card.Location == CardLocation.Grave)
        {
            selected = Util.GetBestEnemySpell(true);
        }
        else
        {
            if (!spell_trap_activate()) return false;
            foreach (ClientCard card in spells)
            {
                if (card.IsFacedown() && card != stage_locked)
                {
                    selected = card;
                    break;
                }
            }
        }
        if (selected == null)
            return false;
        AI.SelectCard(selected);
        AI.SelectPlace(SelectSTPlace(Card, true));
        return true;
    }

    public bool BF_pos()
    {
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    public bool Feather_Act()
    {
        if (!spell_trap_activate()) return false;
        if (Util.GetProblematicEnemySpell() != null)
        {
            List<ClientCard> grave = Bot.GetGraveyardSpells();
            foreach (ClientCard self_card in grave)
            {
                if (self_card.IsCode(CardId.Galaxy))
                    return false;
            }
            AI.SelectPlace(SelectSTPlace(Card, true));
            return true;
        }
        // activate when more than 2 cards
        if (Enemy.GetSpellCount() <= 1)
            return false;
        AI.SelectPlace(SelectSTPlace(Card, true));
        return true;
    }

    public bool Sheep_Act()
    {
        if (!spell_trap_activate()) return false;
        if (Duel.Player == 0) return false;
        if (Duel.Phase == DuelPhase.End) return true;
        if (Duel.LastChainPlayer == 1 && (Util.IsChainTarget(Card) || (Util.GetLastChainCard().IsCode(CardId.Feather) && !Bot.HasInSpellZone(CardId.Awaken)))) return true;
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
        {
            int total_atk = 0;
            List<ClientCard> enemy_monster = Enemy.GetMonsters();
            foreach (ClientCard m in enemy_monster)
            {
                if (m.IsAttack() && !m.Attacked) total_atk += m.Attack;
            }
            if (total_atk >= Bot.LifePoints) return true;
        }
        return false;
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
