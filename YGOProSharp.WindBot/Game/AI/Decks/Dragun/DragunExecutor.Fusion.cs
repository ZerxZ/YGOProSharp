namespace WindBot.Game.AI.Decks;

internal partial class DragunExecutor
{
    private bool DragunofRedEyesCounter()
    {
        if (ActivateDescription != -1 && ActivateDescription != Util.GetStringId(CardId.DragunofRedEyes, 1))
            return false;
        if (Duel.LastChainPlayer != 1)
            return false;
        AI.SelectCard(new[] {
            CardId.RedEyesWyvern,
            CardId.MechaPhantomBeastOLion
        });
        return true;
    }

    private bool DragunofRedEyesDestroy()
    {
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.DragunofRedEyes, 1))
            return false;
        var target = Util.GetBestEnemyMonster();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool ThousandEyesRestrictEffect()
    {
        var target = Util.GetBestEnemyMonster();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool RedEyesInsightEffect()
    {
        if (Bot.HasInHand(CardId.RedEyesFusion))
            return false;
        if (!Bot.HasInDeck(CardId.RedEyesWyvern) && Bot.GetCardCountInDeck(CardId.RedEyesBDragon) == 1 && !Bot.HasInHand(CardId.RedEyesBDragon))
            return false;
        AI.SelectCard(CardId.RedEyesWyvern);
        return true;
    }

    private bool RedEyesFusionEffect()
    {
        if (Bot.HasInMonstersZone(new[] { CardId.DragunofRedEyes, CardId.RedEyesBDragon }))
        { // 避免将视为真红眼黑龙的龙骑士当作融合素材。
            if (Util.GetBotAvailZonesFromExtraDeck() == 0)
                return false;
            if (!Bot.HasInDeck(CardId.RedEyesBDragon) && !Bot.HasInHand(CardId.RedEyesBDragon))
                return false;
        }
        AI.SelectMaterials(CardLocation.Deck);
        RedEyesFusionUsed = true;
        return true;
    }

    private bool MagicalizedFusionEffect()
    {
        if (Bot.HasInMonstersZone(new[] { CardId.DragunofRedEyes, CardId.RedEyesBDragon }))
        { // 避免将视为真红眼黑龙的龙骑士当作融合素材。
            if (Util.GetBotAvailZonesFromExtraDeck() == 0)
                return false;
            if (!HasDragonInGraveyard())
                return false;
        }
        AI.SelectMaterials(CardLocation.Grave);
        return true;
    }

    private bool PredaplantVerteAnacondaEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == Util.GetStringId(CardId.PredaplantVerteAnaconda, 0))
            return false;
        if (Bot.LifePoints <= 2000) return false;
        AI.SelectCard(CardId.RedEyesFusion);
        AI.SelectMaterials(CardLocation.Deck);
        return true;
    }
}
