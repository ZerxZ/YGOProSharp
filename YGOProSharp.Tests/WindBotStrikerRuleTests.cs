using WindBot.Game;
using WindBot.Game.AI;
using WindBot.Game.AI.Decks;
using ClientCard = WindBot.Game.ClientCard;
using N = WindBot.Game.AI.Decks.NekrozExecutor.CardId;
using S = WindBot.Game.AI.Decks.SkyStrikerExecutor.CardId;
using T = WindBot.Game.AI.Decks.ST1732Executor.CardId;
using V = WindBot.Game.AI.Decks.VoicelessExecutor.CardId;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotStrikerRuleTests
{
    [Fact]
    public void MultiroleSetsDistinctNamesInPriorityOrderOnlyForOurChainLink()
    {
        using var match = new WindBotRuleMatch("SkyStriker");
        var engage = new ClientCard(S.Engage, CardLocation.Grave, 1);
        var duplicate = new ClientCard(S.Engage, CardLocation.Grave, 2);
        var anchor = new ClientCard(S.WidowAnchor, CardLocation.Grave, 0);
        ClientCard[] cards = [anchor, engage, duplicate];
        var multirole = new ClientCard(S.Multirole, CardLocation.SpellZone, 0);
        match.Duel.CurrentChainInfo = [new ChainInfo(multirole), new ChainInfo(multirole, 1, 0)];
        match.Duel.SolvingChainIndex = 2;
        Assert.Null(match.Rules.OnSelectCard(cards, 1, 3, HintMsg.Set, false));
        match.Duel.SolvingChainIndex = 1;
        Assert.Equal(new[] { engage, anchor }, match.Rules.OnSelectCard(cards, 1, 3, HintMsg.Set, false));
    }

    [Fact]
    public void JammingWavesDoesNotReserveTheSameSetCardTwiceInOneChain()
    {
        using var match = new WindBotRuleMatch("SkyStriker");
        var first = new ClientCard(0, CardLocation.SpellZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        var second = new ClientCard(0, CardLocation.SpellZone, 1, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        match.Duel.Fields[1].SpellZone[0] = first;
        match.Duel.Fields[1].SpellZone[1] = second;
        var waves = new ClientCard(S.JammingWaves, CardLocation.Hand, 0);
        foreach (var target in new[] { first, second })
        {
            Assert.True(match.Activate(waves));
            Assert.Same(target, Assert.Single(match.AI.OnSelectCard([second, first], 1, 1, HintMsg.Destroy, false)));
        }
        Assert.False(match.Activate(waves));
        match.Rules.OnChainEnd();
        Assert.True(match.Activate(waves));
        Assert.Same(first, Assert.Single(match.AI.OnSelectCard([second, first], 1, 1, HintMsg.Destroy, false)));
    }

    [Fact]
    public void SharkCannonOnlyBanishesTheMonsterTargetedByTheEnemyChain()
    {
        using var match = new WindBotRuleMatch("SkyStriker");
        var monster = new ClientCard(Target, CardLocation.Grave, 0) { Controller = 1 };
        SetType(match, monster, CardType.Monster);
        match.Duel.Fields[1].Graveyard.Add(monster);
        var revive = new ClientCard(Source, CardLocation.SpellZone, 0) { Controller = 1 };
        var chain = new ChainInfo(revive);
        chain.Targets.Add(monster);
        match.Duel.CurrentChain = [revive];
        match.Duel.CurrentChainInfo = [chain];
        match.Duel.LastChainPlayer = 1;
        Assert.False(match.Rules.OnSelectYesNo(S.SharkCannon * 16));
        Assert.True(match.Activate(new(S.SharkCannon, CardLocation.SpellZone, 0)));
        Assert.Same(monster, Assert.Single(match.AI.OnSelectCard(
            [new(Other, CardLocation.Grave, 1), monster], 1, 1, HintMsg.Remove, false)));
        Assert.False(match.Rules.OnSelectYesNo(S.SharkCannon * 16));
    }

    [Theory]
    [InlineData(true, CardPosition.FaceUpAttack)]
    [InlineData(false, CardPosition.FaceUpDefence)]
    public void WindaQueuesExactlyOneRecruitAndPosition(bool sphreezOnField, CardPosition expectedPosition)
    {
        const int winda = 54455435, gulldo = 65277087, egul = 91662792, sphreez = 29552709;
        using var match = new WindBotRuleMatch("PureWinds");
        if (sphreezOnField)
            match.Bot.MonsterZone[0] = new(sphreez, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
        Assert.True(match.Activate(new(winda, CardLocation.Grave, 0)));
        Assert.Equal(gulldo, match.Preselected(HintMsg.SpSummon, CardLocation.Deck, egul, gulldo));
        Assert.Equal(expectedPosition, match.AI.GetSelectedPosition());
        Assert.False(match.AI.HaveSelectedCards());
        Assert.False(match.AI.HaveSelectedPosition());
    }

    [Fact]
    public void BuddyForceSeparatesTheFieldTargetFromTheRevivalChoice()
    {
        const int buddyForce = 8608979, winda = 54455435, pilica = 71175527, sphreez = 29552709;
        using var match = new WindBotRuleMatch("PureWinds");
        match.Bot.MonsterZone[0] = new(sphreez, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
        match.Bot.Graveyard.Add(new(winda, CardLocation.Grave, 0));
        match.Bot.Graveyard.Add(new(pilica, CardLocation.Grave, 1));
        Assert.True(match.Activate(new(buddyForce, CardLocation.SpellZone, 0)));
        Assert.Equal(sphreez, match.Preselected(HintMsg.Target, CardLocation.MonsterZone, winda, sphreez));
        Assert.Equal(pilica, match.Preselected(HintMsg.SpSummon, CardLocation.Grave, winda, pilica));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void PhoenixReplacesALostTargetWithAnOfferedEnemyCard()
    {
        const int enforcer = 60461804;
        using var match = new WindBotRuleMatch("Brave");
        var phoenix = new ClientCard(enforcer, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
        match.Bot.MonsterZone[0] = phoenix;
        var ally = new ClientCard(Other, CardLocation.SpellZone, 0);
        var original = new ClientCard(0, CardLocation.SpellZone, 0, (int)CardPosition.FaceDownDefence) { Controller = 1 };
        match.Duel.Fields[1].SpellZone[0] = original;
        Assert.True(match.Activate(phoenix));
        match.Duel.CurrentChainInfo = [new ChainInfo(phoenix)];
        match.Duel.SolvingChainIndex = 1;
        Assert.Same(phoenix, match.Pick(HintMsg.Destroy, ally, phoenix));
        var replacement = new ClientCard(Target, CardLocation.MonsterZone, 1) { Controller = 1 };
        match.Duel.Fields[1].SpellZone[0] = null!;
        match.Duel.Fields[1].MonsterZone[1] = replacement;
        Assert.Same(replacement, match.Pick(HintMsg.Destroy, ally, replacement));
        Assert.Null(match.Rules.OnSelectCard([ally, replacement], 1, 1, HintMsg.Destroy, false));
    }

    [Fact]
    public void DracobackDeclinesWithoutAnOpponentCardAndDoesNotQueueANullTarget()
    {
        using var match = new WindBotRuleMatch("Brave");
        Assert.False(match.Activate(new(38745520, CardLocation.SpellZone, 0)));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void SaffiraInGraveSelectsTheRitualMonsterBeforeItsTribute()
    {
        using var match = new WindBotRuleMatch("Voiceless");
        match.Bot.Hand.Add(new(V.Sauravis, CardLocation.Hand, 0));
        match.Bot.Hand.Add(new(V.VVSkullGuard, CardLocation.Hand, 1));
        match.Bot.Hand.Add(new(V.Trias, CardLocation.Hand, 2));
        match.Bot.Hand.Add(new(V.Lo, CardLocation.Hand, 3));
        Assert.True(match.Activate(new(V.Saffira, CardLocation.Grave, 0), V.Saffira * 16 + 1));
        Assert.Equal(V.VVSkullGuard, match.Preselected(HintMsg.SpSummon, CardLocation.Hand, V.Sauravis, V.VVSkullGuard));
        Assert.Equal(V.Trias, match.Preselected(HintMsg.Release, CardLocation.Hand, V.Lo, V.Trias));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void VoicelessRegistersCalledByOnlyAfterAMonsterIsBanishedAndExpiresItNextTurnEnd()
    {
        using var match = new WindBotRuleMatch("Voiceless");
        var rules = Assert.IsType<VoicelessExecutor>(match.Rules);
        var calledBy = new ClientCard(V.CalledBy, CardLocation.SpellZone, 0);
        var enemySpell = new ClientCard(Source, CardLocation.SpellZone, 0) { Controller = 1 };
        var spell = new ClientCard(Other, CardLocation.Grave, 0) { Controller = 1 };
        var monster = new ClientCard(Target, CardLocation.Grave, 1) { Controller = 1 };
        SetType(match, spell, CardType.Spell);
        SetType(match, monster, CardType.Monster);
        match.Duel.Fields[1].Graveyard.Add(spell);
        match.Duel.Fields[1].Graveyard.Add(monster);
        match.Duel.LastChainPlayer = 1;
        match.Duel.CurrentChain = [enemySpell];
        match.Duel.ChainTargets = [spell];
        Assert.False(match.Activate(calledBy));
        match.Duel.ChainTargets = [spell, monster];
        Assert.True(match.Activate(calledBy));
        Assert.Same(monster, Assert.Single(match.AI.OnSelectCard([spell, monster], 1, 1, HintMsg.Remove, false)));
        Assert.Equal(0, rules.CheckCalledbytheGrave(Target));
        match.Duel.CurrentChainInfo = [new ChainInfo(calledBy)];
        match.Duel.SolvingChainIndex = 1;
        rules.OnMove(monster, 1, (int)CardLocation.Grave, 1, (int)CardLocation.Removed);
        Assert.Equal(2, rules.CheckCalledbytheGrave(Target));
        match.Duel.Turn++;
        rules.OnNewTurn();
        Assert.Equal(1, rules.CheckCalledbytheGrave(Target));
        match.Duel.Turn++;
        rules.OnNewTurn();
        Assert.Equal(0, rules.CheckCalledbytheGrave(Target));
    }

    [Fact]
    public void LittleKnightSkipsEscapeWhenNoFriendlyMonsterIsAttackingOrTargeted()
    {
        using var match = new WindBotRuleMatch("Voiceless");
        match.Duel.Player = 1;
        match.Bot.MonsterZone[0] = new(V.Lo, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpDefence);
        Assert.False(match.Activate(new(V.SPLittleKnight, CardLocation.MonsterZone, 1), V.SPLittleKnight * 16 + 1));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void KleinantPrefersTheHandCopyOfTheSameMonster()
    {
        using var match = new WindBotRuleMatch("ST1732");
        var field = new ClientCard(T.Bitron, CardLocation.MonsterZone, 0);
        var hand = new ClientCard(T.Bitron, CardLocation.Hand, 0);
        match.Bot.Hand.Add(hand);
        match.Bot.MonsterZone[0] = field;
        Assert.True(match.Activate(new(T.Kleinant, CardLocation.MonsterZone, 1)));
        Assert.Same(hand, Assert.Single(match.AI.OnSelectCard([field, hand], 1, 1, HintMsg.DestroyReplace, false)));
    }

    [Fact]
    public void MoonMirrorShieldDoesNotOverrideUnrelatedTwoOptionPrompts()
    {
        using var match = new WindBotRuleMatch("ST1732");
        Assert.Equal(-1, match.Rules.OnSelectOption([123, 456]));
        match.Duel.CurrentChainInfo = [new ChainInfo(new ClientCard(T.MoonMirrorShield, CardLocation.Grave, 0))];
        match.Duel.SolvingChainIndex = 1;
        Assert.Equal(1, match.Rules.OnSelectOption([123, 456]));
    }

    [Fact]
    public void ManjuCompletesKaleidoscopeWithUnicoreEvenWhenShuritIsMissing()
    {
        using var match = new WindBotRuleMatch("Nekroz");
        match.Bot.Hand.Add(new(N.Kaleidoscope, CardLocation.Hand, 0));
        Assert.True(match.Activate(new(N.TenThousandHands, CardLocation.MonsterZone, 0)));
        Assert.Equal(N.Unicore, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, N.Valkyrus, N.Unicore));
    }

    [Fact]
    public void BrionacFindsClausolasToReachAMissingRitualSpell()
    {
        using var match = new WindBotRuleMatch("Nekroz");
        match.Bot.Hand.Add(new(N.Shurit, CardLocation.Hand, 0));
        Assert.True(match.Activate(new(N.Brionac, CardLocation.Hand, 1)));
        Assert.Equal(N.Clausolas, match.Preselected(HintMsg.AddToHand, CardLocation.Deck, N.Unicore, N.Clausolas));
    }

    private static void SetType(WindBotRuleMatch match, ClientCard card, CardType type)
    {
        using var packet = new BinaryReader(new MemoryStream([.. Code((int)Query.Type), .. Code((int)type)]));
        card.Update(packet, match.Duel);
    }
}
