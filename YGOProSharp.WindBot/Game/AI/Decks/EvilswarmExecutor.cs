namespace WindBot.Game.AI.Decks;

[Deck("Evilswarm", "AI_Evilswarm", "NotFinished")]
public class EvilswarmExecutor : DefaultExecutor
{
    public class CardId
    {
        public const int Heliotrope = _CardId.EvilswarmHeliotrope;
        public const int Castor = 79785958;
        public const int Mandragora = 8814959;
        public const int Kerykeion = 4756629;
        public const int RescueRabbit = 85138716;
        public const int Ophion = 91279700;
        public const int AntiSpellFragrance = 58921041;
        public const int DarkHole = _CardId.DarkHole;
        public const int CosmicCyclone = _CardId.CosmicCyclone;
        public const int InfestationPandemic = 27541267;
        public const int InfestationInfection = 35419032;
        public const int SolemnJudgment = _CardId.SolemnJudgment;
        public const int SolemnWarning = _CardId.SolemnWarning;
        public const int SolemnStrike = _CardId.SolemnStrike;
    }

    public EvilswarmExecutor(GameAI ai, Duel duel) : base(ai, duel)
    {
        AddRuleGroup(DeckRuleGroup.StandardRemoval);
        AddRuleGroup(DeckRuleGroup.SolemnTraps);
        AddExecutor(ExecutorType.SpellSet, CardId.InfestationPandemic, SetProtection);
        AddExecutor(ExecutorType.Activate, CardId.InfestationPandemic, ProtectSwarm);
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, DefaultMaxxC);
        AddExecutor(ExecutorType.Activate, CardId.InfestationInfection, ExchangeSwarm);
        AddExecutor(ExecutorType.GoToBattlePhase, () => CanFinishDirectly());

        AddExecutor(ExecutorType.SpSummon, CardId.Ophion);
        AddExecutor(ExecutorType.Activate, CardId.Ophion, SearchProtection);
        AddExecutor(ExecutorType.SpSummon, CardId.Mandragora);
        AddExecutor(ExecutorType.Summon, CardId.RescueRabbit, CanUseRabbit);
        AddExecutor(ExecutorType.Activate, CardId.RescueRabbit, SummonPair);
        AddExecutor(ExecutorType.Summon, CardId.Castor);
        AddExecutor(ExecutorType.Summon, CardId.Kerykeion, () => Bot.Graveyard.Count(IsSwarm) >= 2);
        AddExecutor(ExecutorType.Summon, CardId.Heliotrope);
        AddExecutor(ExecutorType.Summon, () => IsSwarm(Card));
        AddExecutor(ExecutorType.Activate, _CardId.AllureofDarkness, DefaultAllureofDarkness);
        AddExecutor(ExecutorType.Activate, DefaultDontChainMyself);
        AddExecutor(ExecutorType.SpSummon);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);
        AddExecutor(ExecutorType.SpellSet, () => !Card.IsCode(CardId.InfestationPandemic) && DefaultSpellSet());
    }

    private static bool IsSwarm(ClientCard card) =>
        card.HasSetcode(0xa) || card.IsCode(CardId.Heliotrope, CardId.Castor, CardId.Mandragora, CardId.Kerykeion, CardId.Ophion);

    private bool CanUseRabbit()
    {
        // 只利用客户端可靠追踪到的己方剩余数量，不检查牌堆顺序。
        var counts = Bot.SnapshotDeckCounts();
        return counts.GetValueOrDefault(CardId.Heliotrope) >= 2 && Bot.GetMonstersInMainZone().Count <= 3;
    }

    private bool SummonPair()
    {
        AI.SelectCard(CardId.Heliotrope);
        return true;
    }

    private bool SearchProtection()
    {
        // 最后一份素材维持俄菲翁的等级封锁。检索在解素材之后才发生。
        return Card.HasXyzMaterial(2) && !Card.IsDisabled();
    }

    private bool ExchangeSwarm()
    {
        if (Duel.LastChainPlayer == 0) return false;
        if (Card.IsFacedown()) return DefaultUniqueTrap();

        // 侵蚀感染只交换手里的重复怪兽或通常怪兽，保留双方共用场上的怪兽。
        var cost = Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Heliotrope))
            ?? Bot.Hand.FirstOrDefault(c => c.HasType(CardType.Monster) && IsSwarm(c)
                && Bot.Hand.Count(other => other.IsCode(c.Id)) > 1);
        if (cost == null) return false;

        bool Need(int id) => !Bot.HasInHand(id) && Bot.HasInDeck(id);
        int target = Bot.Graveyard.Count(IsSwarm) >= 2 && Need(CardId.Kerykeion) ? CardId.Kerykeion
            : Enemy.GetMonsterCount() > Bot.GetMonsterCount() && Need(CardId.Mandragora) ? CardId.Mandragora
            : Need(CardId.Castor) ? CardId.Castor : 0;
        if (target == 0) return false;

        AI.SelectCard(cost);
        AI.SelectNextCard(target);
        return true;
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (hint == HintMsg.AddToHand && min == 1 && max == 1 &&
            Duel.GetCurrentSolvingChainInfo() is { ActivatePlayer: 0 } chain && chain.IsActivateCode(CardId.Ophion))
        {
            int preferred = Bot.HasInHandOrInSpellZone(CardId.InfestationPandemic)
                ? CardId.InfestationInfection : CardId.InfestationPandemic;
            var target = cards.FirstOrDefault(c => c.IsCode(preferred));
            if (target != null) return [target];
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    // 速攻魔法盖下的当回合不能发动，先留在手里应对战斗阶段的陷阱。
    private bool SetProtection() => !Duel.MainPhase.CanBattlePhase && DefaultSpellSet();

    private bool ProtectSwarm()
    {
        var threat = Duel.GetCurrentChainCard();
        if (threat == null || Duel.LastChainPlayer != 1
            || Duel.CurrentChain.Any(c => c.Controller == 0 && c.IsCode(CardId.InfestationPandemic))) return false;
        var swarm = Bot.GetFaceupMonsters().Where(IsSwarm).ToList();
        if (swarm.Count == 0) return false;
        var targets = Duel.CurrentChainInfo.LastOrDefault()?.Targets ?? Duel.LastChainTargets;
        return threat.HasType(CardType.Spell | CardType.Trap) && swarm.Any(targets.Contains)
            || threat.IsCode(_CardId.DarkHole, _CardId.Raigeki, _CardId.TorrentialTribute)
            || threat.IsCode(_CardId.MirrorForce, _CardId.StormingMirrorForce, _CardId.QuakingMirrorForce)
                && swarm.Any(c => c.IsAttack());
    }
}
