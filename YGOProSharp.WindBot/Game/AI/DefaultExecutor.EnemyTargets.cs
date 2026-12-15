namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    private static bool IsPriorityMonster(ClientCard card) =>
        card.HasType(CardType.Fusion | CardType.Ritual | CardType.Synchro | CardType.Xyz)
        || card.HasType(CardType.Link) && card.LinkCount >= 2;

    private const CardType LastingSpells = CardType.Continuous | CardType.Field | CardType.Pendulum;

    private protected ClientCard ChooseEnemySpell(bool onlyFaceup, bool canBeTarget, bool includeEquip)
    {
        var spells = Enemy.GetSpells().Where(c => !(c.IsFaceup() && c.IsCode(_CardId.EvenlyMatched))
            && (!canBeTarget || !c.IsShouldNotBeTarget())).ToList();
        var floodgates = spells.Where(c => c.Data != null && c.IsFaceup() && c.IsFloodgate()).ToList();
        if (floodgates.Count > 0) return Util.ShuffleList(floodgates)[0];

        CardType types = includeEquip ? LastingSpells | CardType.Equip : LastingSpells;
        var persistent = spells.Where(c => c.IsFaceup() && c.HasType(types)).ToList();
        if (persistent.Count > 0) return Util.ShuffleList(persistent)[0];
        return onlyFaceup || spells.Count == 0 ? null : Util.ShuffleList(spells)[0];
    }

    private protected ClientCard ChooseEnemyGraveCard()
    {
        if (Enemy.Graveyard.Count == 0) return null;
        var monsters = Enemy.Graveyard.Where(c => c.IsMonster()).ToList();
        if (monsters.Count == 0) return Util.ShuffleList(Enemy.Graveyard.ToList())[0];
        monsters.Sort(CardContainer.CompareCardAttack);
        return monsters[^1];
    }

    /// <summary>依次处理封锁、战斗威胁、难以战破的怪兽、特殊召唤主力和持续魔陷。</summary>
    private protected List<ClientCard> RankEnemyThreats(bool canBeTarget, bool ignoreNormalSpell)
    {
        bool Eligible(ClientCard c) => !canBeTarget || !c.IsShouldNotBeTarget();
        return RankEnemyThreats(ignoreNormalSpell, Eligible,
            c => Eligible(c) && (!canBeTarget || !c.IsShouldNotBeMonsterTarget()), Eligible);
    }

    private protected List<ClientCard> RankEnemyThreats(bool ignoreSpells, Func<ClientCard, bool> eligible,
        Func<ClientCard, bool> priorityMonster, Func<ClientCard, bool> lastingSpell)
    {
        List<ClientCard> result = [];
        var monsters = Enemy.GetMonsters();
        void AddMonsters(Func<ClientCard, bool> matches)
        {
            result.AddRange(monsters.Where(c => !result.Contains(c) && matches(c)).OrderByDescending(c => c.Attack));
        }
        void AddSpells(Func<ClientCard, bool> matches)
        {
            var spells = Enemy.GetSpells().Where(c => c.IsFaceup() && !result.Contains(c) && matches(c)).ToList();
            if (spells.Count > 0) result.AddRange(Util.ShuffleList(spells));
        }
        bool Visible(ClientCard c) => c.Data != null && c.IsFaceup() && eligible(c);

        AddMonsters(c => Visible(c) && c.IsFloodgate());
        AddSpells(c => c.Data != null && c.IsFloodgate() && eligible(c));
        if (Duel.Player == 0 || Duel.Phase is > DuelPhase.Main1 and < DuelPhase.Main2)
            AddMonsters(c => Visible(c) && c.IsMonsterDangerous());
        AddMonsters(c => Visible(c) && c.IsMonsterInvincible());
        AddMonsters(c => IsPriorityMonster(c) && priorityMonster(c));
        if (!ignoreSpells)
            AddSpells(c => c.HasType(LastingSpells | CardType.Equip) && lastingSpell(c));
        return result;
    }

    private protected List<ClientCard> FindNegateTargets(List<ClientCard> currentNegateMonsterList,
        bool canBeMonsterTarget, bool canBeTrapTarget) =>
        FindNegateTargets(currentNegateMonsterList, c => !c.IsShouldNotBeTarget()
            && (!canBeMonsterTarget || !c.IsShouldNotBeMonsterTarget())
            && (!canBeTrapTarget || !c.IsShouldNotBeSpellTrapTarget()));

    private protected List<ClientCard> FindNegateTargets(List<ClientCard> pending, Func<ClientCard, bool> eligible)
    {
        bool Available(ClientCard card) => !pending.Contains(card) && eligible(card)
            && (!AI.IsTag || !TagInterruptions.Covered(Duel, card));

        List<ClientCard> result = [];
        var first = Enemy.MonsterZone.FirstOrDefault(c => c?.Data != null && c.IsFaceup() && !c.IsDisabled()
            && c.IsMonsterShouldBeDisabledBeforeItUseEffect() && !c.IsShouldNotBeTarget()
            && Available(c));
        if (first != null) result.Add(first);

        foreach (var c in Duel.CurrentChain)
        {
            if (c.Location == CardLocation.MonsterZone && c.Controller == 1 && !c.IsDisabled()
                && !result.Contains(c) && Available(c))
                result.Add(c);
        }
        return result;
    }

    /// <summary>颉颃胜负优先除外里侧怪兽，再从低攻击力怪兽、魔陷和需要保留的主力中选。</summary>
    private protected IList<ClientCard> SelectEvenlyMatched(CardSelectionPrompt prompt, CardType preserve)
    {
        if (!Util.ChainContainPlayer(1) || prompt.Hint != HintMsg.Remove || prompt.Min != prompt.Max
            || Duel.Phase is <= DuelPhase.Main1 or >= DuelPhase.Main2) return null;
        int difference = Bot.GetMonsterCount() + Bot.GetSpellCount() - Enemy.GetMonsterCount() - Enemy.GetSpellCount();
        if (difference != prompt.Min) return null;

        var monsters = Bot.GetMonsters().Where(c => prompt.Cards.Contains(c) && !c.HasType(CardType.Token)).ToList();
        var banish = monsters.Where(c => c.IsFacedown()).ToList();
        var faceup = monsters.Where(c => !c.IsFacedown()).ToList();
        banish.AddRange(faceup.Where(c => !c.HasType(preserve)).OrderBy(c => c.Attack));
        banish.AddRange(Util.ShuffleList(Bot.GetSpells().Where(prompt.Cards.Contains).ToList()));
        banish.AddRange(faceup.Where(c => c.HasType(preserve)).OrderBy(c => c.Attack));
        return Util.CheckSelectCount(banish, prompt.Cards, prompt.Min, prompt.Max);
    }
}
