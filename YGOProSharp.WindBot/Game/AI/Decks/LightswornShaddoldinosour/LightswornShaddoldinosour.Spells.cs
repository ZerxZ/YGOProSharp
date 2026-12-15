namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool AllureofDarkness()
    {
        IList<ClientCard> materials = Bot.Hand;
        // IList<ClientCard> check = new List<ClientCard>();
        ClientCard mat = null;
        foreach (ClientCard card in materials)
        {
            if (card.HasAttribute(CardAttribute.Dark))
            {
                mat = card;
                break;
            }
        }
        if (mat != null)
        {
            return true;
        }
        return false;
    }

    private bool Reborneff()
    {
        if (Bot.HasInGraveyard(CardId.UltimateConductorTytanno) && Ultimate_ss > 0)
        {
            AI.SelectCard(CardId.UltimateConductorTytanno);
            return true;
        }
        if (!Util.IsOneEnemyBetter(true)) return false;
        IList<int> targets = new[] {
                CardId.ElShaddollConstruct,
                CardId.DogorantheMadFlameKaiju,
                CardId.GamecieltheSeaTurtleKaiju,
                CardId.SouleatingOviraptor,
            };
        if (!Bot.HasInGraveyard(targets))
        {
            return false;
        }
        AI.SelectCard(targets);
        return true;
    }

    private bool PotofAvariceeff()
    {
        return true;
    }

    private bool FoolishBurialEffect()
    {
        if (Bot.HasInDeck(CardId.DoubleEvolutionPill))
        {
            if (!OvertexCoatlseff_used)
            {
                AI.SelectCard(new[]
                    {
                    CardId.OvertexCoatls,
                });
                return true;
            }
            return false;
        }
        else
        {
            if (!ShaddollSquamata_used && Bot.HasInDeck(CardId.ShaddollSquamata))
                AI.SelectCard(CardId.ShaddollSquamata);
            else
                AI.SelectCard(CardId.FairyTailSnow, CardId.ShaddollSquamata);
        }
        return true;
    }
}
