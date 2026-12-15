namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool MagicianNavigationset()
    {
        if (Bot.GetHandCount() > 6) return true;
        if (Bot.HasInSpellZone(CardId.LllusionMagic)) return true;
        if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInSpellZone(CardId.MagicianNavigation))
            return true;
        return false;
    }

    private bool MagicianNavigationeff()
    {
        if (Card.Location == CardLocation.Grave && Duel.LastChainPlayer == 1)
        {
            var spell = Enemy.GetSpells().FirstOrDefault(c => c == Util.GetLastChainCard());
            if (spell != null)
            {
                AI.SelectCard(new List<ClientCard> { spell });
                return true;
            }
        }

        if (Util.IsChainTarget(Card)) return SelectNavigationSummons(requireUnique: true);
        if (DefaultOnBecomeTarget() && !HasFaceUpSoul()) return SelectNavigationSummons(requireUnique: false);
        if (Card.Location != CardLocation.SpellZone) return false;

        bool summonNow = Duel.Player == 0 && !maxxc_used && Bot.HasInHand(CardId.DarkMagician);
        bool lastChance = Enemy.GetFieldCount() > 0 && (Duel.Phase == DuelPhase.BattleStart || Duel.Phase == DuelPhase.End)
            && !maxxc_used;
        return (summonNow || CanInterruptWithCircle() || lastChance) && SelectNavigationSummons(requireUnique: true);
    }

    private bool HasFaceUpSoul() => Bot.GetSpells().Any(c => c.IsCode(CardId.EternalSoul) && c.IsFaceup());

    private bool SelectNavigationSummons(bool requireUnique)
    {
        AI.SelectPlace(Zones.z0 | Zones.z4);
        AI.SelectCard(CardId.DarkMagician);
        AI.SelectNextCard(CardId.ApprenticeLllusionMagician, CardId.DarkMagician, CardId.MagicianOfLllusion);
        magician_sp = true;
        return !requireUnique || UniqueFaceupSpell();
    }

    private bool DarkMagicalCircleeff()
    {
        if (Card.Location == CardLocation.Hand)
        {
            //AI.SelectPlace(Zones.z2, 2);
            if (Bot.LifePoints <= 4000)
                return true;
            return UniqueFaceupSpell();
        }
        else
        {
            if (magician_sp)
            {
                AI.SelectCard(Util.GetBestEnemyCard(false, true));
                if (Util.GetBestEnemyCard(false, true) != null)
                    Logger.DebugWriteLine("*************SelectCard= " + Util.GetBestEnemyCard(false, true).Id);
                magician_sp = false;
            }
        }
        return true;
    }

    private bool DarkMagicAttackeff()
    {
        //AI.SelectPlace(Zones.z1, 2);
        return DefaultHarpiesFeatherDusterFirst();
    }

    private bool DarkMagicInheritanceeff()
    {
        if (lockbird_used) return false;
        IList<ClientCard> grave = Bot.Graveyard;
        IList<ClientCard> spell = new List<ClientCard>();
        int count = 0;
        foreach (ClientCard check in grave)
        {
            if (Card.HasType(CardType.Spell))
            {
                spell.Add(check);
                count++;
            }
        }
        if (count >= 2)
        {
            //AI.SelectPlace(Zones.z2, 2);
            AI.SelectCard(spell);
            if (Bot.HasInHandOrInSpellZone(CardId.EternalSoul) && Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
                if (Bot.GetCardCountInDeck(CardId.DarkMagician) >= 2 && !Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.LllusionMagic))
                {
                    AI.SelectNextCard(CardId.LllusionMagic);
                    return true;
                }

            if (Bot.HasInHand(CardId.ApprenticeLllusionMagician) &&
              (!Bot.HasInHandOrInSpellZone(CardId.EternalSoul) || !Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation)))
            {
                AI.SelectNextCard(CardId.MagicianNavigation);
                return true;
            }
            if (Bot.HasInHandOrInSpellZone(CardId.EternalSoul) && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.DarkMagician) &&
                !Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.LllusionMagic))
            {
                AI.SelectNextCard(CardId.LllusionMagic);
                return true;
            }

            if (Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation) &&
                !Bot.HasInHand(CardId.DarkMagician) &&
                !Bot.HasInHandOrInSpellZone(CardId.EternalSoul) &&
                Bot.HasInDeck(CardId.LllusionMagic))
            {
                AI.SelectNextCard(CardId.LllusionMagic);
                return true;
            }

            if ((Bot.HasInHandOrInSpellZone(CardId.EternalSoul) || Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation)) &&
                !Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
            {
                AI.SelectNextCard(CardId.DarkMagicalCircle);
                return true;
            }
            if (Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle))
            {
                if (Bot.HasInGraveyard(CardId.MagicianNavigation))
                {
                    AI.SelectNextCard(CardId.EternalSoul, CardId.MagicianNavigation, CardId.DarkMagicalCircle);
                }
                else
                    AI.SelectNextCard(CardId.EternalSoul, CardId.MagicianNavigation, CardId.DarkMagicalCircle);
                return true;
            }
            if (Bot.HasInGraveyard(CardId.MagicianNavigation))
            {
                AI.SelectNextCard(CardId.EternalSoul, CardId.DarkMagicalCircle, CardId.MagicianNavigation);
            }
            else
                AI.SelectNextCard(CardId.MagicianNavigation, CardId.DarkMagicalCircle, CardId.EternalSoul);
            return true;
        }
        return false;
    }
}
