namespace WindBot.Game.AI.Decks;

public partial class FamiliarPossessedExecutor
{
    private static readonly int[] ReservedMonsters =
    [
        CardId.KnightmareCerberus, CardId.InspectBoarder, CardId.GrenMajuDaEizo, CardId.KnightmarePhoenix,
        CardId.LynaP, CardId.HiitaP, CardId.WynnP, CardId.EriaP, CardId.AussaP,
        CardId.KnightmareUnicorn, CardId.KnightmareGryphon, CardId.BorreloadDragon, CardId.BirrelswordDragon
    ];

    private bool SummonCharmer(int code, CardAttribute attribute) =>
        SummonAttributeLink(code, attribute, c => !c.IsCode(ReservedMonsters), requireBoth: false);
    private bool AussaPsp() =>
        SummonCharmer(CardId.AussaP, CardAttribute.Earth);

    private bool AussaPeff()
    {
        AI.SelectCard(CardId.MaxxC, CardId.Aussa);
        return true;
    }

    private bool EriaPsp() =>
        SummonCharmer(CardId.EriaP, CardAttribute.Water);

    private bool EriaPeff()
    {
        AI.SelectCard(CardId.Eria);
        return true;
    }

    private bool WynnPsp() =>
        SummonCharmer(CardId.WynnP, CardAttribute.Wind);

    private bool WynnPeff()
    {
        AI.SelectCard(CardId.Wynn);
        return true;
    }

    private bool HiitaPsp() =>
        SummonCharmer(CardId.HiitaP, CardAttribute.Fire);

    private bool HiitaPeff()
    {
        AI.SelectCard(CardId.Hiita);
        return true;
    }

    private bool LynaPsp() =>
        SummonCharmer(CardId.LynaP, CardAttribute.Light);

    private bool LynaPeff()
    {
        AI.SelectCard(CardId.Lyna);
        return true;
    }
}
