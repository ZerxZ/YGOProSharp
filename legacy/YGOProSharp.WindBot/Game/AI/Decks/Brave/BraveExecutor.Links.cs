namespace WindBot.Game.AI.Decks;

internal partial class BraveExecutor
{
    private bool SalamangreatAlmirajSummonFirst() => UseNormalSummonForAlmiraj(CardId.Sangan);

    private bool SalamangreatAlmirajSummon() =>
        !PhoenixNotAvail() && UseNormalSummonForAlmiraj(CardId.MechaPhantomBeastOLion, CardId.JetSynchron);

    private bool UseNormalSummonForAlmiraj(params int[] materials)
    {
        if (!Bot.GetMonsters().Any(card => card.IsCode(materials) && !card.IsSpecialSummoned))
            return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool LinkSpiderSummon()
    {
        if (PhoenixNotAvail())
            return false;
        List<int> materials = new List<int>{
            CardId.MechaPhantomBeastToken
        };
        if (!Bot.HasInMonstersZone(CardId.BraveToken) || !Bot.HasInMonstersZone(CardId.WanderingGryphonRider))
        {
            materials.Add(CardId.BraveToken);
        }
        if (Bot.GetMonsters().Any(card => card.IsCode(CardId.PrimalBeingToken) && card.Attack <= 4000))
        {
            materials.Add(CardId.PrimalBeingToken);
        }
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(materials)) == 0)
            return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool NeedMonster()
    {
        if (Bot.HasInMonstersZone(CardId.PredaplantVerteAnaconda, true) || PhoenixNotAvail())
            return false;
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.Level >= 8) > 0)
            return false;
        if (Bot.GetMonsterCount() == 0 && Bot.Hand.GetMatchingCardsCount(card => card.Level <= 4) == 0)
            return false;
        if (Bot.GetMonsterCount() >= 2)
            return false;

        return true;
    }

    private bool SummonForMaterial()
    {
        if (Bot.HasInMonstersZone(CardId.PredaplantVerteAnaconda, true) || !Bot.HasInExtra(CardId.PredaplantVerteAnaconda))
            return false;
        if (Bot.MonsterZone.GetMatchingCardsCount(card => (card.HasType(CardType.Effect) || card.IsTuner()) && card.Level < 8) == 1)
            return true;
        return false;
    }
}
