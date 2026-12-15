namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    // 命中一个优先组后，缺少的张数仍按原候选顺序补齐，不能拼接下一组。
    private IList<ClientCard> SelectFirstGroup(CardSelectionPrompt prompt, params Func<ClientCard, bool>[] groups)
    {
        foreach (var group in groups)
        {
            var selected = prompt.Cards.Where(group).ToList();
            if (selected.Count > 0)
                return Util.CheckSelectCount(selected, prompt.Cards, prompt.Min, prompt.Max);
        }
        return null;
    }

    private IList<ClientCard> SelectUnusedCard(CardSelectionPrompt prompt, params int[] priority)
    {
        foreach (int id in priority)
        {
            if (Count.CheckCard(id) && prompt.Cards.Any(c => c.Id == id))
                return SelectFirstGroup(prompt, c => c.Id == id);
        }
        return null;
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (AI.HaveSelectedCards()) return null;
        ChainInfo chainInfo = Duel.GetCurrentSolvingChainInfo();
        ClientCard currentChainCard = Duel.GetCurrentChainCard();
        int solvingId = chainInfo != null && chainInfo.ActivatePlayer == 0
            ? chainInfo.ActivateId
            : currentChainCard != null && currentChainCard.Controller == 0 ? currentChainCard.Id : 0;

        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var selected = solvingId switch
        {
            CardId.Maliss_White_Rabbit => SelectUnusedCard(prompt, CardId.Maliss_TB_11, CardId.Maliss_GWC_06, CardId.Maliss_MTP_07),
            CardId.Maliss_in_Underground => SelectUndergroundBanish(prompt),
            CardId.Gold_Sarcophagus or CardId.Maliss_Dormouse => SelectStarterBanish(prompt, solvingId),
            CardId.Maliss_TB_11 or CardId.Maliss_MTP_07 => SelectTrapCard(prompt, solvingId),
            CardId.Splash_Mage or CardId.Haggard_Lizardose or CardId.Cyberse_Wicckid => SelectCyberseCard(prompt),
            CardId.Maliss_Red_Ransom => SelectRedRansomCard(prompt),
            CardId.Maliss_Chessy_Cat => SelectChessyCatCost(prompt),
            CardId.Maliss_White_Binder => SelectWhiteBinderCard(prompt),
            CardId.Maliss_March_Hare => SelectMarchHareCard(prompt),
            CardId.Maliss_in_the_Mirror => SelectMirrorCard(prompt),
            CardId.Maliss_GWC_06 => SelectGwcCard(prompt),
            CardId.Mereologic_Aggregator => SelectAggregatorTarget(prompt),
            CardId.Firewall_Darkfluid_Neo => SelectDarkfluidCost(prompt),
            CardId.Allied_Code_Talker_Ignister => SelectAlliedCodeTalkerCard(prompt),
            CardId.Backup_Ignister when hint == HintMsg.AddToHand => SelectBackupSearch(prompt),
            CardId.Backup_Ignister when hint == HintMsg.Discard => SelectBackupDiscard(prompt),
            CardId.Wizard_Ignister => SelectFirstGroup(prompt, c => c.HasSetcode(SetCode.Maliss)),
            CardId.Maliss_Hearts_Crypter when hint == HintMsg.Remove => SelectFirstGroup(prompt, c => c.Controller == 1),
            _ => null
        };
        return selected ?? base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
