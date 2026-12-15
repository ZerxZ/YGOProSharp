namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool Anima_ss()
    {
        if (Duel.Phase != DuelPhase.Main2) return false;
        ClientCard card_ex_left = Enemy.MonsterZone[6];
        ClientCard card_ex_right = Enemy.MonsterZone[5];
        if (card_ex_left != null && card_ex_left.HasLinkMarker((int)CardLinkMarker.Top))
        {
            ClientCard self_card_1 = Bot.MonsterZone[1];
            if (self_card_1 == null)
            {
                AI.SelectMaterials(CardId.Meluseek);
                AI.SelectPlace(Zones.z1);
                ss_other_monster = true;
                return true;
            }
            else if (self_card_1.IsCode(CardId.Meluseek))
            {
                AI.SelectMaterials(self_card_1);
                AI.SelectPlace(Zones.z1);
                ss_other_monster = true;
                return true;
            }
        }
        if (card_ex_right != null && card_ex_right.HasLinkMarker((int)CardLinkMarker.Top))
        {
            ClientCard self_card_2 = Bot.MonsterZone[3];
            if (self_card_2 == null)
            {
                AI.SelectMaterials(CardId.Meluseek);
                AI.SelectPlace(Zones.z3);
                ss_other_monster = true;
                return true;
            }
            else if (self_card_2.IsCode(CardId.Meluseek))
            {
                AI.SelectMaterials(self_card_2);
                AI.SelectPlace(Zones.z3);
                ss_other_monster = true;
                return true;
            }
        }
        ClientCard card_left = Enemy.MonsterZone[3];
        ClientCard card_right = Enemy.MonsterZone[1];
        if (card_left != null && card_left.IsFacedown()) card_left = null;
        if (card_right != null && card_right.IsFacedown()) card_right = null;
        if (card_left != null && (card_left.IsShouldNotBeMonsterTarget() || card_left.IsShouldNotBeTarget())) card_left = null;
        if (card_right != null && (card_right.IsShouldNotBeMonsterTarget() || card_right.IsShouldNotBeTarget())) card_right = null;
        if (Enemy.MonsterZone[6] != null) card_left = null;
        if (Enemy.MonsterZone[5] != null) card_right = null;
        if (card_left == null && card_right != null)
        {
            if (Bot.MonsterZone[6] == null)
            {
                AI.SelectMaterials(CardId.Meluseek);
                AI.SelectPlace(Zones.z6);
                ss_other_monster = true;
                return true;
            }
        }
        if (card_left != null && card_right == null)
        {
            if (Bot.MonsterZone[5] == null)
            {
                AI.SelectMaterials(CardId.Meluseek);
                AI.SelectPlace(Zones.z5);
                ss_other_monster = true;
                return true;
            }
        }
        if (card_left != null && card_right != null && Bot.GetMonstersExtraZoneCount() == 0)
        {
            int selection = 0;
            if (card_left.IsFloodgate() && !card_right.IsFloodgate()) selection = Zones.z5;
            else if (!card_left.IsFloodgate() && card_right.IsFloodgate()) selection = Zones.z6;
            else
            {
                if (card_left.GetDefensePower() >= card_right.GetDefensePower()) selection = Zones.z5;
                else selection = Zones.z6;
            }
            AI.SelectPlace(selection);
            AI.SelectMaterials(CardId.Meluseek);
            ss_other_monster = true;
            return true;
        }
        return false;
    }

    public bool Linkuriboh_ss()
    {
        if (Bot.GetMonstersExtraZoneCount() > 0) return false;
        if (Util.IsTurn1OrMain2() && !Meluseek_searched)
        {
            AI.SelectPlace(Zones.z5);
            ss_other_monster = true;
            return true;
        }
        return false;
    }

    public bool Linkuriboh_eff()
    {
        if (Util.ChainContainsCard(CardId.Linkuriboh)) return false;
        if (Util.ChainContainsCard(CardId.Multifaker)) return false;
        if (Duel.Player == 1)
        {
            if (Card.Location == CardLocation.Grave)
            {
                AI.SelectCard(new[] { CardId.Meluseek });
                ss_other_monster = true;
                return true;
            }
            else
            {
                if (Card.IsDisabled() && !Enemy.HasInSpellZone(82732705, true)) return false;
                ClientCard enemy_card = Enemy.BattlingMonster;
                if (enemy_card == null) return false;
                ClientCard self_card = Bot.BattlingMonster;
                if (self_card == null) return (!enemy_card.IsCode(CardId.Hayate));
                return (enemy_card.Attack > self_card.GetDefensePower());
            }
        }
        else
        {
            if (!summoned && !Bot.HasInHand(CardId.Marionetter) && !Meluseek_searched && (Duel.Phase == DuelPhase.Main1 || Duel.Phase == DuelPhase.Main2))
            {
                AI.SelectCard(new[] { CardId.Meluseek });
                ss_other_monster = true;
                AI.SelectPlace(Zones.z0 | Zones.z4);
                return true;
            }
            else if (Util.IsTurn1OrMain2())
            {
                AI.SelectCard(new[] { CardId.Meluseek });
                ss_other_monster = true;
                AI.SelectPlace(Zones.z0 | Zones.z4);
                return true;
            }
            else if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
            {
                if (Duel.Player != 0 || attacked_Meluseek.Count == 0 || Enemy.GetMonsterCount() > 0) return false;
                foreach (ClientCard card in attacked_Meluseek)
                {
                    if (card != null && card.Location == CardLocation.MonsterZone)
                    {
                        ss_other_monster = true;
                        AI.SelectPlace(Zones.z0 | Zones.z4);
                        return true;
                    }
                }
            }
        }
        return false;
    }

    public bool Hexstia_ss()
    {
        List<ClientCard> targets = [];
        List<ClientCard> list = Bot.GetMonsters();
        list.Sort(CardContainer.CompareCardAttack);
        //list.Reverse();
        bool Meluseek_selected = false;
        bool Silquitous_selected = false;
        bool Hexstia_selected = false;
        int altergeist_count = 0;
        foreach (ClientCard card in list)
        {
            if (isAltergeist(card)) altergeist_count++;
            if (card.IsCode(CardId.Meluseek) && targets.Count < 2 && card.IsFaceup())
            {
                if ((!Meluseek_searched || !Meluseek_selected) && (!summoned || Duel.Phase == DuelPhase.Main2))
                {
                    Meluseek_selected = true;
                    targets.Add(card);
                }
            }
            else if (card.IsCode(CardId.Silquitous) && targets.Count < 2 && card.IsFaceup() && !Bot.HasInGraveyard(CardId.Silquitous))
            {
                if (!Silquitous_recycled || !Silquitous_selected)
                {
                    Silquitous_selected = true;
                    targets.Add(card);
                }
            }
            else if (card.IsCode(CardId.Hexstia) && targets.Count < 2 && card.IsFaceup())
            {
                if ((!Hexstia_searched || !Hexstia_selected) && !summoned && !Bot.HasInHand(CardId.Marionetter) && Bot.HasInDeck(CardId.Marionetter))
                {
                    Hexstia_selected = true;
                    targets.Add(card);
                }
            }
            else if (isAltergeist(card) && targets.Count < 2 && card.IsFaceup()) targets.Add(card);
            else if (card.IsCode(CardId.Silquitous) && targets.Count < 2 && card.IsFaceup())
            {
                if (!Silquitous_recycled || !Silquitous_selected)
                {
                    Silquitous_selected = true;
                    targets.Add(card);
                }
            }
        }
        if (targets.Count >= 2)
        {
            if (Duel.Phase < DuelPhase.Main2)
            {
                if (GetTotalATK(targets) >= 1500 && (summoned || (!Meluseek_selected && !Hexstia_selected))) return false;
            }
            bool can_have_Multifaker = (Bot.HasInHand(CardId.Multifaker)
                || (Bot.HasInDeck(CardId.Multifaker)
                    && ((Meluseek_selected && !Meluseek_searched)
                        || (Hexstia_selected && !Hexstia_searched))));
            if (can_have_Multifaker && Multifaker_can_ss()) altergeist_count++;
            if (Bot.HasInHandOrInSpellZone(CardId.Manifestation)) altergeist_count++;
            Logger.DebugWriteLine("Multifaker_ss_check: count = " + altergeist_count.ToString());
            if (altergeist_count <= 2) return false;
            AI.SelectMaterials(targets);
            return true;
        }
        return false;
    }
}
