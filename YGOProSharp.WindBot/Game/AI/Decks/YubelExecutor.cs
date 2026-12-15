using WindBot.Game.AI.Decks.Yubel;

namespace WindBot.Game.AI.Decks;

[Deck("Yubel", "AI_Yubel")]
public partial class YubelExecutor : DefaultExecutor
{
    private readonly NightmareThrone _throne = new();
    private readonly SpiritGates _gates = new();
    private ChainInfo _tributeLink;

    private readonly List<int> _impermanenceColumns = [];
    private readonly List<ClientCard> _negateTargets = [];
    private readonly List<ClientCard> _removalTargets = [];
    private readonly List<ClientCard> _escapeTargets = [];

    public YubelExecutor(GameAI ai, Duel duel) : base(ai, duel)
    {
        // 王座检索优先于通用干扰。以下注册顺序决定同一询问的行动优先级。
        AddExecutor(ExecutorType.Activate, CardId.NIGHTMARE_THRONE, ActNightmareThroneSearch);
        AddExecutor(ExecutorType.Activate, _CardId.CalledByTheGrave, CalledbytheGraveActivate);
        AddExecutor(ExecutorType.Activate, _CardId.CrossoutDesignator, CrossoutDesignatorActivate);
        AddExecutor(ExecutorType.Activate, _CardId.InfiniteImpermanence, InfiniteImpermanenceActivate);
        AddExecutor(ExecutorType.Activate, _CardId.AshBlossom, AshBlossomActivate);
        AddExecutor(ExecutorType.Activate, _CardId.MaxxC, MaxxCActivate);

        // 尤贝尔与场上干扰
        AddExecutor(ExecutorType.Activate, CardId.SAMSARA_D_LOTUS, ReviveLotus);
        AddExecutor(ExecutorType.Activate, CardId.YUBEL);
        AddExecutor(ExecutorType.Activate, CardId.UNCHAINDEDABOMINATION, UnchainedAbominationActivate);
        AddExecutor(ExecutorType.Activate, CardId.PHANTOM_OF_YUBEL, CanRespondToLastChain);
        AddExecutor(ExecutorType.Activate, CardId.ABOMINABLE_CHAMBER, ActivateChamber);
        AddExecutor(ExecutorType.Activate, CardId.SP_LITTLE_KNIGHT, ActLittleKnight);
        AddExecutor(ExecutorType.Activate, CardId.DDD_WAVE_HIGH_KING_CAESAR, CanRespondToLastChain);
        AddExecutor(ExecutorType.Activate, CardId.FIENDSMITHS_DESIRAE, ActDesirae);
        AddExecutor(ExecutorType.Activate, CardId.VARUDASN_FINAL_BRINGER, ActVarudras);
        AddExecutor(ExecutorType.Activate, CardId.UNCHAINED_SOUL_OF_RAGE, ActRageQuickLink);
        AddExecutor(ExecutorType.Activate, CardId.FIENDSMITHS_PARADISE, ActParadise);

        // 刻魔展开
        AddExecutor(ExecutorType.Activate, CardId.FIENDSMITH_ENGRAVER, ActEngraverHand);
        AddExecutor(ExecutorType.Activate, CardId.FIENDSMITH_TRACT, ActTract);
        AddExecutor(ExecutorType.SpSummon, CardId.FABLED_LURRIE);
        AddExecutor(ExecutorType.SpSummon, CardId.FIENDSMITHS_REQUIEM, SummonRequiem);
        AddExecutor(ExecutorType.Activate, CardId.FIENDSMITHS_REQUIEM, ActivateRequiem);
        AddExecutor(ExecutorType.Activate, CardId.LACRIMA_CT, ActivateLacrima);
        AddExecutor(ExecutorType.Activate, CardId.FIENDSMITHS_REQUIEM, EquipRequiem);
        AddExecutor(ExecutorType.SpSummon, CardId.NECROQUIP, SummonNecroquip);
        AddExecutor(ExecutorType.Activate, CardId.FIENDSMITH_ENGRAVER, ActEngraverGY);
        AddExecutor(ExecutorType.SpSummon, CardId.DDD_WAVE_HIGH_KING_CAESAR);
        AddExecutor(ExecutorType.Activate, CardId.FIENDSMITH_ENGRAVER, ActEngraverField);
        AddExecutor(ExecutorType.Activate, CardId.LACRIMA_CT, ActivateLacrimaInGrave);

        // 王座、解门与通常召唤
        AddExecutor(ExecutorType.Activate, CardId.TERRAFORMING, SearchThrone);
        AddExecutor(ExecutorType.Activate, CardId.NIGHTMARE_THRONE, FollowUpThrone);
        AddExecutor(ExecutorType.Summon, CardId.DARK_BECKONING_BEAST, SummonDarkBeckoningBeast);
        AddExecutor(ExecutorType.Activate, CardId.DARK_BECKONING_BEAST, ActDarkBeckoningBeast);
        AddExecutor(ExecutorType.Activate, CardId.SPIRIT_GATES, SearchWithGates);
        AddExecutor(ExecutorType.Activate, CardId.SPIRIT_GATES, RecycleWithGates);
        AddExecutor(ExecutorType.Summon, CardId.SAMSARA_D_LOTUS, SummonLotus);
        AddExecutor(ExecutorType.Activate, CardId.SAMSARA_D_LOTUS, ActivateLotus);

        // 后续展开与连接召唤
        AddExecutor(ExecutorType.SpSummon, CardId.SPIRIT_OF_YUBEL);
        AddExecutor(ExecutorType.Activate, CardId.SPIRIT_OF_YUBEL);
        AddExecutor(ExecutorType.Activate, CardId.NIGHTMARE_PAIN, ActNightmarePainHand);
        AddExecutor(ExecutorType.Activate, CardId.NIGHTMARE_PAIN, ActNightmarePainEffect);
        AddExecutor(ExecutorType.Activate, CardId.GRUESOME_GRAVE_SQUIRMER, SummonGraveSquirmer);
        AddExecutor(ExecutorType.Activate, CardId.GRUESOME_GRAVE_SQUIRMER, ReviveWithGraveSquirmer);
        AddExecutor(ExecutorType.SpSummon, CardId.MOON_OF_THE_CLOSED_HEAVEN, SummonMoon);
        AddExecutor(ExecutorType.SpSummon, CardId.UNCHAINED_LORD_OF_YAMA, SummonYama);
        AddExecutor(ExecutorType.Activate, CardId.UNCHAINED_LORD_OF_YAMA, ActivateYama);
        AddExecutor(ExecutorType.Activate, CardId.UNCHAINED_LORD_OF_YAMA, ActivateYamaInGrave);
        AddExecutor(ExecutorType.SpSummon, CardId.UNCHAINED_SOUL_OF_RAGE, SummonRage);
        AddExecutor(ExecutorType.SpSummon, CardId.UNCHAINDEDABOMINATION, SummonAbomination);
        AddExecutor(ExecutorType.Activate, CardId.SHARVARA, ActSharvara);
        AddExecutor(ExecutorType.Activate, CardId.SHARVARA, ActSharvaraGY);

        // 补充展开与终场处理
        AddExecutor(ExecutorType.SpSummon, CardId.VARUDASN_FINAL_BRINGER);
        AddExecutor(ExecutorType.SpSummon, CardId.SALAMANGREAT_ALMIRAJ, AlmirajSummon);
        AddExecutor(ExecutorType.Activate, CardId.SPIRIT_GATES, ReviveWithGates);
        AddExecutor(ExecutorType.SpSummon, CardId.PHANTOM_OF_YUBEL, SummonPhantom);
        AddExecutor(ExecutorType.SpSummon, CardId.GUSTAVMAX);
        AddExecutor(ExecutorType.Activate, CardId.GUSTAVMAX);
        AddExecutor(ExecutorType.SpSummon, CardId.JUGGERNAUT);
        AddExecutor(ExecutorType.Activate, CardId.JUGGERNAUT);
        AddExecutor(ExecutorType.SpellSet, SpellSetCheck);
        AddExecutor(ExecutorType.Repos, MonsterRepos);
    }

    public override bool OnSelectHand() => true;

    private bool CanRespondToLastChain() => Duel.LastChainPlayer != 0;

    public override void OnChainSolved(int chainIndex)
    {
        // 被无效的连锁环也要清理。只结束本环的计划，保留仍在等待结算的其他效果。
        if (chainIndex > 0 && chainIndex <= Duel.CurrentChainInfo.Count)
        {
            var link = Duel.CurrentChainInfo[chainIndex - 1];
            if (ReferenceEquals(link, _tributeLink)) _tributeLink = null;
            if (_gates.Matches(link)) _gates.Reset();
            if (link.ActivatePlayer == 0 && link.IsActivateCode(CardId.NIGHTMARE_THRONE))
                _throne.Reset();

            if (link.ActivatePlayer == 1 && link.IsActivateCode(_CardId.InfiniteImpermanence)
                && !Duel.NegatedChainIndexList.Contains(chainIndex))
            {
                for (int i = 0; i < 5; i++)
                {
                    if (Enemy.SpellZone[i] != link.RelatedCard) continue;
                    _impermanenceColumns.Add(4 - i);
                    break;
                }
            }
        }
        base.OnChainSolved(chainIndex);
    }

    private void ClearChainState()
    {
        _escapeTargets.Clear();
        _negateTargets.Clear();
        _removalTargets.Clear();
        _tributeLink = null;
        _throne.Reset();
        _gates.Reset();
    }

    public override void OnChainEnd()
    {
        ClearChainState();
        base.OnChainEnd();
    }

    public override void OnNewTurn()
    {
        ClearChainState();
        _impermanenceColumns.Clear();
        _engraverGraveUsed = false;
        base.OnNewTurn();
    }
}
