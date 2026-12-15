namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool IsMarchHarePartner(ClientCard card) =>
        card.HasSetcode(SetCode.Maliss) && !card.IsCode(CardId.Maliss_March_Hare);

    private IList<ClientCard> SelectMarchHarePartner(CardSelectionPrompt prompt) =>
        SelectFirstGroup(prompt,
            c => IsMarchHarePartner(c) && Count.CheckCardRemoved(c.Id) && Count.CheckCard(c.Id),
            c => IsMarchHarePartner(c) && Count.CheckCardRemoved(c.Id));

    private bool CanUseWizard()
    {
        if (Bot.Hand.Count == 0) return false;
        if (Bot.Graveyard.Any(c => c.HasRace(CardRace.Cyberse))) return true;
        if (Bot.HasInExtra(CardId.Link_Decoder) && Bot.GetMonsters().Any(c => c.Level <= 4 && c.HasRace(CardRace.Cyberse))
            && Count.CheckCard(CardId.Dimension_Shifter)) return true;

        return Bot.HasInExtra(CardId.Haggard_Lizardose) && !Count.CheckCard(CardId.Dimension_Shifter)
            && Count.CheckCard(CardId.Artifact_Lancea)
            && Bot.GetMonsters().Where(c => c.IsFaceup() && (!c.HasType(CardType.Link) || c.LinkCount < 2))
                .DistinctBy(c => c.Id).Count() >= 2;
    }

    private IList<ClientCard> SelectBackupSearch(CardSelectionPrompt prompt)
    {
        if (prompt.Cards.Any(c => c.IsCode(CardId.Wizard_Ignister)) && CanUseWizard())
            return SelectFirstGroup(prompt, c => c.IsCode(CardId.Wizard_Ignister));
        if (Bot.HasInHand(CardId.Maliss_March_Hare))
        {
            if (SelectMarchHarePartner(prompt) is { } partner) return partner;
        }
        else if (prompt.Cards.Any(c => c.IsCode(CardId.Maliss_March_Hare)))
            return SelectFirstGroup(prompt, c => c.IsCode(CardId.Maliss_March_Hare));

        return SelectFirstGroup(prompt, c => c.HasSetcode(SetCode.Maliss));
    }

    private IList<ClientCard> SelectBackupDiscard(CardSelectionPrompt prompt)
    {
        if (Bot.HasInHand(CardId.Maliss_March_Hare) && !Bot.Graveyard.Any(c => c.HasSetcode(SetCode.Maliss)))
        {
            if (SelectMarchHarePartner(prompt) is { } partner) return partner;
            if (SelectFirstGroup(prompt, IsMarchHarePartner) is { } spare) return spare;
            if (prompt.Cards.Count(c => c.IsCode(CardId.Maliss_March_Hare)) > 1)
                return SelectFirstGroup(prompt, c => c.IsCode(CardId.Maliss_March_Hare));
        }
        return SelectFirstGroup(prompt, c => TrashCards(c.Id, CardLocation.Hand),
            c => !c.HasType(CardType.Monster), c => !c.HasRace(CardRace.Cyberse));
    }

    private bool TrashCards(int code, CardLocation loc)
    {
        if (loc == CardLocation.Grave)
        {
            List<int> list = new List<int>{
                CardId.MaxxG,
                CardId.Artifact_Lancea,
                CardId.Dimension_Shifter,
                CardId.Mulcharmy_Fuwalos,
                CardId.Infinite_Impermanence,
                CardId.Dominus_Impulse,
                CardId.AshBlossom,
                CardId.CalledbytheGrave,
                CardId.Gold_Sarcophagus,

            };
            return list.Contains(code);
        }
        else if (loc == CardLocation.Hand)
        {
            if (Bot.GetFieldCount() > 0 && code == CardId.Mulcharmy_Fuwalos)
                return true;
            if (Bot.Graveyard.Count > 0 && code == CardId.Dimension_Shifter)
                return true;
        }
        return false;
    }
}
