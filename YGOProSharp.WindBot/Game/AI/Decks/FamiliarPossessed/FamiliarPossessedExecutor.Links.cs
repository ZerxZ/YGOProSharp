namespace WindBot.Game.AI.Decks;

public partial class FamiliarPossessedExecutor
{
    private static readonly int[] LinkTwoMaterials =
    [
        CardId.KnightmareCerberus, CardId.KnightmarePhoenix,
        CardId.LynaP, CardId.HiitaP, CardId.WynnP, CardId.EriaP, CardId.AussaP
    ];
    private bool BorreloadDragonsp() =>
        SummonLinkFour(LinkTwoMaterials,
            c => c.IsCode(LinkTwoMaterials) || c.IsCode(CardId.LinkSpider, CardId.Linkuriboh));
    private bool BorreloadDragonspsecond() =>
        BorreloadDragonsp();
    public bool BorreloadDragoneff() =>
        UseBorreload();
    private bool BirrelswordDragonsp() =>
        SummonLinkFour(LinkTwoMaterials, c => c.IsCode(CardId.Linkuriboh) || c.Level == 1);
    private bool BirrelswordDragoneff() =>
        UseBorrelsword(CardId.BirrelswordDragon);
    private bool Linkuribohsp() =>
        SummonLinkuriboh(CardId.Linkuriboh);
    private bool Knightmaresp() =>
        SummonKnightmare(CardId.KnightmareCerberus, CardId.KnightmarePhoenix);
    private bool Linkuriboheff() =>
        (Duel.LastChainPlayer != 0 || Util.GetLastChainCard()?.IsCode(CardId.Linkuriboh) != true);
}
