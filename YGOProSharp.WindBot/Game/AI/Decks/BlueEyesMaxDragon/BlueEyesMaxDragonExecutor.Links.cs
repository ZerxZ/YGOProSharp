namespace WindBot.Game.AI.Decks;

public partial class BlueEyesMaxDragonExecutor
{
    private bool MissusRadiantsp() =>
        SummonAttributeLink(CardId.MissusRadiant, CardAttribute.Earth, c => c.Level == 1);

    private bool MissusRadianteff()
    {
        AI.SelectCard(CardId.MaxxC, CardId.MissusRadiant);
        return true;
    }

    private bool Linkuribohsp() =>
        SummonLinkuriboh(CardId.Linkuriboh);
    private bool Linkuriboheff() =>
        !DefaultCheckWhetherCardIsNegated(Card)
            && (Duel.LastChainPlayer != 0 || Util.GetLastChainCard()?.IsCode(CardId.Linkuriboh) != true);
    private bool BirrelswordDragonsp() =>
        SummonLinkFour([CardId.MissusRadiant], c => c.IsCode(CardId.Linkuriboh) || c.Level == 1);
    private bool BirrelswordDragoneff() =>
        UseBorrelsword(CardId.BirrelswordDragon);
}
