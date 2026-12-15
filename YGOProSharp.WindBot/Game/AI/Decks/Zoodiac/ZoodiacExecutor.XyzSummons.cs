namespace WindBot.Game.AI.Decks;

internal partial class ZoodiacExecutor
{
    private bool TigermortarSpsummoned = false;
    private bool ChakanineSpsummoned = false;
    private bool BroadbullSpsummoned = false;

    public override void OnNewTurn()
    {
        // reset
        TigermortarSpsummoned = false;
        ChakanineSpsummoned = false;
        BroadbullSpsummoned = false;
        base.OnNewTurn();
    }

    private bool ChakanineSummon() =>
        TryOverlay(ref ChakanineSpsummoned, true, CardId.Ratpier, CardId.Broadbull);

    private bool TryOverlay(ref bool summoned, bool inDefense, params int[] priority)
    {
        if (summoned) return false;
        int material = priority.FirstOrDefault(id => Bot.HasInMonstersZone(id));
        if (material == 0) return false;
        AI.SelectMaterials(material);
        AI.SelectYesNo(true);
        if (inDefense) AI.SelectPosition(CardPosition.FaceUpDefence);
        summoned = true;
        return true;
    }

    private bool TigermortarSummon()
    {
        if (TryOverlay(ref TigermortarSpsummoned, true, CardId.Chakanine, CardId.Ratpier)) return true;
        bool ratpier = Bot.HasInGraveyard(CardId.Ratpier);
        if ((ratpier || Bot.HasInGraveyard(CardId.Whiptail))
            && TryOverlay(ref TigermortarSpsummoned, false, CardId.Thoroughblade)) return true;
        return ratpier && TryOverlay(ref TigermortarSpsummoned, false, CardId.Whiptail);
    }

    private bool BroadbullSummon() => TryOverlay(ref BroadbullSpsummoned, true,
        CardId.Tigermortar, CardId.Chakanine, CardId.Ratpier, CardId.Thoroughblade);

    private bool BroadbullXYZSummon()
    {
        AI.SelectYesNo(false);
        AI.SelectPosition(CardPosition.FaceUpDefence);
        AI.SelectMaterials(new[]
            {
                CardId.Ratpier,
                CardId.PhotonThrasher,
                CardId.Whiptail,
                CardId.AleisterTheInvoker
            });
        return true;
    }

    private bool DridentSummon()
    {
        AI.SelectMaterials(new[]
            {
                CardId.Broadbull,
                CardId.Tigermortar,
                CardId.Chakanine,
                CardId.Thoroughblade
            });
        return true;
    }

    private bool DaigustoEmeralSummon()
    {
        if (Bot.GetGraveyardMonsters().Count < 3) return false;
        AI.SelectMaterials(new[] { CardId.PhotonThrasher, CardId.AleisterTheInvoker });
        return true;
    }
}
