namespace WindBot.Game.AI.Decks;

public partial class PhantasmExecutor
{
    private bool BorrelswordDragonsp() =>
        SummonLinkFour([CardId.MissusRadiant], c => c.IsCode(CardId.Linkuriboh, CardId.LinkSpider));
    private bool BorrelswordDragoneff() =>
        UseBorrelsword(CardId.BorrelswordDragon);

    private bool EaterOfMillionssp()
    {
        if (!CanSummonEaterOfMillions(CardId.KnightmareGryphon)) return false;
        if (Bot.MonsterZone[1] == null) AI.SelectPlace(Zones.z1);
        else if (Bot.MonsterZone[3] == null) AI.SelectPlace(Zones.z3);
        AI.SelectPosition(CardPosition.FaceUpAttack);
        if (Bot.HasInExtra(CardId.BorreloadDragon))
        {
            AI.SelectMaterials(new[] { CardId.TopologicBomberDragon, CardId.TopologicTrisbaena,
                CardId.KnightmareGryphon, CardId.SummonSorceress, CardId.BorreloadDragon }, HintMsg.Remove);
        }
        else
        {
            AI.SelectMaterials(Bot.ExtraDeck.Take(5).ToList(), HintMsg.Remove);
        }
        return true;
    }

    private bool EaterOfMillionseff() =>
        BanishBattleOpponent();
    private bool MissusRadiantsp() =>
        SummonAttributeLink(CardId.MissusRadiant, CardAttribute.Earth, c => c.Level == 1 && !c.IsCode(CardId.EaterOfMillions),
            allowLevelOneInLinkedZones: true);

    private bool MissusRadianteff()
    {
        AI.SelectCard(new[]
       {
            CardId.MissusRadiant,
        });
        return true;
    }

    private bool Linkuribohsp() =>
        SummonLinkuriboh(CardId.Linkuriboh, CardId.EaterOfMillions);
    private bool Linkuriboheff() =>
        (Duel.LastChainPlayer != 0 || Util.GetLastChainCard()?.IsCode(CardId.Linkuriboh) != true);
}
