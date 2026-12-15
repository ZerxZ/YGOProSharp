using WindBot.Game;
using WindBot.Game.AI;
using ClientCard = WindBot.Game.ClientCard;
using S = WindBot.Game.AI.Decks.SuperheavySamuraiExecutor.CardId;
using L = WindBot.Game.AI.Decks.LightswornExecutor.CardId;
using F = WindBot.Game.AI.Decks.FrogExecutor.CardId;
using H = WindBot.Game.AI.Decks.HorusExecutor.CardId;
using static YGOProSharp.Tests.TestSupport.WindBotEffectFrames;

namespace YGOProSharp.Tests;

public sealed class WindBotSamuraiRuleTests
{
    [Fact]
    public void SamuraiDecliningElfLeavesNeitherASelectorNorAMotorbikeLevelChange()
    {
        using var match = new WindBotRuleMatch("SuperheavySamurai");
        var elf = new ClientCard(S.Elf, CardLocation.MonsterZone, 5);
        var motorbike = new ClientCard(S.Motorbike, CardLocation.MonsterZone, 1);
        Assert.False(match.Activate(elf));
        Assert.False(match.AI.HaveSelectedCards());
        Assert.False(match.Activate(motorbike));

        match.Bot.Graveyard.Add(new(S.Motorbike, CardLocation.Grave, 0));
        Assert.True(match.Activate(elf));
        Assert.Equal(S.Motorbike, match.Preselected(HintMsg.SpSummon, CardLocation.Grave, S.Wagon, S.Motorbike));
        Assert.True(match.Activate(motorbike));
        Assert.False(match.Activate(motorbike));
    }

    [Fact]
    public void SamuraiScarecrowDiscardsDriverBeforeRevivingScalesForSoulpiercer()
    {
        using var match = new WindBotRuleMatch("SuperheavySamurai");
        match.Bot.Hand.Add(new(S.Wagon, CardLocation.Hand, 0));
        match.Bot.Hand.Add(new(S.PsyFrameDriver, CardLocation.Hand, 1));
        match.Bot.Graveyard.Add(new(S.Soulpiercer, CardLocation.Grave, 0));
        match.Bot.Graveyard.Add(new(S.Scales, CardLocation.Grave, 1));
        Assert.True(match.Activate(new(S.Scarecrow, CardLocation.MonsterZone, 5)));
        Assert.Equal(S.PsyFrameDriver, match.Preselected(HintMsg.Discard, CardLocation.Hand, S.Wagon, S.PsyFrameDriver));
        Assert.Equal(S.Scales, match.Preselected(HintMsg.SpSummon, CardLocation.Grave, S.Soulpiercer, S.Scales));
    }

    [Fact]
    public void SamuraiDecliningScalesKeepsTheNormalSummonAvailableForMotorbikeSearch()
    {
        using var match = new WindBotRuleMatch("SuperheavySamurai");
        match.Bot.Hand.Add(new(S.Wakaushi, CardLocation.Hand, 0));
        match.Rules.SetCard(ExecutorType.Summon, new(S.Scales, CardLocation.Hand, 1), 0);
        var rule = Assert.Single(match.Rules.Executors,
            entry => entry.Type == ExecutorType.Summon && entry.CardId == S.Scales);
        Assert.False(rule.Func());
        Assert.True(match.Activate(new(S.Motorbike, CardLocation.Hand, 2)));
        Assert.Equal(S.Soulpiercer, match.Preselected(HintMsg.AddToHand, CardLocation.Deck,
            S.Soulpeacemaker, S.Soulpiercer));
    }

    [Fact]
    public void SamuraiOnlyQueuesAnEquipmentSelectionWhenThereIsATarget()
    {
        using var match = new WindBotRuleMatch("SuperheavySamurai");
        var horns = new ClientCard(S.Soulhorns, CardLocation.Hand, 0);
        Assert.False(match.Activate(horns));
        Assert.False(match.AI.HaveSelectedCards());
        match.Bot.MonsterZone[0] = new(S.Masurawo, CardLocation.MonsterZone, 0);
        Assert.True(match.Activate(horns));
        Assert.Equal(S.Masurawo, match.Preselected(HintMsg.Equip, CardLocation.MonsterZone, S.Sarutobi, S.Masurawo));
    }

    [Fact]
    public void LightswornMichaelDeclinesRecyclingWhenNoOtherLightswornIsAvailable()
    {
        using var match = new WindBotRuleMatch("Lightsworn");
        match.Bot.Deck.Clear();
        var michael = new ClientCard(L.Michael, CardLocation.Grave, 0);
        match.Bot.Graveyard.Add(michael);
        Assert.False(match.Activate(michael));
        Assert.False(match.AI.HaveSelectedCards());
    }

    [Fact]
    public void LightswornPicksOnlyOfferedEnemyCardsForOurResolvingRyko()
    {
        using var match = new WindBotRuleMatch("Lightsworn");
        var ryko = new ClientCard(L.Ryko, CardLocation.MonsterZone, 0);
        var enemy = new ClientCard(Other, CardLocation.SpellZone, 1) { Controller = 1 };
        match.Duel.CurrentChainInfo = [new ChainInfo(ryko), new ChainInfo(ryko, 1, 0)];
        match.Duel.SolvingChainIndex = 2;
        Assert.Null(match.Rules.OnSelectCard([ryko, enemy], 1, 1, HintMsg.Destroy, false));
        match.Duel.SolvingChainIndex = 1;
        Assert.Same(enemy, match.Pick(HintMsg.Destroy, ryko, enemy));
        Assert.Null(match.Rules.OnSelectCard([ryko, enemy], 1, 1, HintMsg.Remove, false));
    }

    [Fact]
    public void BlueEyesUsesTheMelodySearchOnlyForItsOwnResolvingLink()
    {
        const int melody = 48800175, white = 89631139, alternative = 38517737;
        using var match = new WindBotRuleMatch("Blue-Eyes", "AI_BlueEyes");
        var spell = new ClientCard(melody, CardLocation.SpellZone, 0);
        ClientCard[] cards = [new(alternative, CardLocation.Deck, 0), new(alternative, CardLocation.Deck, 1),
            new(white, CardLocation.Deck, 2)];
        Assert.Null(match.Rules.OnSelectCard(cards, 1, 2, HintMsg.AddToHand, false));
        match.Duel.CurrentChainInfo = [new ChainInfo(spell)];
        match.Duel.SolvingChainIndex = 1;
        Assert.Null(match.Rules.OnSelectCard(cards, 1, 2, HintMsg.ToGrave, false));
        var selected = match.Rules.OnSelectCard(cards, 1, 2, HintMsg.AddToHand, false);
        Assert.Equal(new[] { cards[2], cards[0] }, selected);
        match.Bot.Hand.Add(new(white, CardLocation.Hand, 0));
        Assert.Equal(new[] { cards[0], cards[1] }, match.Rules.OnSelectCard(cards, 1, 2, HintMsg.AddToHand, false));
    }

    [Theory]
    [InlineData(0, 1, 8000, false)]
    [InlineData(4, 3, 8000, false)]
    [InlineData(0, 2, 2000, false)]
    [InlineData(0, 2, 2001, true)]
    [InlineData(3, 3, 2001, true)]
    public void BlueEyesSoulChargeRespectsSpaceTargetsAndSurvival(int occupied, int inGrave, int life, bool expected)
    {
        using var match = new WindBotRuleMatch("Blue-Eyes", "AI_BlueEyes");
        match.Bot.LifePoints = life;
        for (int i = 0; i < occupied; ++i)
            match.Bot.MonsterZone[i] = new(Other, CardLocation.MonsterZone, i);
        for (int i = 0; i < inGrave; ++i)
        {
            var card = new ClientCard(89631139, CardLocation.Grave, i);
            SetMonster(match, card, 8, 3000);
            match.Bot.Graveyard.Add(card);
        }
        Assert.Equal(expected, match.Activate(new(54447022, CardLocation.Hand, 0)));
        Assert.Equal(expected, match.AI.HaveSelectedCards());
    }

    [Fact]
    public void ZoodiacWhiptailRefillsTheExactDridentWithoutMaterials()
    {
        const int whiptail = 31755044, drident = 48905153;
        using var match = new WindBotRuleMatch("Zoodiac");
        match.Duel.Phase = DuelPhase.BattleStart;
        var full = new ClientCard(drident, CardLocation.MonsterZone, 0, (int)CardPosition.FaceUpAttack);
        var empty = new ClientCard(drident, CardLocation.MonsterZone, 1, (int)CardPosition.FaceUpAttack);
        full.Overlays.Add(Other);
        match.Bot.MonsterZone[0] = full;
        match.Bot.MonsterZone[1] = empty;
        Assert.True(match.Activate(new(whiptail, CardLocation.Hand, 0)));
        Assert.Same(empty, Assert.Single(match.AI.OnSelectCard([full, empty], 1, 1, HintMsg.Target, false)));
    }

    [Fact]
    public void RainbowUnexpectedDaiStopsMatchingTheHandAfterOurNormalSummon()
    {
        const int dai = 911883, shell = 18108166, trumpeter = 87979586;
        using var match = new WindBotRuleMatch("Rainbow");
        match.Bot.Hand.Add(new(trumpeter, CardLocation.Hand, 0));
        int Search()
        {
            Assert.True(match.Activate(new(dai, CardLocation.Hand, 1)));
            return match.Preselected(HintMsg.SpSummon, CardLocation.Deck, Other, shell, trumpeter);
        }
        match.Duel.LastSummonPlayer = 1;
        match.Rules.OnSummoning();
        Assert.Equal(trumpeter, Search());
        match.Duel.LastSummonPlayer = 0;
        match.Rules.OnSummoning();
        Assert.Equal(shell, Search());
        match.Rules.OnNewTurn();
        Assert.Equal(trumpeter, Search());
    }

    [Fact]
    public void ZexalInstantFusionIgnoresFacedownPartnersAndReservesLifePoints()
    {
        const int instantFusion = 1845204, flameSwordsman = 45231177, darkfireDragon = 17881964;
        using var match = new WindBotRuleMatch("Zexal Weapons");
        var hidden = new ClientCard(Other, CardLocation.MonsterZone, 0, (int)CardPosition.FaceDownDefence);
        var partner = new ClientCard(Target, CardLocation.MonsterZone, 1, (int)CardPosition.FaceUpAttack);
        SetMonster(match, hidden, 5, 1200);
        SetMonster(match, partner, 4, 1200);
        match.Bot.MonsterZone[0] = hidden;
        match.Bot.MonsterZone[1] = partner;
        match.Bot.LifePoints = 1000;
        Assert.False(match.Activate(new(instantFusion, CardLocation.Hand, 0)));
        Assert.False(match.AI.HaveSelectedCards());
        match.Bot.LifePoints = 1001;
        Assert.True(match.Activate(new(instantFusion, CardLocation.Hand, 0)));
        Assert.Equal(darkfireDragon, match.Preselected(HintMsg.SpSummon, CardLocation.Extra, flameSwordsman, darkfireDragon));
    }

    [Fact]
    public void FrogPotOfDualitySeeksWetlandsOnlyWhileTheFieldZoneIsEmpty()
    {
        using var match = new WindBotRuleMatch("Frog");
        int Search()
        {
            Assert.True(match.Activate(new(F.PotOfDuality, CardLocation.Hand, 0)));
            return match.Preselected(HintMsg.AddToHand, CardLocation.Deck, F.SwapFrog, F.DarkHole, F.Wetlands);
        }
        Assert.Equal(F.Wetlands, Search());
        match.Bot.SpellZone[5] = new(F.Wetlands, CardLocation.SpellZone, 5);
        Assert.Equal(F.DarkHole, Search());
    }

    [Fact]
    public void HorusRebornPrefersTheStrongestRevivableMonsterInEitherGraveyard()
    {
        using var match = new WindBotRuleMatch("Horus");
        var ally = new ClientCard(H.AlexandriteDragon, CardLocation.Grave, 0);
        var enemy = new ClientCard(Other, CardLocation.Grave, 0) { Controller = 1 };
        SetMonster(match, ally, 4, 2000);
        SetMonster(match, enemy, 8, 3000);
        match.Bot.Graveyard.Add(ally);
        match.Duel.Fields[1].Graveyard.Add(enemy);
        Assert.True(match.Activate(new(H.MonsterReborn, CardLocation.Hand, 0)));
        Assert.Same(enemy, Assert.Single(match.AI.OnSelectCard([ally, enemy], 1, 1, HintMsg.SpSummon, false)));
    }

    private static void SetMonster(WindBotRuleMatch match, ClientCard card, int level, int attack)
    {
        using var packet = new BinaryReader(new MemoryStream([
            .. Code((int)(Query.Type | Query.Level | Query.Attack)),
            .. Code((int)(CardType.Monster | CardType.Effect)), .. Code(level), .. Code(attack)]));
        card.Update(packet, match.Duel);
    }
}
