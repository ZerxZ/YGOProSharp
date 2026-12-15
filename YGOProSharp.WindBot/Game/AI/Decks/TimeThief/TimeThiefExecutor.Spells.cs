namespace WindBot.Game.AI.Decks;

public partial class TimeThiefExecutor
{
    public void SelectSTPlace(ClientCard card = null, bool avoid_Impermanence = false, List<int> avoid_list = null)
    {
        List<int> list = new List<int> { 0, 1, 2, 3, 4 };
        Util.ShuffleListInPlace(list);
        foreach (int seq in list)
        {
            int zone = (int)System.Math.Pow(2, seq);
            if (Bot.SpellZone[seq] == null)
            {
                if (card != null && card.Location == CardLocation.Hand &&
                    avoid_Impermanence && infiniteImpermanenceNegatedColumns.Contains(seq)) continue;
                if (avoid_list != null && avoid_list.Contains(seq)) continue;
                AI.SelectPlace(zone);
                return;
            }
            ;
        }
        AI.SelectPlace(0);
    }

    public bool SpellNegatable(bool isCounter = false, ClientCard target = null)
        => SpellOrTrapWillBeNegated(target ?? Card, isCounter);

    private bool Crackdowneff()
    {
        ClientCard target = Enemy.MonsterZone.GetFloodgate(true) ??
            Enemy.MonsterZone.GetDangerousMonster(true);
        if (target == null && (Bot.UnderAttack || DefaultOnBecomeTarget()))
            target = Util.GetOneEnemyBetterThanMyBest(true, true);
        if (target == null)
            return false;

        AI.SelectCard(target);
        return true;
    }

    private bool PotOfDesireseff()
    {
        return Bot.Deck.Count > 14 && !DefaultSpellWillBeNegated();
    }

    // activate of PotofExtravagance
    public bool PotofExtravaganceActivate()
    {
        // won't activate if it'll be negate
        if (SpellNegatable()) return false;
        SelectSTPlace(Card, true);
        AI.SelectOption(1);
        return true;
    }
}
