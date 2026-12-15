namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool Kunquery_eff()
    {
        if (Card.Location == CardLocation.Hand)
        {
            if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
            {
                if (Util.ChainContainsCard(CardId.Linkuriboh)) return false;
                if (Bot.BattlingMonster == null || (Enemy.BattlingMonster.Attack >= Bot.BattlingMonster.GetDefensePower()) || Enemy.BattlingMonster.IsMonsterDangerous())
                {
                    AI.SelectPosition(CardPosition.FaceUpDefence);
                    return true;
                }
            }
            return false;
        }
        else
        {
            ClientCard target = GetProblematicEnemyCard_Alter(true, false);
            if (target != null)
            {
                AI.SelectCard(target);
                return true;
            }
            List<ClientCard> spells = Enemy.GetSpells();
            Util.ShuffleListInPlace(spells);
            foreach (ClientCard card in spells)
            {
                if (card.IsFaceup() && !card.IsDisabled())
                {
                    AI.SelectCard(card);
                    return true;
                }
            }
            List<ClientCard> monsters = Enemy.GetMonsters();
            Util.ShuffleListInPlace(monsters);
            foreach (ClientCard card in monsters)
            {
                if (card.IsFaceup() && !card.IsDisabled()
                    && !(card.IsShouldNotBeMonsterTarget() || card.IsShouldNotBeTarget()))
                {
                    AI.SelectCard(card);
                    return true;
                }
            }
            return false;
        }
    }

    public bool Hexstia_eff()
    {
        if (Card.Location == CardLocation.MonsterZone && Duel.LastChainPlayer != 0 && (Protocol_activing() || !Card.IsDisabled()))
        {
            ClientCard target = Util.GetLastChainCard();
            if (target != null && !spell_trap_activate(false, target)) return false;
            if (!Should_counter()) return false;
            // check
            int this_seq = GetSequence(Card);
            if (this_seq != -1) this_seq = get_Hexstia_linkzone(this_seq);
            if (this_seq != -1)
            {
                ClientCard linked_card = Bot.MonsterZone[this_seq];
                if (linked_card != null && linked_card.IsCode(CardId.Hexstia))
                {
                    int next_seq = get_Hexstia_linkzone(this_seq);
                    if (next_seq != -1 && Bot.MonsterZone[next_seq] != null && isAltergeist(Bot.MonsterZone[next_seq])) return false;
                }
            }
            return true;
        }
        if (ActivateDescription == Util.GetStringId(CardId.Hexstia, 0)) return false;
        if (Enemy.HasInSpellZone(82732705) && Bot.HasInDeck(CardId.Protocol) && !Bot.HasInHandOrInSpellZone(CardId.Protocol))
        {
            AI.SelectCard(CardId.Protocol);
            return true;
        }
        if (Duel.Player == 0 && !summoned && Bot.HasInDeck(CardId.Marionetter))
        {
            AI.SelectCard(CardId.Marionetter);
            return true;
        }
        if (!Bot.HasInHandOrHasInMonstersZone(CardId.Multifaker) && Bot.HasInDeck(CardId.Multifaker) && Multifaker_can_ss())
        {
            AI.SelectCard(CardId.Multifaker);
            return true;
        }
        if (!Bot.HasInHand(CardId.Marionetter) && Bot.HasInDeck(CardId.Marionetter))
        {
            AI.SelectCard(CardId.Marionetter);
            return true;
        }
        if (!Bot.HasInHandOrInSpellZone(CardId.Manifestation) && Bot.HasInDeck(CardId.Manifestation))
        {
            AI.SelectCard(CardId.Manifestation);
            return true;
        }
        if (!Bot.HasInHandOrInSpellZone(CardId.Protocol) && Bot.HasInDeck(CardId.Protocol))
        {
            AI.SelectCard(CardId.Protocol);
            return true;
        }
        AI.SelectCard(
            CardId.Meluseek,
            CardId.Kunquery,
            CardId.Marionetter,
            CardId.Multifaker,
            CardId.Manifestation,
            CardId.Protocol,
            CardId.Silquitous
            );
        return true;
    }

    public bool Meluseek_eff()
    {
        if (ActivateDescription == Util.GetStringId(CardId.Meluseek, 0)
            || (ActivateDescription == -1 && Card.Location == CardLocation.MonsterZone))
        {
            attacked_Meluseek.Add(Card);
            ClientCard target = GetProblematicEnemyCard_Alter(true);
            if (target != null)
            {
                AI.SelectCard(target);
                return true;
            }
            target = Util.GetOneEnemyBetterThanMyBest(true, true);
            if (target != null)
            {
                AI.SelectCard(target);
                return true;
            }
            List<ClientCard> targets = Enemy.GetSpells();
            Util.ShuffleListInPlace(targets);
            if (targets.Count > 0)
            {
                AI.SelectCard(targets[0]);
                return true;
            }
            target = GetBestEnemyCard_random();
            if (target != null)
            {
                AI.SelectCard(target);
                return true;
            }
        }
        else
        {
            if (Duel.Player == 1)
            {
                if (!Bot.HasInHandOrHasInMonstersZone(CardId.Multifaker) && Bot.HasInDeck(CardId.Multifaker) && Multifaker_candeckss() && Multifaker_can_ss())
                {
                    foreach (ClientCard set_card in Bot.GetSpells())
                    {
                        if (set_card.IsFacedown() && !set_card.IsCode(CardId.WakingtheDragon))
                        {
                            AI.SelectCard(CardId.Multifaker);
                            return true;
                        }
                    }
                }
                if (Bot.HasInDeck(CardId.Marionetter))
                {
                    AI.SelectCard(CardId.Marionetter);
                    return true;
                }
            }
            else
            {
                if (!summoned && !Bot.HasInHand(CardId.Marionetter) && Bot.HasInDeck(CardId.Marionetter))
                {
                    AI.SelectCard(CardId.Marionetter);
                    return true;
                }
                if (!Bot.HasInHandOrHasInMonstersZone(CardId.Multifaker) && Bot.HasInDeck(CardId.Multifaker) && Multifaker_can_ss())
                {
                    AI.SelectCard(CardId.Multifaker);
                    return true;
                }
                if (!Bot.HasInHand(CardId.Marionetter) && Bot.HasInDeck(CardId.Marionetter))
                {
                    AI.SelectCard(CardId.Marionetter);
                    return true;
                }
            }
            AI.SelectCard(
                CardId.Kunquery,
                CardId.Marionetter,
                CardId.Multifaker,
                CardId.Silquitous
                );
            return true;
        }
        return false;
    }

    public bool Multifaker_handss()
    {
        if (!Multifaker_candeckss() || Card.Location != CardLocation.Hand) return false;
        Multifaker_ssfromhand = true;
        if (Duel.Player != 0 && Util.GetOneEnemyBetterThanMyBest() != null) AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    public bool Multifaker_deckss()
    {
        if (Card.Location != CardLocation.Hand)
        {
            ClientCard Silquitous_target = GetProblematicEnemyCard_Alter(true);
            if (Duel.Player == 1 && Duel.Phase >= DuelPhase.Main2 && GetProblematicEnemyCard_Alter(true) == null && Bot.HasInDeck(CardId.Meluseek))
            {
                AI.SelectCard(CardId.Meluseek);
                Multifaker_ssfromdeck = true;
                return true;
            }
            else if (!Silquitous_bounced && !Bot.HasInMonstersZone(CardId.Silquitous) && Bot.HasInDeck(CardId.Silquitous)
                && !(Duel.Player == 0 && Silquitous_target == null))
            {
                AI.SelectCard(CardId.Silquitous);
                Multifaker_ssfromdeck = true;
                return true;
            }
            else if (!Meluseek_searched && !Bot.HasInMonstersZone(CardId.Meluseek) && Bot.HasInDeck(CardId.Meluseek))
            {
                AI.SelectCard(CardId.Meluseek);
                Multifaker_ssfromdeck = true;
                return true;
            }
            else if (Bot.HasInDeck(CardId.Kunquery))
            {
                AI.SelectCard(CardId.Kunquery);
                Multifaker_ssfromdeck = true;
                return true;
            }
            else
            {
                AI.SelectCard(CardId.Marionetter);
                Multifaker_ssfromdeck = true;
                return true;
            }
        }
        return false;
    }
}
