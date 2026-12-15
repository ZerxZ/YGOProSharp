namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool WakingtheDragon_eff()
    {
        if (Bot.HasInExtra(CardId.NaturalExterio) && !Multifaker_ssfromdeck)
        {
            bool has_skystriker = false;
            foreach (ClientCard card in Enemy.Graveyard)
            {
                if (card != null && card.IsCode(SkyStrike_list))
                {
                    has_skystriker = true;
                    break;
                }
            }
            if (!has_skystriker)
            {
                foreach (ClientCard card in Enemy.GetSpells())
                {
                    if (card != null && card.IsCode(SkyStrike_list))
                    {
                        has_skystriker = true;
                        break;
                    }
                }
            }
            if (!has_skystriker)
            {
                foreach (ClientCard card in Enemy.GetSpells())
                {
                    if (card != null && card.IsCode(SkyStrike_list))
                    {
                        has_skystriker = true;
                        break;
                    }
                }
            }
            if (has_skystriker)
            {
                AI.SelectCard(CardId.NaturalExterio);
                ss_other_monster = true;
                return true;
            }
        }
        IList<int> ex_list = new[] {
            CardId.UltimateFalcon,
            CardId.Borrelsword,
            CardId.NaturalExterio,
            CardId.FWD,
            CardId.TripleBurstDragon,
            CardId.HeavymetalfoesElectrumite,
            CardId.Isolde,
            CardId.Hexstia,
            CardId.Needlefiber,
            CardId.Multifaker,
            CardId.Kunquery
        };
        foreach (int id in ex_list)
        {
            if (Bot.HasInExtra(id))
            {
                if (!isAltergeist(id))
                {
                    if (Multifaker_ssfromdeck) continue;
                    ss_other_monster = true;
                }
                Logger.DebugWriteLine(id.ToString());
                AI.SelectCard(id);
                return true;
            }
        }
        return true;
    }
}
