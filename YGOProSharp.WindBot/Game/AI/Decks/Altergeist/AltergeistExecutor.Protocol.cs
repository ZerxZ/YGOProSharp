namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool Manifestation_eff()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (Util.ChainContainsCard(CardId.Silquitous)) return false;
            if (!Bot.HasInHandOrInSpellZone(CardId.Protocol) && !Util.ChainContainsCard(CardId.Protocol))
            {
                AI.SelectCard(CardId.Protocol);
                return true;
            }
            return false;
        }
        else
        {
            if (Util.ChainContainsCard(CardId.Manifestation) || Util.ChainContainsCard(CardId.Spoofing)) return false;
            if (Duel.LastChainPlayer == 0 && !(Util.GetLastChainCard() != null && Util.GetLastChainCard().IsCode(CardId.Hexstia))) return false;

            if (Bot.HasInMonstersZone(CardId.Hexstia))
            {
                bool has_position = false;
                for (int i = 0; i < 7; ++i)
                {
                    ClientCard target = Bot.MonsterZone[i];
                    if (target != null && target.IsCode(CardId.Hexstia))
                    {
                        int next_id = get_Hexstia_linkzone(i);
                        if (next_id != -1)
                        {
                            ClientCard next_card = Bot.MonsterZone[next_id];
                            if (next_card == null)
                            {
                                has_position = true;
                                break;
                            }
                        }
                    }
                }
                if (!has_position) return false;
            }

            if (Enemy.HasInMonstersZone(94977269) && Bot.HasInGraveyard(CardId.Silquitous))
            {
                AI.SelectCard(CardId.Silquitous);
                return true;
            }

            if (Multifaker_candeckss() && Bot.HasInGraveyard(CardId.Multifaker) && has_altergeist_left())
            {
                if (Bot.HasInHand(CardId.Multifaker) && Bot.HasInGraveyard(CardId.Silquitous) && !Bot.HasInDeck(CardId.Silquitous))
                {
                    AI.SelectCard(CardId.Silquitous);
                    return true;
                }
                else
                {
                    AI.SelectCard(CardId.Multifaker);
                    return true;
                }
            }
            List<int> choose_list = [];
            choose_list.Add(CardId.Hexstia);
            choose_list.Add(CardId.Silquitous);
            choose_list.Add(CardId.Meluseek);
            choose_list.Add(CardId.Marionetter);
            choose_list.Add(CardId.Kunquery);
            foreach (int id in choose_list)
            {
                if (Bot.HasInGraveyard(id))
                {
                    if (id == CardId.Kunquery
                        && (!Bot.HasInHand(CardId.Multifaker) || !Multifaker_candeckss())) continue;
                    AI.SelectCard(id);
                    return true;
                }
            }
        }
        return false;
    }

    public bool Protocol_negate_better()
    {
        // skip if no one of enemy's monsters is better
        if (ActivateDescription == Util.GetStringId(CardId.Protocol, 1))
        {
            if (Util.GetOneEnemyBetterThanMyBest(true) == null) return false;
        }
        return Protocol_negate();
    }

    public bool Protocol_negate()
    {
        // negate
        if (ActivateDescription == Util.GetStringId(CardId.Protocol, 1) && (!Card.IsDisabled() || Protocol_activing()))
        {
            if (!Should_counter()) return false;
            if (is_should_not_negate()) return false;
            if (Should_activate_Protocol()) return false;
            foreach (ClientCard card in Bot.GetSpells())
            {
                if (card.IsCode(CardId.Protocol) && card.IsFaceup() && card != Card
                    && (Card.IsFacedown() || !Card.IsDisabled()))
                {
                    AI.SelectCard(card);
                    return true;
                }
            }
            if (Bot.HasInMonstersZone(CardId.Hexstia))
            {
                for (int i = 0; i < 7; ++i)
                {
                    ClientCard target = Bot.MonsterZone[i];
                    if (target != null && isAltergeist(target) && target.IsFaceup())
                    {
                        if (target.IsCode(CardId.Hexstia))
                        {
                            int next_index = get_Hexstia_linkzone(i);
                            if (next_index != -1 && Bot.MonsterZone[next_index] != null && Bot.MonsterZone[next_index].IsFaceup() && isAltergeist(Bot.MonsterZone[next_index])) continue;
                        }
                        if (!get_linked_by_Hexstia(i))
                        {
                            Logger.DebugWriteLine("negate_index: " + i.ToString());
                            AI.SelectCard(target);
                            return true;
                        }
                    }
                }
            }
            List<int> cost_list = [];
            if (Util.ChainContainsCard(CardId.Manifestation)) cost_list.Add(CardId.Manifestation);
            if (!Card.IsDisabled()) cost_list.Add(CardId.Protocol);
            cost_list.Add(CardId.Multifaker);
            cost_list.Add(CardId.Marionetter);
            cost_list.Add(CardId.Kunquery);
            if (Meluseek_searched) cost_list.Add(CardId.Meluseek);
            if (Silquitous_bounced) cost_list.Add(CardId.Silquitous);
            for (int i = 0; i < 7; ++i)
            {
                ClientCard card = Bot.MonsterZone[i];
                if (card != null && card.IsCode(CardId.Hexstia))
                {
                    int nextzone = get_Hexstia_linkzone(i);
                    if (nextzone != -1)
                    {
                        ClientCard linkedcard = Bot.MonsterZone[nextzone];
                        if (linkedcard == null || !isAltergeist(linkedcard))
                        {
                            cost_list.Add(CardId.Hexstia);
                        }
                    }
                    else
                    {
                        cost_list.Add(CardId.Hexstia);
                    }
                }
            }
            if (!Silquitous_bounced) cost_list.Add(CardId.Silquitous);
            if (!Meluseek_searched) cost_list.Add(CardId.Meluseek);
            if (!Util.ChainContainsCard(CardId.Manifestation)) cost_list.Add(CardId.Manifestation);
            AI.SelectCard(cost_list);
            return true;
        }
        return false;
    }

    public bool Protocol_activate_not_use()
    {
        if (Util.GetLastChainCard() != null && Util.GetLastChainCard().Controller == 0 && Util.GetLastChainCard().IsTrap()) return false;
        if (ActivateDescription != Util.GetStringId(CardId.Protocol, 1))
        {
            if (Util.IsChainTarget(Card) && Card.IsFacedown()) return true;
            if (Should_activate_Protocol()) return true;
            if (!Multifaker_ssfromhand && Multifaker_candeckss() && (Bot.HasInHand(CardId.Multifaker) || Bot.HasInSpellZone(CardId.Spoofing)))
            {
                if (!Bot.HasInMonstersZone(CardId.Hexstia)) return true;
                for (int i = 0; i < 7; ++i)
                {
                    if (i == 4) continue;
                    if (Bot.MonsterZone[i] != null && Bot.MonsterZone[i].IsCode(CardId.Hexstia))
                    {
                        int next_id = get_Hexstia_linkzone(i);
                        if (next_id != -1)
                        {
                            if (Bot.MonsterZone[next_id] == null) return true;
                        }
                    }
                }
            }
            int can_bounce = 0;
            bool should_disnegate = false;
            foreach (ClientCard card in Bot.GetMonsters())
            {
                if (isAltergeist(card))
                {
                    if (card.IsCode(CardId.Silquitous) && card.IsFaceup() && !Silquitous_bounced) can_bounce += 10;
                    else if (card.IsFaceup() && !card.IsCode(CardId.Hexstia)) can_bounce++;
                    if (card.IsDisabled() && !Protocol_activing()) should_disnegate = true;
                }
            }
            if (can_bounce == 10 || should_disnegate) return true;
            if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2 && Bot.HasInHand(CardId.Kunquery) && Util.GetOneEnemyBetterThanMyBest() != null) return true;
        }
        return false;
    }
}
