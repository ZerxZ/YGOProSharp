namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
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

    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        //Logger.DebugWriteLine("@@@@@@@@@@@@@@@@@@@ApprenticeLllusionMagician= " + ApprenticeLllusionMagician_count);
        if (Bot.HasInSpellZone(CardId.OddEyesWingDragon))
            big_attack = true;
        if (Duel.Player == 0 && Bot.GetMonsterCount() >= 2 && plan_C)
        {
            Logger.DebugWriteLine("*********dangerous********************* ");
            if (attacker.IsCode(CardId.OddEyesAbsoluteDragon, CardId.OddEyesWingDragon))
                attacker.RealPower = 9999;
        }
        if ((attacker.IsCode(CardId.DarkMagician, CardId.MagiciansRod, CardId.BigEye, CardId.ApprenticeWitchling)) &&
            Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician))
        {
            attacker.RealPower += 2000;
        }
        if (attacker.IsCode(CardId.ApprenticeLllusionMagician) && ApprenticeLllusionMagician_count >= 2)
        {
            attacker.RealPower += 2000;
        }
        if (attacker.IsCode(CardId.DarkMagician, CardId.DarkMagicianTheDragonKnight) && Bot.HasInSpellZone(CardId.EternalSoul))
        {
            return true;
        }
        if (attacker.IsCode(CardId.CrystalWingSynchroDragon))
        {
            if (defender.Level >= 5)
                attacker.RealPower = 9999;
            if (CrystalWingSynchroDragon_used == false)
                return true;
        }
        if (!big_attack_used && big_attack)
        {
            attacker.RealPower = 9999;
            big_attack_used = true;
            return true;
        }
        if (attacker.IsCode(CardId.ApprenticeLllusionMagician))
            Logger.DebugWriteLine("@@@@@@@@@@@@@@@@@@@ApprenticeLllusionMagician= " + attacker.RealPower);
        if (Bot.HasInSpellZone(CardId.EternalSoul) && attacker.IsCode(CardId.DarkMagician, CardId.DarkMagicianTheDragonKnight, CardId.MagicianOfLllusion))
            return true;
        return base.OnPreBattleBetween(attacker, defender);
    }

    public bool MonsterRepos()
    {
        if (Bot.HasInMonstersZone(CardId.OddEyesWingDragon) ||
            Bot.HasInSpellZone(CardId.OddEyesWingDragon) ||
            Bot.HasInMonstersZone(CardId.OddEyesAbsoluteDragon))
        {
            if (Card.IsAttack())
                return false;
        }
        if (Bot.HasInMonstersZone(CardId.ApprenticeLllusionMagician) || (Bot.HasInHand(CardId.ApprenticeLllusionMagician)))
        {
            if (Card.IsAttack())
                return false;
        }
        if (Card.IsFacedown())
            return true;
        return base.DefaultMonsterRepos();
    }
}
