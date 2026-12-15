namespace WindBot.Game.AI.Decks;

public partial class AlbazExecutor
{
    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        var prompt = new CardSelectionPrompt(cards, min, max, hint, cancelable);
        var link = Duel.GetCurrentSolvingChainInfo();
        if (link == null) return SelectFallback(prompt);
        if (link.ActivatePlayer == 1 && link.IsActivateCode(_CardId.EvenlyMatched))
            return SelectForEvenlyMatched(cards, min, max);
        if (hint == HintMsg.AddToHand && SelectSearchTarget(link, cards, min, max) is { } search)
            return search;

        // 只有未命中规则时才走通用选卡。效果明确返回 null 时，保留原执行器的取消或预选行为。
        return link.ActivateId switch
        {
            CardId.TheBystialLubellion => SelectForTheBystialLubellion(prompt),
            CardId.FallenOfAlbaz or CardId.FallenOfAlbaz + 1 => SelectForFallenOfAlbaz(prompt),
            CardId.GuidingQuemTheVirtuous => SelectForGuidingQuemTheVirtuous(prompt),
            CardId.BlazingCartesiaTheVirtuous or CardId.BlazingCartesiaTheVirtuous + 1 => SelectForBlazingCartesiaTheVirtuous(prompt),
            CardId.NadirServant => SelectForNadirServant(prompt),
            CardId.FusionDeployment => SelectForFusionDeployment(prompt),
            CardId.BrandedInWhite => SelectForBrandedInWhite(prompt),
            CardId.BrandedFusion => SelectForBrandedFusion(prompt),
            CardId.GoldSarcophagus => SelectForGoldSarcophagus(prompt),
            CardId.FoolishBurial or CardId.FoolishBurial + 1 => SelectForFoolishBurial(prompt),
            CardId.BrandedInHighSpirits => SelectForBrandedInHighSpirits(prompt),
            CardId.BrandedOpening => SelectForBrandedOpening(prompt),
            CardId.BrandedInRed => SelectForBrandedInRed(prompt),
            CardId.BrightestBlazingBrandedKing => SelectForBrightestBlazingBrandedKing(prompt),
            CardId.BrandedRetribution => SelectForBrandedRetribution(prompt),
            CardId.GuardianChimera => SelectForGuardianChimera(prompt),
            CardId.AlbionTheSanctifireDragon => SelectForAlbionTheSanctifireDragon(prompt),
            CardId.MirrorjadeTheIcebladeDragon => SelectForMirrorjadeTheIcebladeDragon(prompt),
            CardId.LubellionTheSearingDragon => SelectForLubellionTheSearingDragon(prompt),
            CardId.GranguignolTheDuskDragon => SelectForGranguignolTheDuskDragon(prompt),
            CardId.DespianQuaeritis => SelectForDespianQuaeritis(prompt),
            CardId.SprindTheIrondashDragon => SelectForSprindTheIrondashDragon(prompt),
            CardId.TitanikladTheAshDragon => SelectForTitanikladTheAshDragon(prompt),
            CardId.RindbrummTheStrikingDragon => SelectForRindbrummTheStrikingDragon(prompt),
            CardId.AlbionTheBrandedDragon => SelectForAlbionTheBrandedDragon(prompt),
            CardId.DespianLuluwalilith => SelectForDespianLuluwalilith(prompt),
            _ => SelectFallback(prompt)
        };
    }
}
