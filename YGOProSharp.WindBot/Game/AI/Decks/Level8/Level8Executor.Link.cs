namespace WindBot.Game.AI.Decks;

internal partial class Level8Executor
{
    private static readonly int[] NeedlefiberTuners =
    [
        CardId.JetSynchron, CardId.MechaPhantomBeastOLion, CardId.AngelTrumpeter,
        CardId.RaidenHandofTheLightsworn, CardId.ScrapBeast, CardId.MaskedChameleon
    ];

    private static readonly int[] NeedlefiberNonTuners =
    [
        CardId.MechaPhantomBeastOLionToken, CardId.ScrapRecycler, CardId.WhiteRoseDragon,
        CardId.PhotonThrasher, CardId.Goblindbergh, CardId.WorldCarrotweightChampion
    ];

    private bool CrystronNeedlefiberSummon()
    {
        if (MaskedChameleonUsed || Bot.GetMonsterCount() < 3) return false;
        int nonTuners = Bot.MonsterZone.GetMatchingCardsCount(card => card.IsFaceup() && !card.IsTuner());
        if (nonTuners == 0) return false;

        // 只有一只非调整时优先用调整作连接素材，保留后续同调路线。
        int[] priority = nonTuners == 1
            ? [.. NeedlefiberTuners, CardId.PerformageTrickClown, .. NeedlefiberNonTuners]
            : [.. NeedlefiberNonTuners, CardId.PerformageTrickClown, .. NeedlefiberTuners];
        AI.SelectMaterials(priority);
        return true;
    }

    private bool CrystronNeedlefiberEffect()
    {
        if (Duel.Player == 0)
            AI.SelectCard(CardId.RedRoseDragon);
        else if (Bot.HasInExtra(CardId.ShootingRiserDragon)
            && Bot.MonsterZone.IsExistingMatchingCard(card => card.Level is >= 3 and <= 5 && card.IsFaceup() && !card.IsTuner()))
            AI.SelectCard(CardId.ShootingRiserDragon);
        else if (Util.IsOneEnemyBetterThanValue(1500, true) || DefaultOnBecomeTarget())
            AI.SelectCard(CardId.CoralDragon);
        else
            return false;
        return true;
    }

    private bool MekkKnightCrusadiaAstramSummon()
    {
        int[] matcodes = new[] {
            CardId.ScrapWyvern,
            CardId.CrystronNeedlefiber
        };
        if (Bot.MonsterZone.GetMatchingCardsCount(card => card.IsCode(matcodes)) < 2)
            return false;
        AI.SelectMaterials(matcodes);
        return true;
    }

    private bool MekkKnightCrusadiaAstramEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            return true;
        }
        else
        {
            ClientCard target = Util.GetBestEnemyCard();
            if (target == null)
                return false;
            AI.SelectCard(target);
            return true;
        }
    }
}
