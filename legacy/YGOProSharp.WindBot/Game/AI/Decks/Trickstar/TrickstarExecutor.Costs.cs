namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{
    public int[] Useless_List()
    {
        return new[]
        {
            CardId.Tuner,
            CardId.Awaken,
            CardId.Crown,
            CardId.Pink,
            CardId.Pot,
            CardId.BF,
            CardId.White,
            CardId.Trans,
            CardId.Galaxy,
            CardId.Feather,
            CardId.Sheep,
            CardId.Re,
            CardId.Red,
            CardId.Yellow,
            CardId.Eater,
            CardId.MG,
            CardId.Ghost,
            CardId.Urara,
            CardId.Stage,
            CardId.Ring,
            CardId.Warn,
            CardId.Strike
        };
    }

    public int GetTotalATK(IList<ClientCard> list)
    {
        int atk = 0;
        foreach (ClientCard c in list)
        {
            if (c == null) continue;
            atk += c.Attack;
        }
        return atk;
    }

    public bool Eater_ss()
    {
        if (Util.GetProblematicEnemyMonster() == null && Bot.ExtraDeck.Count < 5) return false;
        if (Bot.GetMonstersInMainZone().Count >= 5) return false;
        if (Util.IsTurn1OrMain2()) return false;
        AI.SelectPosition(CardPosition.FaceUpAttack);
        IList<ClientCard> targets = new List<ClientCard>();
        if (Bot.SpellZone[5] != null && !Bot.SpellZone[5].IsCode(CardId.Stage))
        {
            targets.Add(Bot.SpellZone[5]);
        }
        if (Bot.SpellZone[5] != null && Bot.SpellZone[5].IsCode(CardId.Stage) && Bot.HasInHand(CardId.Stage))
        {
            targets.Add(Bot.SpellZone[5]);
        }
        foreach (ClientCard e_c in Bot.ExtraDeck)
        {
            targets.Add(e_c);
            if (targets.Count >= 5)
            {
                AI.SelectMaterials(targets, HintMsg.Remove);
                return true;
            }
        }
        Logger.DebugWriteLine("*** Eater use up the extra deck.");
        foreach (ClientCard s_c in Bot.GetSpells())
        {
            targets.Add(s_c);
            if (targets.Count >= 5)
            {
                AI.SelectMaterials(targets, HintMsg.Remove);
                return true;
            }
        }
        return false;
    }

    public bool Eater_eff()
    {
        if (Enemy.BattlingMonster.HasPosition(CardPosition.Attack) && (Bot.BattlingMonster.Attack - Enemy.BattlingMonster.GetDefensePower() >= Enemy.LifePoints)) return false;
        return true;
    }
}
