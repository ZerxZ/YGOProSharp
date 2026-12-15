using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;
using ClientCard = WindBot.Game.ClientCard;
using Id = WindBot.Game.AI.Decks.YubelExecutor.CardId;

namespace YGOProSharp.Tests;

public sealed class WindBotYubelTests
{
    // 使用内置执行器的实际规则顺序，不依赖外部卡库、脚本或私有方法名。
    private sealed class Match : IDisposable
    {
        private readonly WindBotTestMatch _match = new(null);
        public YubelExecutor Bot { get; }
        public ClientField Field => Bot.Duel.Fields[0];

        public Match()
        {
            Bot = new YubelExecutor(_match.Legacy.AI, _match.Legacy.Duel);
            Bot.Duel.Phase = DuelPhase.Main1;
        }

        public bool TryAction(ClientCard card, ExecutorType type = ExecutorType.Activate, int description = 0)
        {
            Bot.SetCard(type, card, description);
            return Bot.Executors.Any(rule => rule.Type == type && rule.CardId == card.Id
                && (rule.Func == null || rule.Func()));
        }

        public void Resolve(int code, int player = 0)
        {
            var card = player == 0 && Field.SpellZone[0]?.Id == code
                ? Field.SpellZone[0]
                : new ClientCard(code, CardLocation.SpellZone, 0) { Controller = player };
            Bot.Duel.CurrentChain = [card];
            Bot.Duel.CurrentChainInfo = [new ChainInfo(card)];
            Bot.Duel.SolvingChainIndex = 1;
        }

        public ClientCard? Pick(int hint, params ClientCard[] cards)
        {
            var result = Bot.OnSelectCard(cards, 1, 1, hint, false);
            return result == null ? null : Assert.Single(result);
        }

        public void Dispose() => _match.Dispose();
    }

    [Fact]
    public void ThroneSearchAcceptsRepeatedConfirmationAndDeclinesDestruction()
    {
        using var match = new Match();
        match.Field.SetInitialDeck([TestNamedCard(Id.SAMSARA_D_LOTUS)]);
        Assert.True(match.TryAction(new(Id.NIGHTMARE_THRONE, CardLocation.Hand, 0)));
        match.Resolve(Id.NIGHTMARE_THRONE);
        Assert.True(match.Bot.OnSelectYesNo(0));
        Assert.True(match.Bot.OnSelectYesNo(0));
        var spirit = new ClientCard(Id.SPIRIT_OF_YUBEL, CardLocation.Deck, 0);
        var lotus = new ClientCard(Id.SAMSARA_D_LOTUS, CardLocation.Deck, 1);
        Assert.Same(lotus, match.Pick(HintMsg.AddToHand, spirit, lotus));
        Assert.False(match.Bot.OnSelectYesNo(0));
        Assert.Null(match.Pick(HintMsg.AddToHand, spirit, lotus));
        match.Bot.OnChainEnd();
        match.Resolve(Id.NIGHTMARE_THRONE);
        Assert.True(match.Bot.OnSelectYesNo(0));
        Assert.Same(spirit, match.Pick(HintMsg.AddToHand, lotus, spirit));
    }

    [Fact]
    public void InterruptedThroneCannotConsumeAnotherLinksSearch()
    {
        using var match = new Match();
        match.Resolve(Id.NIGHTMARE_THRONE);
        Assert.True(match.Bot.OnSelectYesNo(0));
        var spirit = new ClientCard(Id.SPIRIT_OF_YUBEL, CardLocation.Deck, 0);
        match.Resolve(Id.NIGHTMARE_THRONE, player: 1);
        Assert.Null(match.Pick(HintMsg.AddToHand, spirit));
        match.Bot.OnNewTurn();
        match.Resolve(Id.NIGHTMARE_THRONE);
        Assert.Null(match.Pick(HintMsg.AddToHand, spirit));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TributeBelongsToOneYubelResolution(bool interrupted)
    {
        using var match = new Match();
        var lotus = new ClientCard(Id.SAMSARA_D_LOTUS, CardLocation.MonsterZone, 0);
        match.Field.MonsterZone[0] = lotus;
        match.Resolve(Id.YUBEL);
        Assert.True(match.Bot.OnSelectYesNo(match.Bot.Util.GetStringId(Id.YUBEL, 2)));
        if (interrupted)
        {
            match.Bot.OnChainEnd();
            match.Resolve(Id.SPIRIT_GATES);
        }
        Assert.Same(interrupted ? null : lotus, match.Pick(HintMsg.Release, lotus));
        Assert.Null(match.Pick(HintMsg.Release, lotus));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GatesDiscardsSpiritForRevivalAndForgetsTheCostOnResolution(bool endChain)
    {
        using var match = new Match();
        var spirit = new ClientCard(Id.SPIRIT_OF_YUBEL, CardLocation.Hand, 1);
        var spare = new ClientCard(Id.CHAOS_SUMMONING_BEAST, CardLocation.Hand, 0);
        match.Field.Hand.Add(spare);
        match.Field.Hand.Add(spirit);
        var gates = match.Field.SpellZone[0] = new(Id.SPIRIT_GATES, CardLocation.SpellZone, 0);
        Assert.True(match.TryAction(gates));
        match.Resolve(Id.SPIRIT_GATES);
        Assert.Same(spirit, match.Pick(HintMsg.Discard, spare, spirit));
        var revived = new ClientCard(Id.SPIRIT_OF_YUBEL, CardLocation.Grave, 1);
        Assert.Same(revived, match.Pick(HintMsg.SpSummon, new ClientCard(Id.YUBEL, CardLocation.Grave, 0), revived));
        if (endChain)
            match.Bot.OnChainEnd();
        else
            match.Bot.OnChainSolved(1);
        match.Resolve(Id.SPIRIT_GATES);
        Assert.Null(match.Pick(HintMsg.Discard, spare, spirit));
    }

    [Fact]
    public void GatesPaysBeforeChainingAndRevivesAfterOpponentHasResolved()
    {
        const int gates = Id.SPIRIT_GATES, spare = Id.CHAOS_SUMMONING_BEAST, spirit = Id.SPIRIT_OF_YUBEL;
        using var match = new WindBotTestMatch(null, executor: "Yubel",
            deck: new("test", [gates, spare, spirit, Id.YUBEL], [], [], []));
        match.Feed([(byte)GameMessage.NewTurn, 0]);
        match.Feed([(byte)GameMessage.NewPhase, (byte)DuelPhase.Main1, 0]);
        match.Feed([(byte)GameMessage.Draw, 0, 4, .. Code(gates), .. Code(spare), .. Code(spirit), .. Code(Id.YUBEL)]);
        MoveFromHand(match, gates, 0, CardLocation.SpellZone, 0);
        MoveFromHand(match, Id.YUBEL, 2, CardLocation.Grave, 0);

        // 两个起动效果同时出现时，不能把回收永续魔法的描述当成苏生。
        int revive = gates * 16;
        var reply = match.Ask([(byte)GameMessage.SelectIdleCmd, 0, 0, 0, 0, 0, 0, 2,
            .. Code(gates), 0, (byte)CardLocation.SpellZone, 0, .. Code(revive + 1),
            .. Code(gates), 0, (byte)CardLocation.SpellZone, 0, .. Code(revive), 0, 1, 0]);
        Assert.Equal(Code((1 << 16) | (int)ClassicIdleCommand.Activate), reply);
        Assert.Equal(1, Select(match, CardLocation.Hand, HintMsg.Discard, spare, spirit));
        MoveFromHand(match, spirit, 1, CardLocation.Grave, 1);
        Activate(match, gates, desc: revive, trigger: CardLocation.SpellZone);
        Activate(match, Id.SPIRIT_GATES, side: 1, link: 2);
        match.Feed([(byte)GameMessage.ChainSolving, 2]);
        match.Feed([(byte)GameMessage.ChainSolved, 2]);
        match.Feed([(byte)GameMessage.ChainSolving, 1]);
        Assert.Equal(1, Select(match, CardLocation.Grave, HintMsg.SpSummon, Id.YUBEL, spirit));
        match.Feed([(byte)GameMessage.ChainSolved, 1]);
        match.Feed([(byte)GameMessage.ChainEnd]);
    }

    [Fact]
    public void GatesIgnoresNegatedResolutionAndCannotReuseItsRevivalPlan()
    {
        using var match = new Match();
        var gates = match.Field.SpellZone[0] = new(Id.SPIRIT_GATES, CardLocation.SpellZone, 0);
        var spirit = new ClientCard(Id.SPIRIT_OF_YUBEL, CardLocation.Grave, 0);
        match.Field.Hand.Add(new ClientCard(Id.FIENDSMITHS_PARADISE, CardLocation.Hand, 0));
        match.Field.Graveyard.Add(spirit);
        Assert.False(match.TryAction(gates, description: match.Bot.Util.GetStringId(Id.SPIRIT_GATES, 1)));
        Assert.True(match.TryAction(gates, description: match.Bot.Util.GetStringId(Id.SPIRIT_GATES, 0)));
        match.Resolve(Id.SPIRIT_GATES);
        match.Bot.Duel.NegatedChainIndexList.Add(1);
        Assert.Null(match.Pick(HintMsg.SpSummon, spirit));
        match.Bot.OnChainSolved(1);
        match.Bot.Duel.NegatedChainIndexList.Clear();
        match.Resolve(Id.SPIRIT_GATES);
        Assert.Null(match.Pick(HintMsg.SpSummon, spirit));
    }

    [Fact]
    public void ThroneOnlyUsesTheOriginalSearchLinkAndASingleLegalChoice()
    {
        using var match = new Match();
        match.Resolve(Id.NIGHTMARE_THRONE);
        Assert.True(match.Bot.OnSelectYesNo(0));
        var lotus = new ClientCard(Id.SAMSARA_D_LOTUS, CardLocation.Deck, 0);
        var spirit = new ClientCard(Id.SPIRIT_OF_YUBEL, CardLocation.Deck, 1);
        Assert.Null(match.Bot.OnSelectCard([lotus, spirit], 2, 2, HintMsg.AddToHand, false));
        var original = match.Bot.Duel.CurrentChainInfo;
        match.Resolve(Id.NIGHTMARE_THRONE);
        Assert.Null(match.Pick(HintMsg.AddToHand, lotus, spirit));
        match.Bot.Duel.CurrentChainInfo = original;
        Assert.Same(spirit, match.Pick(HintMsg.AddToHand, lotus, spirit));
    }

    private static void Update(Match match, ClientCard card, Query fields, params int[] values)
    {
        using var reader = new BinaryReader(new MemoryStream([.. Code((int)fields), .. values.SelectMany(Code)]));
        card.Update(reader, match.Bot.Duel);
    }

    [Fact]
    public void ImpermanenceTracksTheMirroredColumnOnlyUntilTheNextTurn()
    {
        using var match = new Match();
        const int impermanence = 10045474;
        match.Resolve(impermanence, player: 1);
        var duel = match.Bot.Duel;
        duel.Fields[1].SpellZone[1] = duel.CurrentChain[0];
        var safe = match.Field.SpellZone[1] = new(Id.NIGHTMARE_PAIN, CardLocation.SpellZone, 1);
        var blocked = match.Field.SpellZone[3] = new(Id.SPIRIT_GATES, CardLocation.SpellZone, 3);
        Update(match, safe, Query.Type, (int)CardType.Spell);
        Update(match, blocked, Query.Type, (int)CardType.Spell);
        match.Bot.SetCard(ExecutorType.Activate, safe, 0);
        match.Bot.OnChainSolved(1);
        match.Bot.OnChainEnd();
        Assert.False(match.Bot.CheckSpellWillBeNegate(target: safe));
        Assert.True(match.Bot.CheckSpellWillBeNegate(target: blocked));
        match.Bot.OnNewTurn();
        Assert.False(match.Bot.CheckSpellWillBeNegate(target: blocked));
    }

    [Theory]
    [InlineData(0, Id.SPIRIT_OF_YUBEL)]
    [InlineData(Id.SPIRIT_OF_YUBEL - 1, Id.SPIRIT_OF_YUBEL - 1)]
    [InlineData(Id.YUBEL, Id.SPIRIT_OF_YUBEL)]
    public void CrossoutOnlyUsesAliasesForAlternateArtwork(int alias, int expected)
    {
        using var match = new Match();
        const int crossout = 65681983;
        var enemy = new ClientCard(Id.SPIRIT_OF_YUBEL, CardLocation.Hand, 0) { Controller = 1 };
        Update(match, enemy, Query.Alias, alias);
        match.Bot.Duel.CurrentChain.Add(enemy);
        match.Bot.Duel.LastChainPlayer = 1;
        match.Field.SetInitialDeck([TestNamedCard(expected)]);
        Assert.True(match.TryAction(new(crossout, CardLocation.SpellZone, 0)));
        Assert.Equal(expected, match.Bot.AI.OnAnnounceCard([]));
    }

    [Fact]
    public void EnemyTargetPriorityBreaksTiesByAttackThenFieldOrder()
    {
        using var match = new Match();
        var zone = match.Bot.Duel.Fields[1].MonsterZone;
        for (int i = 0; i < 4; i++)
        {
            var card = zone[i] = new(101 + i, CardLocation.MonsterZone, i, (int)CardPosition.FaceUpAttack) { Controller = 1 };
            var type = i == 0 ? CardType.Monster : CardType.Monster | CardType.Fusion;
            int attack = i switch { 0 => 3500, 1 => 1000, _ => 2000 };
            Update(match, card, Query.Type | Query.Attack, (int)type, attack);
        }
        Assert.Same(zone[2], match.Bot.GetProblematicEnemyMonster(attack: 1500));
        match.Resolve(Id.UNCHAINDEDABOMINATION);
        Assert.Same(zone[0], match.Pick(HintMsg.Destroy, zone[2], zone[0]));
    }

    [Fact]
    public void RageKeepsYamaAndEquippedMonstersAndPrefersCheapMaterials()
    {
        using var match = new Match();
        var zone = match.Field.MonsterZone;
        zone[0] = new(Id.UNCHAINED_LORD_OF_YAMA, CardLocation.MonsterZone, 0);
        zone[1] = new(Id.PHANTOM_OF_YUBEL, CardLocation.MonsterZone, 1);
        zone[2] = new(Id.SHARVARA, CardLocation.MonsterZone, 2);
        zone[2].EquipCards.Add(new(Id.FIENDSMITHS_REQUIEM, CardLocation.SpellZone, 0));
        zone[3] = new(Id.YUBEL, CardLocation.MonsterZone, 3);
        var rage = new ClientCard(Id.UNCHAINED_SOUL_OF_RAGE, CardLocation.Extra, 0);
        Assert.False(match.TryAction(rage, ExecutorType.SpSummon));
        zone[4] = new(Id.FABLED_LURRIE, CardLocation.MonsterZone, 4);
        zone[5] = new(Id.SAMSARA_D_LOTUS, CardLocation.MonsterZone, 5);
        Assert.True(match.TryAction(rage, ExecutorType.SpSummon));
        var selected = match.Bot.AI.OnSelectCard(zone.Take(6).ToList(), 2, 2, HintMsg.LinkMaterial, false);
        Assert.Equal([zone[4], zone[5]], selected);
    }
}
