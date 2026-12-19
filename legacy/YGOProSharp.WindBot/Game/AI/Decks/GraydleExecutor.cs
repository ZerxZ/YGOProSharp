namespace WindBot.Game.AI.Decks;

[Deck("Graydle", "AI_Graydle", "NotFinished")]
public class GraydleExecutor : DefaultExecutor
{
    public class CardId
    {
        public const int Slime = 20056760;
        public const int Eagle = 29834183;
        public const int Cobra = 93445074;
        public const int Alligator = 66451379;
        public const int Impact = 2759860;
        public const int Split = 75361204;
        public const int Parasite = 49966595;
        public const int StarlightRoad = 58120309;
        public const int Dragon = 52145422;
        public const int DarkHole = _CardId.DarkHole;
        public const int CosmicCyclone = _CardId.CosmicCyclone;
        public const int SolemnJudgment = _CardId.SolemnJudgment;
        public const int SolemnWarning = _CardId.SolemnWarning;
        public const int SolemnStrike = _CardId.SolemnStrike;
    }

    public GraydleExecutor(GameAI ai, Duel duel) : base(ai, duel)
    {
        AddRuleGroup(DeckRuleGroup.StandardRemoval);
        AddRuleGroup(DeckRuleGroup.SolemnTraps);
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, _CardId.EffectVeiler, DefaultDisableMonster);
        AddExecutor(ExecutorType.Activate, CardId.Eagle, TakeControl);
        AddExecutor(ExecutorType.Activate, CardId.Cobra, TakeControl);
        AddExecutor(ExecutorType.Activate, CardId.Alligator, TakeControl);
        AddExecutor(ExecutorType.Activate, CardId.Dragon, DragonEffect);
        AddExecutor(ExecutorType.Activate, CardId.Split, SplitEffect);
        AddExecutor(ExecutorType.Activate, CardId.Parasite, ParasiteEffect);
        AddExecutor(ExecutorType.GoToBattlePhase, () => CanFinishDirectly());
        AddExecutor(ExecutorType.SpSummon, CardId.Dragon);
        AddExecutor(ExecutorType.Activate, CardId.Slime, SlimeEffect);
        AddExecutor(ExecutorType.Activate, CardId.Impact, ImpactEffect);
        AddExecutor(ExecutorType.Summon, CardId.Eagle, CanMakeDragon);
        AddExecutor(ExecutorType.Summon, CardId.Alligator, () => CanMakeDragon() || CanUseImpact());
        AddExecutor(ExecutorType.Summon, CardId.Cobra, CanMakeDragon);
        AddExecutor(ExecutorType.MonsterSet, () => IsSmallGraydle(Card));
        AddExecutor(ExecutorType.Activate, DefaultDontChainMyself);
        AddExecutor(ExecutorType.SpSummon);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);
    }

    private static bool IsSmallGraydle(ClientCard card) => card.IsCode(CardId.Eagle, CardId.Cobra, CardId.Alligator);

    private bool ParasiteEffect()
    {
        // 盖卡翻开后，己方直攻时的效果会替对方复活怪兽。保留直攻，只在防守时叫出灰篮。
        if (Card.IsFacedown())
            return Duel.LastChainPlayer != 0;
        if (Duel.Player == 0)
            return false;
        AI.SelectCard(CardId.Eagle, CardId.Alligator, CardId.Cobra);
        return true;
    }

    private bool CanMakeDragon() =>
        Bot.HasInMonstersZone(CardId.Slime, faceUp: true)
        || Bot.HasInHandOrInGraveyard(CardId.Slime) && Bot.HasInSpellZone(CardId.Impact, faceUp: true);

    private bool CanUseImpact() =>
        Bot.HasInSpellZone(CardId.Impact, notDisabled: true, faceUp: true) && Enemy.GetFaceupMonsters().Count > 0
        && Enemy.GetMonsterCount() + Enemy.GetSpellCount() >= 2;

    private bool SlimeEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            AI.SelectCard(CardId.Eagle, CardId.Cobra, CardId.Alligator, CardId.Dragon);
            return true;
        }

        // 史莱姆的怪兽效果破坏鹰时能触发夺取，之后再苏生三星怪兽同调。
        var monster = Bot.GetFaceupMonsters()
            .Where(IsSmallGraydle)
            .OrderByDescending(c => c.IsCode(CardId.Eagle)).FirstOrDefault();
        if (monster == null) return false;
        var partner = Bot.GetSpells().FirstOrDefault(c => c.IsFaceup() && c.IsCode(CardId.Impact))
            ?? Bot.GetFaceupMonsters().FirstOrDefault(c => c != monster && IsSmallGraydle(c));
        if (partner == null) return false;

        // 满格时脚本先单选怪兽腾出区域，再单选另一张；有空位时一次选两张。
        if (Bot.GetMonstersInMainZone().Count == 5)
        {
            AI.SelectCard(monster);
            AI.SelectNextCard(partner);
        }
        else
            AI.SelectCard([monster, partner]);
        return true;
    }

    private bool ImpactEffect()
    {
        if (Card.Location != CardLocation.SpellZone || !Card.IsFaceup()) return UniqueFaceupSpell();
        if (Duel.Phase == DuelPhase.End)
        {
            if (Bot.HasInHandOrInGraveyard(CardId.Slime))
                AI.SelectCard(CardId.Eagle, CardId.Alligator, CardId.Cobra);
            else
                AI.SelectCard(CardId.Slime, CardId.Eagle, CardId.Alligator);
            return true;
        }

        // 撞击破坏短吻鳄时，保留对方最值得夺取的表侧怪兽。
        var alligator = Bot.GetFaceupMonsters().FirstOrDefault(c => c.IsCode(CardId.Alligator));
        if (alligator == null) return false;
        var keep = ControlTarget();
        var victim = Enemy.GetSpells().Concat(Enemy.GetMonsters())
            .FirstOrDefault(c => c != keep && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget());
        if (victim == null) return false;
        AI.SelectCard(alligator);
        AI.SelectNextCard(victim);
        return true;
    }

    private ClientCard ControlTarget() => Enemy.GetFaceupMonsters()
        .Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget()).MaxBy(c => c.Attack);

    private bool TakeControl()
    {
        var target = ControlTarget();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool SplitEffect()
    {
        if (Card.IsFaceup())
        {
            // 避免把已经同调出的灰篮龙换成两只小怪。眼镜蛇被陷阱破坏时还能夺取怪兽。
            if (Card.EquipTarget is not { Controller: 0 } equipped || !IsSmallGraydle(equipped) || CanFinishDirectly())
                return false;
            AI.SelectCard(CardId.Slime);
            AI.SelectNextCard(CardId.Eagle, CardId.Alligator, CardId.Cobra);
            return true;
        }
        var target = Bot.GetFaceupMonsters().Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeSpellTrapTarget())
            .OrderByDescending(c => c.IsCode(CardId.Cobra) && Enemy.GetMonsterCount() != 0)
            .ThenByDescending(c => c.Attack).FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool DragonEffect()
    {
        if (Card.Location == CardLocation.Grave)
        {
            AI.SelectCard(CardId.Dragon, CardId.Eagle, CardId.Slime);
            return true;
        }
        var targets = Enemy.GetMonsters().OrderByDescending(c => c.Attack).Concat(Enemy.GetSpells())
            .Where(c => !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget()).ToList();
        if (targets.Count == 0) return false;
        AI.SelectCard(targets);
        return true;
    }
}
