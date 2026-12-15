namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public void SelectXyzMaterial(int num = 2, bool needExosister = false)
    {
        List<ClientCard> materialList = Bot.GetMonsters().Where(card => CheckAbleForXyz(card)).ToList();
        if (materialList?.Count() < num)
        {
            return;
        }
        if (needExosister && !materialList.Any(card => card.HasSetcode(SetcodeExosister)))
        {
            return;
        }
        List<ClientCard> selectedList = new List<ClientCard>();

        // if needed, select exosister with less atk first
        if (needExosister)
        {
            List<ClientCard> exosisterList = materialList.Where(card => card.HasSetcode(SetcodeExosister)).ToList();
            exosisterList.Sort(CardContainer.CompareCardAttack);
            ClientCard firstSelect = exosisterList[0];
            selectedList.Add(firstSelect);
            materialList.Remove(firstSelect);
        }

        // select non-exosister or effecte used's exosister first
        // never use martha first
        List<ClientCard> sortMaterialList = materialList.Where(card =>
            (card?.Data != null && !card.HasSetcode(SetcodeExosister)) || (exosisterTransformEffectList.Contains(card.Id) && card.Id != CardId.ExosisterMartha)).ToList();
        sortMaterialList.Sort(CardContainer.CompareCardAttack);
        foreach (ClientCard card in sortMaterialList)
        {
            selectedList.Add(card);
            if (selectedList.Count() >= num)
            {
                AI.SelectMaterials(selectedList);
                return;
            }
        }

        List<ClientCard> valuableMaterialList = materialList.Where(card => card.Id == CardId.ExosisterMartha || !exosisterTransformEffectList.Contains(card.Id)).ToList();
        valuableMaterialList.Sort(CardContainer.CompareCardAttack);
        foreach (ClientCard card in valuableMaterialList)
        {
            selectedList.Add(card);
            if (selectedList.Count() >= num)
            {
                AI.SelectMaterials(selectedList);
                return;
            }
        }
    }

    public void SelectDetachMaterial(ClientCard activateCard)
    {
        // TODO
        AI.SelectCard(0);
    }
}
