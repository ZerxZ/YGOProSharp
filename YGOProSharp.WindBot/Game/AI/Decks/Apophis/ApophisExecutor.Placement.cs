namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    /// <summary>
    /// Select spell/trap's place randomly to avoid InfiniteImpermanence and so on.
    /// </summary>
    /// <param name="card">Card to set(default current card)</param>
    /// <param name="avoidImpermanence">Whether need to avoid InfiniteImpermanence</param>
    /// <param name="avoidList">Whether need to avoid set in this place</param>
    public void SelectSTPlace(ClientCard card = null, bool avoidImpermanence = false, List<int> avoidList = null)
    {
        card ??= Card;
        if (card?.Location != CardLocation.SpellZone)
            ChooseSpellTrapZone(card, avoidImpermanence, avoidList);
    }
}
