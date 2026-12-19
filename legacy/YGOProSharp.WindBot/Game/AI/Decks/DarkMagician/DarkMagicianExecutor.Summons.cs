namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool SpellbookMagicianOfProphecysummon()
    {
        //AI.SelectPlace(Zones.z2, 1);
        if (lockbird_used) return false;
        if (Spellbook_summon)
        {
            if (Secret_used)
                AI.SelectCard(CardId.SpellbookOfKnowledge);
            else
                AI.SelectCard(CardId.SpellbookOfSecrets, CardId.SpellbookOfKnowledge);
            return true;
        }
        return false;
    }

    private bool MagiciansRodsummon()
    {
        if (lockbird_used) return false;
        //AI.SelectPlace(Zones.z2, 1);
        if (Rod_summon) return true;
        return true;
    }
}
