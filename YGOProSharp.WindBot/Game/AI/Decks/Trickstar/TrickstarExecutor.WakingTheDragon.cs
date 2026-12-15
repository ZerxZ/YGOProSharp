namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public bool Awaken_ss()
    {
        bool extraAvailable = Bot.ExtraDeck.Count > 0 && Enemy.GetMonstersExtraZoneCount() <= 1
            && !Bot.GetMonstersInExtraZone().Any(c => getLinkMarker(c.Id) == 5);
        bool chained = Util.ChainContainsCard(CardId.Awaken);
        if (extraAvailable) SelectWakingExtraMonster(chained);
        if (!extraAvailable || chained) SelectWakingFallback(extraAvailable, chained);
        return true;
    }

    private void SelectWakingExtraMonster(bool chained)
    {
        if (!chained && Bot.HasInExtra(CardId.Exterio)
            && Enemy.Graveyard.Concat(Enemy.GetSpells()).Any(c => c != null && c.IsCode(SkyStrike_list)))
        {
            AI.SelectCard(CardId.Exterio);
            return;
        }

        var strongest = Bot.ExtraDeck.Where(c => !chained || getLinkMarker(c.Id) != 5).MaxBy(c => c.Attack);
        if (strongest != null) AI.SelectCard(strongest);
    }

    private void SelectWakingFallback(bool extraAvailable, bool chained)
    {
        int[] targets =
        [
            CardId.Borrel, CardId.Ultimate, CardId.Abyss, CardId.Cardian, CardId.Exterio,
            CardId.Ghost, CardId.White, CardId.Red, CardId.Yellow, CardId.Pink
        ];
        if (!chained)
        {
            if (Bot.HasInDeck(CardId.Ghost))
            {
                AI.SelectCard(CardId.Ghost);
                AI.SelectPosition(CardPosition.FaceUpDefence);
            }
            else AI.SelectCard(targets);
            return;
        }

        if (!extraAvailable) AI.SelectCard(targets);
        AI.SelectNextCard(targets);
        AI.SelectThirdCard(targets);
    }
}
