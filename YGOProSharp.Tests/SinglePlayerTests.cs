using WindBot;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.SinglePlayer;

namespace YGOProSharp.Tests;

public sealed class SinglePlayerTests
{
    private static readonly YdkDeckData Deck = new("test", Enumerable.Repeat(1001, 40).ToArray(), [], [], []);
    private static readonly int Monster = (int)(CardType.Monster | CardType.Normal);

    private static LocalDuel Create(IOcgRuntime runtime, bool checkDeck = false)
    {
        var cards = TestRepository(TestCard(1001, Monster, level: 4, race: 1, attribute: 1, attack: 2000, defense: 1000));
        var names = TestNamedRepository(TestNamedCard(1001, Monster, level: 4, race: 1, attribute: 1,
            attack: 2000, defense: 1000, name: "测试怪兽"));
        var scripts = new InMemoryScriptProvider();
        foreach (var name in new[] { "constant.lua", "utility.lua", "procedure.lua" })
            scripts.RegisterText(name, "-- stub");
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(cards), scripts));
        return LocalDuel.Create(new LocalDuelResources(runtime.DuelFactory, cards, names),
            new GameOptions { NoCheckDeck = !checkDeck, StartLp = 2000 });
    }

    private static WindBotInfo Opponent(WindBotPlayer? strategy = null) =>
        new() { Deck = "AI_Yubel", DeckData = Deck, Hand = 1, Strategy = strategy };

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ManualMatchPlaysThroughToResultWithBothClassicEngines(bool managed)
    {
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime(() => null) : new NativeOcgRuntime();
        using var duel = Create(runtime);
        var observed = new List<BotObservation>();
        var bot = new WindBotPlayer((board, action) =>
        {
            observed.Add(board);
            return BotSkills.SummonStrongest(board, action);
        }, BotSkills.DirectAttack);
        duel.Start(Deck, Opponent(bot));
        bool testedPrompt = false;
        for (int i = 0; i < 500 && !duel.IsEnded; ++i)
        {
            var view = duel.Tick();
            Assert.DoesNotContain(view.OpponentSide.Hand, card => card.Code != 0);
            if (view.PendingPrompt is not { } prompt)
                continue;
            if (!testedPrompt)
            {
                duel.Pause();
                Assert.Same(view, duel.Tick());
                Assert.Throws<InvalidOperationException>(() => duel.SubmitAction(prompt.PromptId, 0));
                duel.Resume();
                Assert.False(duel.SubmitAction(prompt.PromptId - 1, 0).Success);
                Assert.False(duel.SubmitAction(prompt.PromptId, 99).Success);
                testedPrompt = true;
            }
            int pick = prompt.PromptType switch
            {
                "rock_paper_scissors" => 1,
                "select_turn_order" => 0,
                "select_idle_cmd" => prompt.Choices.Single(c => c.Kind == "to_end_phase").ActionIndex,
                _ => 0
            };
            var result = duel.SubmitAction(prompt.PromptId, pick);
            Assert.True(result.Success, result.Message);
            Assert.False(duel.SubmitAction(prompt.PromptId, pick).Success);
        }
        Assert.True(testedPrompt);
        Assert.True(duel.IsEnded, string.Join(" / ", duel.View.RecentEvents));
        Assert.Equal("Defeat", duel.View.DuelResult);
        Assert.Contains(observed, board => board.Hand.Contains(1001));
        Assert.Contains(observed, board => board.Phase == DuelPhase.BattleStep || board.Phase == DuelPhase.BattleStart);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OneAdvisedSummonReachesTheFieldInALocalDuel(bool managed)
    {
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime(() => null) : new NativeOcgRuntime();
        var advisor = new BotAdvisor(seat: 1);
        var opponent = Opponent();
        opponent.Advisor = advisor;
        bool submitted = false;
        using (var duel = Create(runtime))
        {
            duel.Start(Deck, opponent);
            PlayFirstTurns(duel, () =>
            {
                if (advisor.GetContext() is not { } view)
                    return false;
                if (!submitted)
                    submitted = advisor.TrySubmit(view.DuelId, view.Version, "summon_strongest");
                return view.Self.MonsterCount > 0;
            });
            Assert.True(submitted);
            Assert.Equal(1, advisor.GetContext()?.Self.MonsterCount);
            Assert.Null(advisor.GetContext().PendingTactic);
            Assert.DoesNotContain(duel.View.OpponentSide.Hand, card => card.Code != 0);
        }
        Assert.Null(advisor.GetContext());
    }

    [Fact]
    public void PlayerDeckRejectedByRoomStopsBeforeStartingBot()
    {
        using var runtime = new EgoOcgRuntime(() => null);
        using var duel = Create(runtime, checkDeck: true);
        var invalid = Deck with { Main = [1001] };
        var error = Assert.Throws<InvalidOperationException>(() => duel.Start(invalid, Opponent()));
        Assert.Contains("卡组", error.Message);
        Assert.Throws<ObjectDisposedException>(() => duel.Tick());
    }

    [Fact]
    public void UnknownExecutorAndMissingCardsFailDuringStart()
    {
        using var runtime = new EgoOcgRuntime(() => null);
        using var duel = Create(runtime);
        var bot = Opponent();
        bot.Deck = "not-registered";
        Assert.Throws<ArgumentException>(() => duel.Start(Deck, bot));
        Assert.Throws<ObjectDisposedException>(() => duel.Tick());

        using var otherRuntime = new EgoOcgRuntime(() => null);
        using var other = Create(otherRuntime);
        var invalid = Opponent();
        invalid.DeckData = Deck with { Main = [9999] };
        Assert.Throws<ArgumentException>(() => other.Start(Deck, invalid));
    }

    [Fact]
    public void ManualMatchCanSurrenderAndReleaseWithoutBackgroundLoop()
    {
        using var runtime = new EgoOcgRuntime(() => null);
        using var duel = Create(runtime);
        duel.Start(Deck, Opponent());
        for (int i = 0; i < 50 && duel.View.TurnCount == 0; ++i)
        {
            if (duel.Tick().PendingPrompt is { } prompt)
                duel.SubmitAction(prompt.PromptId, prompt.PromptType == "rock_paper_scissors" ? 1 : 0);
        }
        Assert.True(duel.View.TurnCount > 0);
        duel.Surrender();
        for (int i = 0; i < 20 && !duel.IsEnded; ++i)
            duel.Tick();
        Assert.True(duel.IsEnded);
        Assert.Equal("Defeat", duel.View.DuelResult);
        Assert.Same(duel.View, duel.Tick());
        duel.Dispose();
        Assert.Throws<ObjectDisposedException>(() => duel.Tick());
    }

    public enum SearchEffect { Direct, WithCost, WithGraveTarget, OptionalPair }

    [Theory]
    [InlineData(true, SearchEffect.Direct)]
    [InlineData(false, SearchEffect.Direct)]
    [InlineData(true, SearchEffect.WithCost)]
    [InlineData(false, SearchEffect.WithCost)]
    [InlineData(true, SearchEffect.WithGraveTarget)]
    [InlineData(false, SearchEffect.WithGraveTarget)]
    [InlineData(true, SearchEffect.OptionalPair)]
    [InlineData(false, SearchEffect.OptionalPair)]
    public void SearchPlanResolvesThroughClassicEngine(bool managed, SearchEffect effect)
    {
        bool payCost = effect != SearchEffect.Direct;
        bool targetInGrave = effect is SearchEffect.WithGraveTarget or SearchEffect.OptionalPair;
        int count = effect == SearchEffect.OptionalPair ? 2 : 1;
        const int spell = 98501012, target = 1002, discard = 1003;
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime() : new NativeOcgRuntime();
        var cards = TestRepository(TestCard(1001, Monster), TestCard(target, Monster),
            TestCard(discard, Monster), TestCard(spell, (int)CardType.Spell));
        var names = TestNamedRepository(TestNamedCard(1001, Monster), TestNamedCard(target, Monster),
            TestNamedCard(discard, Monster), TestNamedCard(spell, (int)CardType.Spell));
        var scripts = new InMemoryScriptProvider();
        foreach (var name in new[] { "constant.lua", "utility.lua", "procedure.lua" })
            scripts.RegisterText(name, "-- stub");
        scripts.RegisterText("c98501012.lua", $$"""
            function c98501012.initial_effect(c)
                local e = Effect.CreateEffect(c)
                e:SetType(0x10)
                e:SetCode(1002)
                e:SetDescription(123)
                local count = {{count}}
                if {{(payCost ? "true" : "false")}} then
                    e:SetCost(function(e, tp, eg, ep, ev, re, r, rp, chk)
                        if chk == 0 then return Duel.GetFieldGroupCount(tp, 2, 0) > count end
                        Duel.Hint(3, tp, 501)
                        local cost = Duel.SelectMatchingCard(tp, nil, tp, 2, 0, count, count, nil)
                        Duel.SendtoGrave(cost, 0x4001)
                    end)
                end
                if {{(targetInGrave ? "true" : "false")}} then
                    e:SetProperty(0x10)
                    e:SetTarget(function(e, tp, eg, ep, ev, re, r, rp, chk)
                        if chk == 0 then return true end
                        Duel.Hint(3, tp, 551)
                        Duel.SelectTarget(tp, nil, tp, 16, 0, count, count, nil)
                    end)
                end
                e:SetOperation(function(e, tp)
                    if {{(targetInGrave ? "true" : "false")}} and not Duel.GetFirstTarget() then return end
                    if count == 2 and not Duel.SelectYesNo(tp, 456) then return end
                    Duel.Hint(3, tp, 506)
                    local g = Duel.SelectMatchingCard(tp, nil, tp, 1, 0, count, count, nil)
                    Duel.SendtoHand(g, tp, 0x40)
                end)
                c:RegisterEffect(e)
            end
            """);
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(cards), scripts));

        bool searched = false;
        bool discarded = false;
        int normalSelections = 0;
        int optionalQuestions = 0;
        var player = new WindBotPlayer((board, action) =>
        {
            searched |= board.Hand.Count(code => code == target) == count;
            discarded |= board.Graveyard.Count(code => code == discard) == count && !board.Hand.Contains(discard);
            if (action.Kind == BotActionKind.AcceptEffect && action.Description == 456)
                optionalQuestions++;
            if (action.Kind == BotActionKind.SelectCard)
            {
                normalSelections++;
                return action.CardCode == 1001 ? 1 : null;
            }
            return action.Kind == BotActionKind.EndPhase ? 1 : null;
        });
        if (payCost)
        {
            var steps = new List<BotEffectStep> { BotEffectStep.Discard(discard).Take(count) };
            if (targetInGrave)
                steps.Add(BotEffectStep.TargetInGrave(discard).Take(count));
            var search = BotEffectStep.Search(target).Take(count);
            steps.Add(effect == SearchEffect.OptionalPair ? search.Optional(456) : search);
            player = player.WithEffectPlans(new BotEffectPlan(spell, CardLocation.Hand, 123, 100, [.. steps]));
        }
        else
            player = player.WithSearchPlans(new BotSearchPlan(spell, 100, target));
        var bot = Opponent(player);
        int[] main = Deck.Main.ToArray();
        main[0] = spell;
        Array.Fill(main, discard, 2, count);
        Array.Fill(main, target, 20, count);
        bot.DeckData = Deck with { Main = main };
        using var duel = LocalDuel.Create(new LocalDuelResources(runtime.DuelFactory, cards, names),
            new GameOptions { NoCheckDeck = true, NoShuffleDeck = true });
        duel.Start(Deck, bot);
        PlayFirstTurns(duel, () => searched);
        Assert.Equal(0, normalSelections);
        Assert.True(searched, string.Join(" / ", duel.View.RecentEvents));
        Assert.Equal(payCost, discarded);
        Assert.Equal(effect == SearchEffect.OptionalPair ? 1 : 0, optionalQuestions);
    }

    [Theory]
    [InlineData(true, false, null)]
    [InlineData(false, false, null)]
    [InlineData(true, true, null)]
    [InlineData(false, true, null)]
    [InlineData(true, true, "combo.lua")]
    [InlineData(false, true, "combo.lua")]
    [InlineData(true, true, "combo.ers")]
    [InlineData(false, true, "combo.ers")]
    public void SearchThenActivateUsesTwoActualChainWindows(bool managed, bool planAhead, string? script)
    {
        const string combo = """
            plan_search(98501013, 100, {1002, 98501014})
            then_search(98501014, 80, 1002, 3)
            """;
        if (script == "combo.ers" && !NLuaRuntime.Instance.IsEraScriptAvailable)
        {
            Assert.Throws<NotSupportedException>(() => new LuaBotSkill(NLuaRuntime.Instance, combo, script));
            return;
        }
        const int first = 98501013, second = 98501014, target = 1002;
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime() : new NativeOcgRuntime();
        var cards = TestRepository(TestCard(1001, Monster), TestCard(target, Monster),
            TestCard(first, (int)CardType.Spell), TestCard(second, (int)CardType.Spell));
        var names = TestNamedRepository(TestNamedCard(1001, Monster), TestNamedCard(target, Monster),
            TestNamedCard(first, (int)CardType.Spell), TestNamedCard(second, (int)CardType.Spell));
        var scripts = new InMemoryScriptProvider();
        foreach (var name in new[] { "constant.lua", "utility.lua", "procedure.lua" })
            scripts.RegisterText(name, "-- stub");
        foreach (var (code, max) in new[] { (first, 1), (second, 3) })
            scripts.RegisterText($"c{code}.lua", $$"""
                function c{{code}}.initial_effect(c)
                    local e = Effect.CreateEffect(c)
                    e:SetType(0x10)
                    e:SetCode(1002)
                    e:SetDescription(123)
                    e:SetOperation(function(e, tp)
                        Duel.Hint(3, tp, 506)
                        local cards = Duel.SelectMatchingCard(tp, nil, tp, 1, 0, 1, {{max}}, nil)
                        Duel.SendtoHand(cards, tp, 0x40)
                    end)
                    c:RegisterEffect(e)
                end
                """);
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(cards), scripts));

        bool completed = false;
        int fallbackSelections = 0;
        var follow = new BotEffectPlan(second, CardLocation.Hand, 123, 80, BotEffectStep.Search(target).TakeBetween(1, 3));
        // 启用资源规划时，把最终目标放在优先级首位。Bot 要留到第二步再取它。
        var opener = planAhead ? new BotSearchPlan(first, 100, target, second).Then(follow).PlanAhead()
            : new BotSearchPlan(first, 100, second).Then(follow);
        using var skill = script == null ? null : new LuaBotSkill(NLuaRuntime.Instance, combo, script);
        var strategy = skill?.Player ?? new WindBotPlayer().WithEffectPlans(opener);
        var bot = Opponent(strategy.WithSkills((board, action) =>
        {
            completed |= board.Hand.Count(id => id == target) == 2 && !board.Hand.Contains(second);
            if (action.Kind == BotActionKind.SelectCard)
                fallbackSelections++;
            return action.Kind == BotActionKind.EndPhase ? 1 : null;
        }));
        int[] main = Deck.Main.ToArray();
        main[0] = first;
        main[10] = second;
        main[20] = main[21] = target;
        bot.DeckData = Deck with { Main = main };
        using var duel = LocalDuel.Create(new LocalDuelResources(runtime.DuelFactory, cards, names),
            new GameOptions { NoCheckDeck = true, NoShuffleDeck = true });
        duel.Start(Deck, bot);
        PlayFirstTurns(duel, () => completed);
        Assert.Equal(0, fallbackSelections);
        Assert.True(completed, string.Join(" / ", duel.View.RecentEvents));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void SearchThenSummonResolvesTheMonsterTrigger(bool managed, bool forced)
    {
        const int spell = 98501015, starter = 98501016, target = 1002;
        const int effectMonster = (int)(CardType.Monster | CardType.Effect);
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime() : new NativeOcgRuntime();
        var cards = TestRepository(TestCard(1001, Monster), TestCard(target, Monster),
            TestCard(spell, (int)CardType.Spell), TestCard(starter, effectMonster));
        var names = TestNamedRepository(TestNamedCard(1001, Monster), TestNamedCard(target, Monster),
            TestNamedCard(spell, (int)CardType.Spell), TestNamedCard(starter, effectMonster));
        var scripts = new InMemoryScriptProvider();
        foreach (var name in new[] { "constant.lua", "utility.lua", "procedure.lua" })
            scripts.RegisterText(name, "-- stub");
        foreach (int code in new[] { spell, starter })
            scripts.RegisterText($"c{code}.lua", $$"""
                function c{{code}}.initial_effect(c)
                    local e = Effect.CreateEffect(c)
                    e:SetType({{(code == spell ? 0x10 : forced ? 0x201 : 0x81)}})
                    e:SetCode({{(code == spell ? 1002 : 1100)}})
                    e:SetDescription({{(code == spell ? 123 : 456)}})
                    e:SetOperation(function(e, tp)
                        Duel.Hint(3, tp, 506)
                        local cards = Duel.SelectMatchingCard(tp, nil, tp, 1, 0, 1, 1, nil)
                        Duel.SendtoHand(cards, tp, 0x40)
                    end)
                    c:RegisterEffect(e)
                end
                """);
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(cards), scripts));

        bool completed = false;
        int fallbackSelections = 0;
        var trigger = new BotEffectPlan(starter, CardLocation.MonsterZone, 456, 70, BotEffectStep.Search(target));
        var summon = new BotSummonPlan(starter, 80, trigger) { AcceptGenericPrompt = true };
        var opener = new BotSearchPlan(spell, 100, starter).ThenSummon(summon);
        var bot = Opponent(new WindBotPlayer((board, action) =>
        {
            completed |= board.Monsters.Any(m => m.Code == starter) && board.Hand.Contains(target);
            if (action.Kind == BotActionKind.SelectCard)
                fallbackSelections++;
            return action.Kind is BotActionKind.EndPhase or BotActionKind.PassChain ? 1 : null;
        }).WithEffectPlans(opener));
        int[] main = Deck.Main.ToArray();
        main[0] = spell;
        main[10] = starter;
        main[20] = target;
        bot.DeckData = Deck with { Main = main };
        using var duel = LocalDuel.Create(new LocalDuelResources(runtime.DuelFactory, cards, names),
            new GameOptions { NoCheckDeck = true, NoShuffleDeck = true });
        duel.Start(Deck, bot);
        PlayFirstTurns(duel, () => completed);
        Assert.True(completed, string.Join(" / ", duel.View.RecentEvents));
        Assert.Equal(0, fallbackSelections);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FusionSelectsTheIntendedExtraMonsterAndSpendsOnlyThePlannedMaterials(bool managed)
    {
        const int spell = 98501017, fusion = 98501018, second = 98501019;
        const int type = (int)(CardType.Monster | CardType.Fusion);
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime() : new NativeOcgRuntime();
        var cards = TestRepository(TestCard(1001, Monster), TestCard(1002, Monster), TestCard(1003, Monster),
            TestCard(spell, (int)CardType.Spell), TestCard(fusion, type), TestCard(second, type));
        var names = TestNamedRepository(TestNamedCard(1001, Monster), TestNamedCard(1002, Monster),
            TestNamedCard(1003, Monster), TestNamedCard(spell, (int)CardType.Spell),
            TestNamedCard(fusion, type), TestNamedCard(second, type));
        var scripts = new InMemoryScriptProvider();
        foreach (var name in new[] { "constant.lua", "utility.lua", "procedure.lua" })
            scripts.RegisterText(name, "-- stub");
        foreach (int id in new[] { fusion, second })
            scripts.RegisterText($"c{id}.lua", $"function c{id}.initial_effect(c) end");
        scripts.RegisterText("c98501017.lua", """
            function c98501017.initial_effect(c)
                local e = Effect.CreateEffect(c)
                e:SetType(0x10)
                e:SetCode(1002)
                e:SetDescription(123)
                e:SetOperation(function(e, tp)
                    Duel.Hint(3, tp, 509)
                    local fc = Duel.SelectMatchingCard(tp, nil, tp, 64, 0, 1, 1, nil):GetFirst()
                    Duel.Hint(3, tp, 511)
                    local mg = Duel.SelectMatchingCard(tp, nil, tp, 2, 0, 2, 2, nil)
                    fc:SetMaterial(mg)
                    Duel.SendtoGrave(mg, 0x40048)
                    Duel.SpecialSummon(fc, 0x43000000, tp, tp, false, false, 1)
                end)
                c:RegisterEffect(e)
            end
            """);
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(cards), scripts));

        bool completed = false;
        int fallbackSelections = 0;
        var materials = new BotMaterialPlan(BotMaterialKind.Fusion, 1002, 1003);
        var plan = new BotEffectPlan(spell, CardLocation.Hand, 123, 80, BotEffectStep.Fusion(materials, fusion));
        var bot = Opponent(new WindBotPlayer((board, action) =>
        {
            completed |= board.Monsters.Any(m => m.Code == fusion) && board.Graveyard.Contains(1002)
                && board.Graveyard.Contains(1003) && !board.Graveyard.Contains(1001);
            if (action.Kind == BotActionKind.SelectCard)
                fallbackSelections++;
            return action.Kind == BotActionKind.EndPhase ? 1 : null;
        }).WithEffectPlans(plan));
        int[] main = Deck.Main.ToArray();
        main[0] = spell;
        main[3] = 1002;
        main[4] = 1003;
        bot.DeckData = Deck with { Main = main, Extra = [second, fusion] };
        using var duel = LocalDuel.Create(new LocalDuelResources(runtime.DuelFactory, cards, names),
            new GameOptions { NoCheckDeck = true, NoShuffleDeck = true });
        duel.Start(Deck, bot);
        PlayFirstTurns(duel, () => completed);
        Assert.True(completed, string.Join(" / ", duel.View.RecentEvents));
        Assert.Equal(0, fallbackSelections);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PlannedBattleWinsOverAnOpposingMonsterInOneTurn(bool managed)
    {
        const int defender = 1001, attacker = 1002;
        using IOcgRuntime runtime = managed ? new EgoOcgRuntime(() => null) : new NativeOcgRuntime();
        var cards = TestRepository(TestCard(defender, Monster, level: 4, attack: 1000, defense: 500),
            TestCard(attacker, Monster, level: 4, attack: 2500, defense: 500));
        var names = TestNamedRepository(TestNamedCard(defender, Monster, level: 4, attack: 1000, defense: 500),
            TestNamedCard(attacker, Monster, level: 4, attack: 2500, defense: 500));
        var scripts = new InMemoryScriptProvider();
        foreach (var name in new[] { "constant.lua", "utility.lua", "procedure.lua" })
            scripts.RegisterText(name, "-- stub");
        runtime.Initialize(new OcgRuntimeOptions(".", "script", "cards.cdb", new RepositoryCardDataProvider(cards), scripts));

        bool sawDefender = false;
        int fallbackTargets = 0;
        var strategy = new WindBotPlayer(BotSkills.SummonStrongest, (board, action) =>
        {
            if (action.Kind == BotActionKind.Attack)
                sawDefender |= board.OpponentMonsters.Any(m => m.Code == defender && m.Attack == 1000);
            if (action.Kind == BotActionKind.SelectCard)
                fallbackTargets++;
            // 若战斗策略未接管，直接退出战斗，防止普通执行器掩盖问题。
            return action.Kind is BotActionKind.MainPhaseTwo or BotActionKind.EndPhase ? 10 : null;
        }).WithBattlePlan(new(100) { EnterBattleScore = 50 });
        var bot = Opponent(strategy);
        bot.DeckData = Deck with { Main = Enumerable.Repeat(attacker, 40).ToArray() };
        using var duel = LocalDuel.Create(new LocalDuelResources(runtime.DuelFactory, cards, names),
            new GameOptions { NoCheckDeck = true, StartLp = 1500 });
        duel.Start(Deck, bot);
        bool summoned = false;
        for (int i = 0; i < 300 && !duel.IsEnded && duel.View.TurnCount < 3; ++i)
        {
            if (duel.Tick().PendingPrompt is not { } prompt)
                continue;
            int pick = 0;
            if (prompt.PromptType == "rock_paper_scissors")
                pick = 1;
            if (prompt.PromptType == "select_idle_cmd")
            {
                pick = prompt.Choices.First(c => c.Kind == (summoned ? "to_end_phase" : "summon")).ActionIndex;
                summoned = true;
            }
            var result = duel.SubmitAction(prompt.PromptId, pick);
            Assert.True(result.Success, result.Message);
        }
        Assert.True(sawDefender, string.Join(" / ", duel.View.RecentEvents));
        Assert.Equal(0, fallbackTargets);
        Assert.Equal("Defeat", duel.View.DuelResult);
    }

    private static void PlayFirstTurns(LocalDuel duel, Func<bool> completed)
    {
        for (int i = 0; i < 300 && !duel.IsEnded && !completed() && duel.View.TurnCount < 3; ++i)
        {
            var view = duel.Tick();
            if (view.PendingPrompt is not { } prompt)
                continue;
            int pick = prompt.PromptType switch
            {
                "rock_paper_scissors" => 1,
                "select_idle_cmd" => prompt.Choices.Single(c => c.Kind == "to_end_phase").ActionIndex,
                _ => 0
            };
            var result = duel.SubmitAction(prompt.PromptId, pick);
            Assert.True(result.Success, result.Message);
        }
    }
}
