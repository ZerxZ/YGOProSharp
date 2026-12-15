namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool SP_Maliss_Red_Ransom()
    {
        bool hasLink2AndMaliss = Bot.GetMonsters().Any(card => card.IsFaceup()
            && card.HasType(CardType.Link) && card.LinkCount == 2)
            && Bot.GetMonsters().Any(card => card.IsFaceup()
                && !card.HasType(CardType.Link) && card.HasSetcode(SetCode.Maliss));
        bool shouldUseFallbackRoute = !Count.CheckCard(CardId.Dimension_Shifter)
            && Count.CheckCard(CardId.Artifact_Lancea)
            && !(Bot.HasInExtra(new int[] { CardId.Cyberse_Wicckid, CardId.Splash_Mage })
                && Bot.Graveyard.Any(card => card.HasRace(CardRace.Cyberse)))
            && !(Bot.HasInExtra(CardId.Haggard_Lizardose)
                && Bot.Graveyard.Any(card => card.HasSetcode(SetCode.Maliss)
                    && card.HasType(CardType.Monster) && Count.CheckCardRemoved(card.Id)));
        if (!hasLink2AndMaliss && !shouldUseFallbackRoute) return false;

        List<ClientCard> preferredMaterials = Bot.GetFaceupMonsters()
            .Where(card => card.HasType(CardType.Link) && card.LinkCount == 2)
            .ToList();
        preferredMaterials.AddRange(Bot.GetFaceupMonsters().Where(card => card.LinkCount < 2
            && card.HasSetcode(SetCode.Maliss) && !preferredMaterials.Contains(card)));
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(preferredMaterials, 3, 2, 3)
            .FirstOrDefault(list => list.Any(card => card.HasSetcode(SetCode.Maliss)));
        if (selectedMaterials == null)
        {
            // Keep the old LINK-2-plus-Maliss preference, then allow other one-value
            // monsters when the legal fallback route needs three physical materials.
            List<ClientCard> fallbackMaterials = new List<ClientCard>(preferredMaterials);
            fallbackMaterials.AddRange(Bot.GetFaceupMonsters()
                .Where(card => card.HasType(CardType.Monster) && !fallbackMaterials.Contains(card)));
            selectedMaterials = Util.GetLinkMaterials(fallbackMaterials, 3, 2, 3)
                .FirstOrDefault(list => list.Any(card => card.HasSetcode(SetCode.Maliss)));
        }
        if (selectedMaterials == null) return false;
        AI.SelectMaterials(selectedMaterials);
        return true;
    }

    private bool Effect_Maliss_Link()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Card.IsCode(CardId.Maliss_White_Binder))
            {
                if (ActivateDescription == Util.GetStringId(Card.Id, 1))
                {
                    Count.AddCard(Card.Id);
                    return true;
                }
                else if (!Bot.Graveyard.Any(i => i.HasSetcode(SetCode.Maliss) && Count.CheckCardRemoved(i.Id))
                    && Enemy.Graveyard.Count() < 3)
                {
                    Count.AddCard(Card.Id);
                    return true;
                }
            }
            Count.AddCard(Card.Id);
            return true;
        }
        else
            return Effect_Maliss_Removed(900);
    }

    private bool Effect_Maliss_in_the_Mirror()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == Util.GetStringId(CardId.Maliss_in_the_Mirror, 0))
        {
            ClientCard LastChainCard = Util.GetLastChainCard();
            if (Duel.Player == 1 && LastChainCard != null && LastChainCard.Controller == 1 && LastChainCard.Location == CardLocation.MonsterZone)
            {
                AI.SelectCard(LastChainCard);
                return true;
            }
            return false;
        }
        else
            return Effect_Maliss_Removed(0);
    }

    private bool SP_Maliss_Hearts_Crypter()
    {
        List<ClientCard> faceupMonsters = Bot.GetFaceupMonsters();
        int link1OrNonLinkCount = faceupMonsters.Count(card => !card.HasType(CardType.Link) || card.LinkCount < 2);
        int link2OrLowerCount = faceupMonsters.Count(card => !card.HasType(CardType.Link) || card.LinkCount <= 2);
        bool hasLink2 = faceupMonsters.Any(card => card.HasType(CardType.Link) && card.LinkCount == 2);
        bool isUnderDimensionShifter = !Count.CheckCard(CardId.Dimension_Shifter)
            && Count.CheckCard(CardId.Artifact_Lancea);
        bool shouldUseLinkDecoder = !isUnderDimensionShifter
            && Bot.HasInMonstersZone(CardId.Link_Decoder) && link2OrLowerCount > 2;
        List<ClientCard> candidates = faceupMonsters
            .Where(card => !card.HasType(CardType.Link) || card.LinkCount <= 2)
            .OrderBy(card => card.HasType(CardType.Link) ? (card.LinkCount >= 2 ? 2 : 1) : 0)
            .ThenBy(card => card.Attack)
            .ToList();
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(candidates, 3, 3, 3)
            .FirstOrDefault(list => list.Any(card => card.HasSetcode(SetCode.Maliss))
                && (!shouldUseLinkDecoder || list.Any(card => card.IsCode(CardId.Link_Decoder))));
        if (selectedMaterials == null) return false;
        if (isUnderDimensionShifter)
        {
            if (Bot.HasInExtra(CardId.Maliss_Red_Ransom)
                || link1OrNonLinkCount < (hasLink2 ? 1 : 3))
                return false;
            AI.SelectMaterials(selectedMaterials);
            return true;
        }
        if (shouldUseLinkDecoder || link2OrLowerCount > 4)
        {
            AI.SelectMaterials(selectedMaterials);
            return true;
        }
        return false;
    }

    private bool SP_Maliss_White_Binder()
    {
        if (Bot.GetMonsters().Any(i => i.HasSetcode(SetCode.Maliss) && i.LinkCount == 3 && Count.CheckCardRemoved(i.Id)))
        {
            List<ClientCard> candidates = Bot.GetFaceupMonsters()
                .Where(i => (Count.CheckCardRemoved(i.Id) && i.HasSetcode(SetCode.Maliss)) || i.LinkCount < 3)
                .ToList();
            List<ClientCard> selectedMaterials = Util.GetLinkMaterials(candidates, 3, 2, 3)
                .FirstOrDefault(list => list.Any(i => i.HasSetcode(SetCode.Maliss)
                    && i.LinkCount == 3 && Count.CheckCardRemoved(i.Id)));
            if (selectedMaterials == null) return false;
            AI.SelectMaterials(selectedMaterials);
            return true;
        }
        return false;
    }

    private bool Effect_Maliss_Hearts_Crypter()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Enemy.GetMonsters().Count(i => !i.IsShouldNotBeTarget()) + Enemy.GetSpells().Count(i => !i.IsShouldNotBeTarget() && (i.HasType(CardType.Field | CardType.Continuous | CardType.Equip) || i.IsFacedown())) > 0 && Duel.LastChainPlayer != 0)
            {
                Count.AddCard(Card.Id);
                return true;
            }
            return false;
        }
        else
            return Effect_Maliss_Removed(900);
    }
}
