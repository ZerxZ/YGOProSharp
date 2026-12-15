namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    /// <summary>
    /// 随机选择空闲的魔陷区，可避开泡影列及指定列。
    /// </summary>
    /// <param name="card">Card to set(default current card)</param>
    /// <param name="avoid_Impermanence">Whether need to avoid InfiniteImpermanence</param>
    /// <param name="avoid_list">Whether need to avoid set in this place</param>
    public void SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false, List<int> avoid_list = null) =>
        ChooseSpellTrapZone(card ?? Card, avoid_Impermanence, avoid_list);

    // Spell&trap's set
    public bool SpellSet()
    {
        if (Duel.Phase == DuelPhase.Main1 && Bot.HasAttackingMonster() && Duel.Turn > 1) return false;
        if (Card.Id == _CardId.CrossoutDesignator && Duel.Turn >= 5) return false;

        // set condition
        int[] activate_with_condition = { CardId.Masterpiece, CardId.Draping };
        if (activate_with_condition.Contains(Card.Id))
        {
            if (Bot.MonsterZone.GetFirstMatchingCard(card => card.HasSetcode(Witchcraft_setcode)) == null)
            {
                return false;
            }
        }
        if (Card.Id == CardId.Unveiling)
        {
            return false;
        }
        if (Card.Id == CardId.Patronus)
        {
            int count = Bot.Banished.GetMatchingCardsCount(card => card.HasSetcode(Witchcraft_setcode));
            if (count == 0)
            {
                count += Bot.Graveyard.GetMatchingCardsCount(card => card.HasSetcode(Witchcraft_setcode));
            }
            if (count == 0)
            {
                return false;
            }
        }

        // prepare spells to discard
        if (Card.IsSpell())
        {
            int spells_todiscard = CheckRecyclableCount() + Bot.Hand.GetMatchingCardsCount(card => card.IsSpell());
            int will_discard = 0;
            if (Bot.HasInMonstersZone(CardId.Haine)) will_discard++;
            if (Bot.HasInMonstersZone(CardId.MadameVerre)) will_discard++;

            if (will_discard >= spells_todiscard)
            {
                return false;
            }
        }

        // select place
        if ((Card.IsTrap() || Card.HasType(CardType.QuickPlay)))
        {
            List<int> avoid_list = new List<int>();
            int Impermanence_set = 0;
            for (int i = 0; i < 5; ++i)
            {
                if (Enemy.SpellZone[i] != null && Enemy.SpellZone[i].IsFaceup() && Bot.SpellZone[4 - i] == null)
                {
                    avoid_list.Add(4 - i);
                    Impermanence_set += 1 << (4 - i);
                }
            }
            if (Bot.HasInHand(_CardId.InfiniteImpermanence))
            {
                if (Card.IsCode(_CardId.InfiniteImpermanence))
                {
                    AI.SelectPlace(Impermanence_set);
                    return true;
                }
                else
                {
                    SelectSTPlace(Card, false, avoid_list);
                    return true;
                }
            }
            else
            {
                SelectSTPlace();
            }
            return true;
        }
        // anti-spell relevant
        else if (Enemy.HasInSpellZone(CardId.Anti_Spell, true) || Bot.HasInSpellZone(CardId.Anti_Spell, true))
        {
            if (Card.IsSpell() && Card.Id != CardId.MetalfoesFusion)
            {
                SelectSTPlace();
                return true;
            }
        }
        return false;
    }

    // Spell&trap's set for Performapal Five-Rainbow Magician
    public bool SpellSetForFiveRainbow()
    {
        // check
        bool have_FiveRainbow = false;
        List<ClientCard> list = new List<ClientCard>();
        if (Duel.IsNewRule || Duel.IsNewRule2020)
        {
            list.Add(Enemy.SpellZone[0]);
            list.Add(Enemy.SpellZone[4]);
        }
        else
        {
            list.Add(Enemy.SpellZone[6]);
            list.Add(Enemy.SpellZone[7]);
        }
        foreach (ClientCard card in list)
        {
            if (card != null && card.Id == CardId.PerformapalFive_RainbowMagician)
            {
                have_FiveRainbow = true;
                break;
            }
        }

        if (!have_FiveRainbow) return false;
        if (Bot.GetMonsterCount() == 0 || Bot.SpellZone.GetFirstMatchingCard(card => card.IsFacedown()) != null) return false;
        if (Card.IsSpell())
        {
            SelectSTPlace(null, true);
            return true;
        }

        return false;
    }

    // default Chicken game
    public bool ChickenGame()
    {
        if (SpellNegatable()) return false;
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

    protected override bool DefaultSetForDiabellze()
    {
        if (base.DefaultSetForDiabellze())
        {
            SelectSTPlace(null, true);
            return true;
        }
        return false;
    }
}
