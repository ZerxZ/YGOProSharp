namespace WindBot.Game.AI.Decks;

internal partial class ThunderDragonExecutor
{
    private bool ThunderDragonColossusEffect()
    {
        pendingSelections.Add(Select.DestroyReplace);
        return true;
    }

    private bool ThunderDragonColossusSummon_2()
    {
        if (handActivated && activate_ThunderDragonmatrix)
            return ThunderDragonColossusSummon();
        return false;
    }

    private bool ThunderDragonTitanEffect()
    {
        //if (Duel.CurrentChain.Count > 0)
        if (ActivateDescription == Util.GetStringId(CardId.ThunderDragonTitan, 0))
        {
            List<ClientCard> res = new List<ClientCard>();
            List<ClientCard> mcards = Enemy.GetMonsters();
            List<ClientCard> scards = Enemy.GetSpells();
            if (mcards.Count <= 0 && scards.Count <= 0) return false;
            if (Duel.CurrentChain.Count(card => card != null && card.Controller == 1) > 0)
            {
                foreach (var card in Duel.CurrentChain)
                {
                    if (card != null && card.Controller == 1 && (card.Location == CardLocation.MonsterZone || card.Location == CardLocation.SpellZone)
                        && !card.IsDisabled() && (card.HasType(CardType.Monster)
                        || card.HasType(CardType.Field) || card.HasType(CardType.Continuous)
                        || card.HasType(CardType.Equip)))
                    {
                        res.Add(card);
                    }
                }
            }
            mcards.Sort(CardContainer.CompareCardAttack);
            mcards.Reverse();
            res.AddRange(mcards);
            res.AddRange(scards);
            AI.SelectCard(res);
            return true;
        }
        else
        {
            pendingSelections.Add(Select.DestroyReplace);
            return true;
        }

    }

    private bool ThunderDragonColossusSummon()
    {
        ResetFlag();
        pendingSelections.Add(Select.ThunderDragonColossus);
        place_ThunderDragonColossus = true;
        return true;
    }

    private bool ThunderDragonFusionEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            if (Bot.Graveyard.Count(card => card != null && card.HasAttribute(CardAttribute.Dark)) > 0
                && Bot.Graveyard.Count(card => card != null && card.HasAttribute(CardAttribute.Light)) > 0
                && Bot.HasInDeck(CardId.TheChaosCreator))
                AI.SelectCard(CardId.TheChaosCreator);
            else if (Bot.HasInGraveyardOrInBanished(CardId.ThunderDragonroar) || Bot.HasInGraveyardOrInBanished(CardId.ThunderDragondark)
                     || Bot.HasInGraveyardOrInBanished(CardId.ThunderDragonlord) || Bot.HasInGraveyardOrInBanished(CardId.ThunderDragonmatrix)
                     || Bot.HasInGraveyardOrInBanished(CardId.NormalThunderDragon) && Bot.HasInDeck(CardId.ThunderDragonhawk))
                AI.SelectCard(CardId.ThunderDragonhawk);
            else if ((HasInZoneNoActivate(CardId.BystialDruiswurm, CardLocation.Hand) || HasInZoneNoActivate(CardId.BystialMagnamhut, CardLocation.Hand)
                    || HasInZoneNoActivate(CardId.WhiteDragonWyverburster, CardLocation.Hand) || HasInZoneNoActivate(CardId.BlackDragonCollapserpent, CardLocation.Hand)
                    || HasInZoneNoActivate(CardId.TheChaosCreator, CardLocation.Hand)) && Bot.HasInDeck(CardId.BatterymanSolar))
                AI.SelectCard(CardId.BatterymanSolar);
            else if (Bot.HasInMonstersZone(CardId.ThunderDragonTitan, true, false, true) && Bot.GetCardCountInDeck(CardId.NormalThunderDragon) > 1)
                AI.SelectCard(CardId.NormalThunderDragon);
            else if (!HasInZoneNoActivate(CardId.ThunderDragonroar, CardLocation.Deck))
                AI.SelectCard(CardId.ThunderDragonroar);
            else if (handActivated && Bot.HasInDeck(CardId.ThunderDragonlord))
                AI.SelectCard(CardId.ThunderDragonlord);
            else
                AI.SelectCard(CardId.TheChaosCreator, CardId.ThunderDragondark, CardId.ThunderDragonlord);
            return true;
        }
        else
        {
            if (Bot.GetMonstersInMainZone().Count > 4 && Bot.GetMonstersInMainZone().Count(card => card != null && !card.IsExtraCard() && card.HasSetcode(0x11c) && card.HasType(CardType.Monster) && card.IsFaceup()) <= 0) return false;
            List<ClientCard> cards = Bot.Graveyard.ToList();
            IList<ClientCard> banish = Bot.Banished;
            cards.AddRange(banish);
            if (Bot.HasInExtra(CardId.ThunderDragonColossus) && cards.GetCardCount(CardId.NormalThunderDragon) >= 1 &&
               cards.GetCardCount(CardId.NormalThunderDragon) + cards.Count(card => card != null && card.HasSetcode(0x11c) && card.HasType(CardType.Monster) && !card.IsCode(CardId.NormalThunderDragon)) > 1)
            {
                AI.SelectCard(CardId.ThunderDragonColossus, CardId.ThunderDragonTitan);
                return true;
            }
            else if (Bot.HasInExtra(CardId.ThunderDragonTitan) && cards.Count(card => card != null && card.HasSetcode(0x11c) && card.HasType(CardType.Monster)) >= 3)
            {
                AI.SelectCard(CardId.ThunderDragonColossus, CardId.ThunderDragonTitan);
                return true;
            }
            if (Card.Location == CardLocation.Hand)
            {
                AI.SelectPlace(SelectSTPlace(Card, true));
            }
            return false;
        }
    }
}
