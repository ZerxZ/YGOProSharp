namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // activate of GolemAruru
    public bool GolemAruruActivate()
    {
        if (ActivateDescription == Util.GetStringId(CardId.GolemAruru, 2))
        {
            return true;
        }
        if (NegatedCheck()) return false;
        ClientCard targetcard = CheckProblematicCards(true);
        if (targetcard != null)
        {
            AI.SelectCard(targetcard);
            return true;
        }
        AI.SelectCard(CardId.Holiday, CardId.Creation, CardId.Draping, CardId.Scroll, CardId.WitchcrafterBystreet, CardId.Unveiling, CardId.Collaboration);
        return true;
    }

    // activate of MadameVerre
    public bool MadameVerreActivate()
    {
        if (NegatedCheck(true)) return false;
        // negate
        if (ActivateDescription == Util.GetStringId(CardId.MadameVerre, 1))
        {
            if (Card.IsDisabled()) return false;
            if (CheckLastChainNegated()) return false;

            // negate before activate
            if (Enemy.MonsterZone.GetFirstMatchingCard(card => card.IsMonsterShouldBeDisabledBeforeItUseEffect() && !card.IsDisabled()) != null)
            {
                SelectDiscardSpell();
                return true;
            }

            // chain check
            ClientCard LastChainCard = Util.GetLastChainCard();
            if ((LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.MonsterZone))
            {
                // negate monsters' activate
                SelectDiscardSpell();
                return true;
            }

            // negate battle related effect
            if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2)
            {
                if (Enemy.MonsterZone.GetFirstMatchingCard(card =>
                    card.IsMonsterDangerous() || (Duel.Player == 0) && card.IsMonsterInvincible()) != null)
                {
                    SelectDiscardSpell();
                    return true;
                }
            }

            return false;
        }
        // gain ATK
        else
        {
            ClientCard self_card = Bot.BattlingMonster;
            ClientCard enemy_card = Enemy.BattlingMonster;
            if (self_card != null && enemy_card != null)
            {
                int power_cangain = CheckPlusAttackforMadameVerre();
                int diff = enemy_card.GetDefensePower() - self_card.GetDefensePower();
                Logger.DebugWriteLine("power: " + power_cangain.ToString());
                Logger.DebugWriteLine("diff: " + diff.ToString());
                if (diff > 0)
                {
                    // avoid useless effect
                    if (self_card.IsDefense() && power_cangain < diff)
                    {
                        return false;
                    }
                    AI.SelectCard(Bot.Hand.GetMatchingCards(card => card.IsSpell()));
                    MadameVerreGainedATK = true;
                    return true;
                }
                else if (Enemy.GetMonsterCount() == 1 || (enemy_card.IsAttack() && Enemy.LifePoints <= diff + power_cangain))
                {
                    AI.SelectCard(Bot.Hand.GetMatchingCards(card => card.IsSpell()));
                    MadameVerreGainedATK = true;
                    return true;
                }
            }
        }
        return false;
    }

    // activate of Haine
    public bool HaineActivate()
    {
        if (NegatedCheck(true) || Duel.LastChainPlayer == 0) return false;
        var target = ChooseHaineTarget();
        if (target == null) return Duel.Player == 0 && Duel.Phase == DuelPhase.End && TryHaineEndPhase();
        SelectDiscardSpell();
        AI.SelectNextCard(target);
        return true;
    }

    private ClientCard ChooseHaineTarget()
    {
        var target = Enemy.MonsterZone.GetFloodgate(true)
            ?? Enemy.SpellZone.FirstOrDefault(c => c?.Data != null && c.IsFloodgate() && c.IsFaceup()
                && (!c.IsShouldNotBeTarget() || !Duel.ChainTargets.Contains(c)));
        if (target != null) return target;

        target = CheckProblematicCards(true, Duel.Phase <= DuelPhase.Main1 || Duel.Phase >= DuelPhase.Main2);
        if (target != null && (!target.HasSetcode(TimeLord_setcode) || target.IsDisabled())) return target;
        if (CheckLastChainNegated()) return null;

        var last = Util.GetLastChainCard();
        if (Duel.LastChainPlayer == 1 && last != null && !last.IsDisabled()
            && last.HasType(CardType.Continuous | CardType.Equip | CardType.Field)
            && last.Location is CardLocation.SpellZone or CardLocation.FieldZone) return last;

        bool modern = Duel.IsNewRule || Duel.IsNewRule2020;
        var left = Enemy.SpellZone[modern ? 0 : 6];
        var right = Enemy.SpellZone[modern ? 4 : 7];
        if (left == null || right == null || left.LScale == right.RScale) return null;
        return WindBotRuntime.Random.Next(2) == 1 ? left : right;
    }

    private bool TryHaineEndPhase()
    {
        int selected_cost = 0;
        // spare spell check
        int[] checklist = { CardId.Collaboration, CardId.Unveiling, CardId.Scroll, CardId.Holiday, CardId.Creation, CardId.Draping };
        foreach (int cardid in checklist)
        {
            if (!ActivatedCards.Contains(cardid) && Bot.HasInHand(cardid))
            {
                selected_cost = cardid;
                break;
            }
        }

        if (selected_cost == 0) return false;
        IList<ClientCard> target_1 = Enemy.SpellZone.GetMatchingCards(card => card.IsFaceup());
        IList<ClientCard> target_2 = Enemy.MonsterZone.GetMatchingCards(card => card.IsFaceup());
        List<ClientCard> targets = target_1.Union(target_2).ToList();
        if (targets.Count == 0)
        {
            return false;
        }
        // shuffle and select randomly
        Util.ShuffleListInPlace(targets);
        AI.SelectCard(selected_cost);
        AI.SelectNextCard(targets);
        return true;
    }
}
