namespace WindBot.Game.AI.Decks;

public partial class GrenMajuThunderBoarderExecutor
{
    private static readonly int[] LinkTwoMaterials =
    [
        CardId.KnightmareCerberus, CardId.KnightmarePhoenix,
        CardId.MissusRadiant
    ];
    private bool BorreloadDragonsp() =>
        SummonLinkFour(LinkTwoMaterials,
            c => c.IsCode(LinkTwoMaterials) || c.IsCode(CardId.LinkSpider, CardId.Linkuriboh));
    private bool BorreloadDragonspsecond() =>
        BorreloadDragonsp();
    public bool BorreloadDragoneff() =>
        UseBorreload();
    private bool MissusRadiantsp() =>
        SummonAttributeLink(CardId.MissusRadiant, CardAttribute.Earth, c => c.Level == 1 && !c.IsCode(CardId.EaterOfMillions));

    private bool MissusRadianteff()
    {
        AI.SelectCard(CardId.MaxxC, CardId.MissusRadiant);
        return true;
    }

    private bool Linkuribohsp() =>
        SummonLinkuriboh(CardId.Linkuriboh, CardId.EaterOfMillions);
    private bool Knightmaresp() =>
        SummonKnightmare(CardId.KnightmareCerberus, CardId.KnightmarePhoenix, CardId.EaterOfMillions);
    private bool Linkuriboheff() =>
        (Duel.LastChainPlayer != 0 || Util.GetLastChainCard()?.IsCode(CardId.Linkuriboh) != true);
}
