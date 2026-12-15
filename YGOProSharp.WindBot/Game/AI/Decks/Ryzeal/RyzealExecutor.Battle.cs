namespace WindBot.Game.AI.Decks;

public partial class RyzealExecutor
{
    public int GetBotCurrentTotalAttack(List<ClientCard> exceptList = null)
    {
        if (Util.IsTurn1OrMain2() || botSolvedCardIdList.Contains(_CardId.EvilswarmExcitonKnight)) return 0;
        int result = 0;
        foreach (ClientCard monster in Bot.GetMonsters())
        {
            if (exceptList != null && exceptList.Contains(monster)) continue;
            if (monster.IsAttack() || !summonThisTurn.Contains(monster)) result += monster.Attack;
        }
        return result;
    }

    public int GetNegateEffectCount()
    {
        int count = 0;
        count += GetCalledbytheGraveIdCount(_CardId.MaxxC) < 2 && Bot.HasInHand(_CardId.MaxxC) ? 1 : 0;
        count += GetCalledbytheGraveIdCount(_CardId.AshBlossom) < 2 && Bot.HasInHand(_CardId.AshBlossom) ? 1 : 0;
        count += GetCalledbytheGraveIdCount(_CardId.EffectVeiler) < 2 && Bot.HasInHand(_CardId.EffectVeiler) ? 1 : 0;
        count += GetCalledbytheGraveIdCount(_CardId.GhostOgreAndSnowRabbit) < 2 && Bot.HasInHand(_CardId.GhostOgreAndSnowRabbit) ? 1 : 0;
        count += GetCalledbytheGraveIdCount(_CardId.LockBird) < 2 && Bot.HasInHand(_CardId.LockBird) ? 1 : 0;
        count += Bot.SpellZone.Count(c => c != null && c.IsFacedown() && c.IsCode(_CardId.InfiniteImpermanence));
        count += Math.Min(4 - Bot.GetSpellCountWithoutField(), Bot.Hand.Count(c => c.IsCode(_CardId.InfiniteImpermanence)));

        return count;
    }

    public override BattlePhaseAction OnBattle(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        if (attackers.Count() > 0 && defenders.Count() > 0)
        {
            List<ClientCard> sortedAttacker = attackers.OrderBy(card => card.GetAttackPower()).ToList();
            ClientCard rayLancer = attackers.FirstOrDefault(c => c.IsCode(CardId.FullArmoredUtopicRayLancer) && !c.IsDisabled());
            if (rayLancer != null)
            {
                sortedAttacker.Remove(rayLancer);
                sortedAttacker.Insert(0, rayLancer);
            }
            for (int k = 0; k < sortedAttacker.Count; ++k)
            {
                ClientCard attacker = sortedAttacker[k];
                attacker.IsLastAttacker = k == sortedAttacker.Count - 1;
                BattlePhaseAction result = OnSelectAttackTarget(attacker, defenders);
                if (result != null)
                    return result;
            }
        }

        return base.OnBattle(attackers, defenders);
    }

    public override ClientCard OnSelectAttacker(IList<ClientCard> attackers, IList<ClientCard> defenders)
    {
        ClientCard twin = attackers.FirstOrDefault(c => c.IsCode(CardId.TwinsOfTheEclipse) && !c.IsDisabled());
        if (twin != null)
        {
            if (Enemy.MonsterZone.Any(c => c != null && c.GetDefensePower() <= 2500))
            {
                return twin;
            }
        }
        return null;
    }
}
