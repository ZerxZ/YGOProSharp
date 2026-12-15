namespace WindBot.Game.AI.Decks;

public partial class ApophisExecutor
{
    private IList<ClientCard> SelectKnightTarget(CardSelectionPrompt prompt)
    {
        if (Duel.CurrentChainInfo.Count == 0) return null;
        var description = Duel.CurrentChainInfo[^1].ActivateDescription;
        if (description == -1 || description == Util.GetStringId(CardId.SPLittleKnight, 0))
        {
            var targets = GetProblematicEnemyCardList(true, selfType: CardType.Monster);
            targets.AddRange(GetNormalEnemyTargetList(true, true, CardType.Monster));
            targets.AddRange(Enemy.Graveyard.Where(c => c.IsMonster()).OrderByDescending(c => c.Attack));
            targets.AddRange(Enemy.Graveyard.Where(c => !c.IsMonster()));
            var chosen = targets.FirstOrDefault(prompt.Cards.Contains);
            if (chosen == null) return null;
            currentNegateCardList.Add(chosen);
            return Util.CheckSelectCount([chosen], prompt.Cards, prompt.Min, prompt.Max);
        }
        if (description != Util.GetStringId(CardId.SPLittleKnight, 1)) return null;

        // 暂时除外分两次询问，只有选到当前候选卡后才能推进步骤。
        ClientCard target = SPLittleKnightRemoveStep switch
        {
            1 => KnightFirstTarget(prompt.Cards),
            2 => KnightSecondTarget(prompt.Cards),
            _ => null
        };
        if (target == null) return null;
        SPLittleKnightRemoveStep = SPLittleKnightRemoveStep == 1 ? 2 : 0;
        return Util.CheckSelectCount([target], prompt.Cards, prompt.Min, prompt.Max);
    }

    private ClientCard KnightFirstTarget(IList<ClientCard> cards)
    {
        var allies = Bot.GetMonsters().Where(c => !c.HasType(CardType.Continuous) && cards.Contains(c));
        var threatened = allies.FirstOrDefault(Duel.ChainTargets.Contains);
        if (threatened != null || Duel.Player != 1) return threatened;
        return allies.Where(c => c.IsAttack() && !c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity))
            .OrderBy(c => c.Attack).FirstOrDefault(c => Util.IsOneEnemyBetterThanValue(c.Attack, true));
    }

    private ClientCard KnightSecondTarget(IList<ClientCard> cards)
    {
        if (Enemy.GetMonsterCount() > 0)
        {
            var enemy = GetProblematicEnemyCardList(true, true, CardType.Monster).FirstOrDefault(cards.Contains);
            if (enemy != null)
            {
                currentNegateCardList.Add(enemy);
                return enemy;
            }
        }
        var targeted = Duel.ChainTargets.FirstOrDefault(c => cards.Contains(c)
            && !c.IsCode(CardId.ApophisTheSerpent, CardId.ApophisTheSwampDeity));
        if (targeted != null || Enemy.GetMonsterCount() != 0) return targeted;

        var other = Bot.GetMonsters().Where(c => !c.HasType(CardType.Continuous)).ToList();
        other.Sort(CompareUsableAttack);
        return other.FirstOrDefault(cards.Contains);
    }
}
