namespace WindBot.Game.AI.Decks;

internal partial class WitchcraftExecutor
{
    // activate of Masterpiece
    public bool MasterpieceActivate()
    {
        // search effect
        if (Card.Location == CardLocation.SpellZone)
        {
            if (NegatedCheck(true)) return false;
            // select randomly (TODO)
            IList<ClientCard> target_1 = Bot.Graveyard.GetMatchingCards(card => card.IsSpell() && Bot.HasInDeck(card.GetNonAltartCode()));
            IList<ClientCard> target_2 = Enemy.Graveyard.GetMatchingCards(card => card.IsSpell() && Bot.HasInDeck(card.GetNonAltartCode()));
            List<ClientCard> targets = target_1.Union(target_2).ToList();
            Util.ShuffleListInPlace(targets);
            AI.SelectCard(targets);
            return true;
        }

        // LightningStorm check
        if (Bot.HasInHandOrInSpellZone(_CardId.LightningStorm))
        {
            int faceup_count = Bot.SpellZone.GetMatchingCardsCount(card => card.IsFaceup());
            faceup_count += Bot.MonsterZone.GetMatchingCardsCount(card => card.IsFaceup());
            if (faceup_count == 0 && LightningStormActivate())
            {
                return false;
            }
        }

        var costs = MasterpieceBanishCosts();
        int summon = ChooseMasterpieceSummon(costs.Count);
        if (summon == 0) return false;
        AI.SelectNumber(witchcraft_level[summon]);
        AI.SelectCard(costs);
        AI.SelectNextCard(summon);
        return true;
    }

    private List<ClientCard> MasterpieceBanishCosts()
    {
        List<ClientCard> tobanish_spells = Bot.Graveyard.GetMatchingCards(card => card.IsSpell() && !card.HasSetcode(Witchcraft_setcode) && card.Id != CardId.MetalfoesFusion).ToList();
        Util.ShuffleListInPlace(tobanish_spells);
        if (Bot.HasInGraveyard(CardId.Patronus))
        {
            List<ClientCard> witchcraft_spells = Bot.Graveyard.GetMatchingCards(card => card.IsSpell() && card.HasSetcode(Witchcraft_setcode)).ToList();
            Util.ShuffleListInPlace(witchcraft_spells);
            tobanish_spells = witchcraft_spells.Union(tobanish_spells).ToList();
        }
        return tobanish_spells;
    }

    private int ChooseMasterpieceSummon(int maxLevel)
    {
        int[] users = [CardId.Haine, CardId.MadameVerre, CardId.Schmietta, CardId.Pittore, CardId.Potterie, CardId.Genni];
        int spare = CheckDiscardableSpellCount() - users.Count(id => Bot.HasInMonstersZone(id));
        bool stopDeckSummons = CheckShouldNoMoreSpSummon(CardLocation.Deck);
        bool Available(int id) => Bot.HasInDeck(id) && witchcraft_level[id] <= maxLevel;
        if (!stopDeckSummons && spare >= 1 && Duel.Player == 0)
        {
            int starter = SmallWitchcrafters.FirstOrDefault(id => !UseSSEffect.Contains(id) && Available(id));
            if (starter != 0) return starter;
        }
        if (!CheckShouldNoMoreSpSummon() && stopDeckSummons) return 0;
        return WitchcrafterFinisherOrder(false).FirstOrDefault(Available);
    }

    // activate of Patronus
    public bool PatronusActivate()
    {
        // activate immediately
        if (ActivateDescription == 94)
        {
            return true;
        }
        // search
        if (Card.Location == CardLocation.SpellZone)
        {
            if (NegatedCheck(true) || Duel.LastChainPlayer == 0) return false;
            // find lack of spells
            int lack_spells = 0;
            int[] spell_checklist = { CardId.WitchcrafterBystreet, CardId.Holiday, CardId.Creation, CardId.Draping, CardId.Scroll, CardId.Unveiling, CardId.Collaboration };
            foreach (int cardid in spell_checklist)
            {
                if (!Bot.HasInHandOrInSpellZone(cardid) && !Bot.HasInGraveyard(cardid))
                {
                    lack_spells = cardid;
                    break;
                }
            }

            // banish check
            List<int> banish_checklist = new List<int> { CardId.Haine, CardId.MadameVerre, CardId.GolemAruru, CardId.Schmietta, CardId.Pittore };
            if (lack_spells == 0)
            {
                List<int> new_list = new List<int> { CardId.Pittore, CardId.Genni, CardId.Schmietta, CardId.Potterie };
                banish_checklist = banish_checklist.Union(new_list).ToList();
            }
            else
            {
                List<int> new_list = new List<int> { CardId.Schmietta, CardId.Pittore, CardId.Genni, CardId.Potterie };
                banish_checklist = banish_checklist.Union(new_list).ToList();
            }
            foreach (int cardid in banish_checklist)
            {
                ClientCard target = Bot.Banished.GetFirstMatchingCard(card => card.Id == cardid);
                if (target != null)
                {
                    AI.SelectCard(target);
                    AI.SelectNextCard(lack_spells);
                    return true;
                }
            }
        }

        // recycle
        if (Card.Location == CardLocation.Grave)
        {
            if (Bot.HasInHandOrInSpellZoneOrInGraveyard(CardId.Masterpiece))
            {
                return false;
            }
            IList<ClientCard> targets = Bot.Banished.GetMatchingCards(card => card.IsSpell() && card.HasSetcode(Witchcraft_setcode));
            AI.SelectCard(targets);
            return true;
        }
        return false;
    }
}
