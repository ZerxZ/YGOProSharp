namespace WindBot.Game.AI.Decks;

internal partial class DragunExecutor
{
    private bool SalamangreatAlmirajSummon()
    {
        int[] materials = new[] {
            CardId.Sangan,
            CardId.MechaPhantomBeastOLion
        };
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(materials) && !card.IsSpecialSummoned) == 0)
            return false;
        AI.SelectMaterials(materials);
        return true;
    }

    private bool HasDragonInGraveyard() => Bot.Graveyard.Any(c => c.HasRace(CardRace.Dragon));

    private bool NeedsVerte() => !Bot.HasInMonstersZone(CardId.PredaplantVerteAnaconda, true)
        && Bot.HasInExtra(CardId.PredaplantVerteAnaconda);

    private bool ImdukTheWorldChaliceDragonSummon()
    {
        // 墓地缺少龙族融合素材时才把通常怪兽转成伊姆杜克。
        if (!NeedsVerte() || HasDragonInGraveyard()) return false;
        if (Bot.GetMonsterCount() == 1 && !Bot.Hand.Any(c => c.IsMonster() && c.Level <= 4) && !Util.IsTurn1OrMain2())
            return false;
        return Bot.GetMonsterCount() < 2 || !Bot.GetMonsters().Any(c => c.Level >= 8);
    }

    private bool LinkSpiderSummon()
    {
        if (!Bot.HasInMonstersZone(CardId.MechaPhantomBeastOLionToken))
            return false;
        AI.SelectMaterials(CardId.MechaPhantomBeastOLionToken);
        return true;
    }

    private bool PredaplantVerteAnacondaSummon()
    {
        if (Bot.HasInMonstersZone(CardId.PredaplantVerteAnaconda, true))
            return false;
        if (Bot.LifePoints <= 2000) return false;

        int[] materials = new[] {
            CardId.ImdukTheWorldChaliceDragon,
            CardId.Sangan,
            CardId.TourGuideFromTheUnderworld,
            CardId.CrusadiaArboria,
            CardId.MechaPhantomBeastOLion,
            CardId.MagiciansSouls,
            CardId.SalamangreatAlmiraj,
            CardId.LinkSpider,
            CardId.ThousandEyesRestrict,
            CardId.AshBlossomJoyousSpring,
            CardId.MaxxC,
            CardId.RedEyesWyvern,
            CardId.CrystronHalqifibrax
        };
        return SelectLinkMaterials(materials);
    }

    private bool SelectLinkMaterials(int[] priority)
    {
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(priority)) < 2) return false;
        AI.SelectMaterials(priority);
        return true;
    }

    private bool CrystronNeedlefiberSummon()
    {
        if (Bot.HasInMonstersZone(CardId.PredaplantVerteAnaconda, true))
            return false;

        int[] materials = new[] {
            CardId.CrusadiaArboria,
            CardId.MechaPhantomBeastOLion,
            CardId.AshBlossomJoyousSpring,
            CardId.SeaMonsterofTheseus,
            CardId.MechaPhantomBeastOLionToken,
            CardId.DarkMagician,
            CardId.ImdukTheWorldChaliceDragon,
            CardId.Sangan,
            CardId.TourGuideFromTheUnderworld,
            CardId.MagiciansSouls,
            CardId.SalamangreatAlmiraj,
            CardId.LinkSpider,
            CardId.ThousandEyesRestrict,
            CardId.MaxxC,
            CardId.RedEyesWyvern
        };
        return SelectLinkMaterials(materials);
    }

    private bool CrystronNeedlefiberEffect()
    {
        if (Duel.Player == 0) AI.SelectCard(CardId.MechaPhantomBeastOLion);
        return true;
    }
}
