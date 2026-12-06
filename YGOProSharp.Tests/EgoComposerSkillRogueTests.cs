using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Formats;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoComposerSkillRogueTests
{
    [Fact]
    public void ComposerDocumentJsonRoundTripSynthesizesTextAndExecutesCardBlueprint()
    {
        const uint aceCode = 99300001U;
        const uint searchTargetCode = 99300002U;

        EgoComposerDocument doc = new()
        {
            EntityKind = EgoComposerEntityKind.Card,
            Key = "ego:starlight_composer_ace",
            CardCode = aceCode,
            Name = "星辉构筑师",
            Slots =
            [
                new EgoComposerSlotSpec
                {
                    Trigger = "ignition_mzone",
                    HardOncePerTurn = true,
                    Costs = [new EgoComposerActionSpec { Kind = "pay_lp", Amount = 500 }],
                    Actions =
                    [
                        new EgoComposerActionSpec { Kind = "search_deck", CardKind = "monster", Amount = 1 },
                        new EgoComposerActionSpec { Kind = "boost_atk", Amount = 600, Flag = false }
                    ]
                },
                new EgoComposerSlotSpec
                {
                    Trigger = "when_chaining",
                    HardOncePerTurn = true,
                    Conditions = [new EgoComposerConditionSpec { Kind = "opp_chaining", Amount = 1 }],
                    Actions = [new EgoComposerActionSpec { Kind = "negate_chain", Flag = true }]
                }
            ]
        };

        string json = doc.ToJson();
        EgoComposerDocument reloaded = EgoComposerDocument.FromJson(json);
        string psct = reloaded.SynthesizeChineseText();
        AssertTrue(psct.Contains("这个卡名的①②的效果1回合各能使用1次。", StringComparison.Ordinal));
        AssertTrue(psct.Contains("支付500基本分才能发动", StringComparison.Ordinal));
        AssertTrue(psct.Contains("那个发动无效并破坏", StringComparison.Ordinal));

        EgoCardBlueprint blueprint = reloaded.CompileCardBlueprint();
        string ers = EgoCardLuaGenerator.GenerateEraScriptFromBlueprint(blueprint);
        string edoLua = EgoCardLuaGenerator.GenerateFromBlueprint(blueprint, EgoLuaApiTarget.EdoCompat);
        string ygoLua = EgoCardLuaGenerator.GenerateFromBlueprint(blueprint, EgoLuaApiTarget.YgoCompat);
        string erc = reloaded.EmitErcConfig();

        AssertTrue(ers.Contains("export function initial_effect(c: Card)", StringComparison.Ordinal));
        AssertTrue(edoLua.Contains("local s,id=GetID()", StringComparison.Ordinal));
        AssertTrue(ygoLua.Contains($"function c{aceCode}.initial_effect(c)", StringComparison.Ordinal));
        AssertTrue(erc.Contains("card \"ego:starlight_composer_ace\"", StringComparison.Ordinal));

        EgoScriptRegistry registry = new();
        registry.RegisterBlueprint(blueprint);

        Dictionary<uint, EgoCardData> cardDb = new()
        {
            [aceCode] = EgoCardData.CreateSimpleMonster(aceCode, 1800, 1200, 4, CardAttribute.Light, EgoRace.Spellcaster),
            [searchTargetCode] = EgoCardData.CreateSimpleMonster(searchTargetCode, 1500, 1000, 4, CardAttribute.Light, EgoRace.Warrior)
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = code => cardDb.TryGetValue(code, out EgoCardData? d) ? d : null,
            ScriptRegistry = registry
        });

        EgoCard ace = duel.AddCard(aceCode, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.AddCard(searchTargetCode, 0, 0, CardLocation.Deck);
        duel.AddCard(searchTargetCode, 0, 0, CardLocation.Deck);
        duel.AddCard(searchTargetCode, 1, 1, CardLocation.Deck);

        duel.Start();
        while (duel.CurrentPrompt is not EgoIdlePrompt && !duel.IsEnded)
            duel.Step();

        EgoIdlePrompt idle = (EgoIdlePrompt)duel.CurrentPrompt!;
        AssertEqual(1, idle.Activatable.Count);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        duel.Step();

        // 若对手无二速卡，连锁自动结算完毕
        while (duel.CurrentChain.Count > 0 && !duel.IsEnded)
            duel.Step();

        AssertEqual(7500, duel.Players[0].LifePoints);
        AssertEqual(2400, ace.GetAttack());
        AssertTrue(duel.Players[0].Hand.Any(static c => c.Code == searchTargetCode));
    }

    [Fact]
    public void RuleSpeedSkillExecutesOpeningHookAndUnchainableMainPhaseConjure()
    {
        const uint fillerCode = 99300010U;
        const uint blueEyesCode = 89631139U;

        EgoComposerDocument skillDoc = new()
        {
            EntityKind = EgoComposerEntityKind.Skill,
            Key = "ego:skill_destiny_conjure",
            Name = "命运印卡：苍穹龙临",
            Character = "海马濑人",
            SkillSpeed = EgoSkillSpeed.Rule,
            Slots =
            [
                new EgoComposerSlotSpec
                {
                    Trigger = "skill_opening",
                    OncePerDuel = true,
                    Actions = [new EgoComposerActionSpec { Kind = "recover", Amount = 1000, Player = EgoTargetPlayer.Self }]
                },
                new EgoComposerSlotSpec
                {
                    Trigger = "skill_main",
                    HardOncePerTurn = true,
                    OncePerDuel = true,
                    Conditions = [new EgoComposerConditionSpec { Kind = "lp_deficit", Amount = 2000 }],
                    Costs = [new EgoComposerActionSpec { Kind = "discard_hand", Amount = 1 }],
                    Actions =
                    [
                        new EgoComposerActionSpec
                        {
                            Kind = "conjure_card",
                            CardCode = blueEyesCode,
                            CardName = "青眼白龙",
                            Zone = "hand",
                            Stamp = new EgoComposerStampSpec
                            {
                                Key = "stamp:dragon_might",
                                Name = "苍穹龙威",
                                AttackDelta = 500,
                                Keywords = ["pierce"]
                            }
                        }
                    ]
                }
            ]
        };

        Dictionary<uint, EgoCardData> db = new()
        {
            [fillerCode] = EgoCardData.CreateSimpleSpell(fillerCode),
            [blueEyesCode] = EgoCardData.CreateSimpleMonster(blueEyesCode, 3000, 2500, 8, CardAttribute.Light, EgoRace.Dragon)
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 2,
            Team1StartHand = 1,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null
        });

        for (int i = 0; i < 5; i++)
        {
            duel.AddCard(fillerCode, 0, 0, CardLocation.Deck);
            duel.AddCard(fillerCode, 1, 1, CardLocation.Deck);
        }

        duel.RegisterSkill(0, skillDoc.CompileSkillDefinition());
        duel.Start();

        // 开局规则钩子：8000 -> 9000 LP
        AssertEqual(9000, duel.Players[0].LifePoints);

        while (duel.CurrentPrompt is not EgoIdlePrompt && !duel.IsEnded)
            duel.Step();

        // 此时 LP = 9000（高于 StartingLp - 2000 = 6000），技能尚不可发动
        EgoIdlePrompt initialIdle = (EgoIdlePrompt)duel.CurrentPrompt!;
        AssertEqual(0, initialIdle.ActivatableSkills?.Count ?? 0);

        // 受到 3500 伤害（LP 变为 5500，比开局 8000 减少 2500 >= 2000）
        duel.Damage(0, 3500, EgoReason.Effect);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        duel.Step();
        // 推进对手回合结束回到玩家 0 主要阶段
        while (!(duel.CurrentPrompt is EgoIdlePrompt p && p.Player == 0) && !duel.IsEnded)
        {
            if (duel.CurrentPrompt is EgoIdlePrompt oppIdle)
                duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
            duel.Step();
        }

        EgoIdlePrompt readyIdle = (EgoIdlePrompt)duel.CurrentPrompt!;
        AssertEqual(1, readyIdle.ActivatableSkills?.Count ?? 0);

        duel.DrainEvents();
        duel.Messages.Clear();

        // 发动规则级四速技能：不入连锁直接结算，丢 1 手卡并凭空印出 3500 攻贯通青眼白龙
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ActivateSkill, 0));
        duel.Step();

        AssertEqual(0, duel.CurrentChain.Count);
        IReadOnlyList<EgoDuelEvent> events = duel.DrainEvents();
        AssertTrue(events.Any(static e => e is EgoSkillActivatedEvent { Speed: EgoSkillSpeed.Rule }));

        IReadOnlyList<EgoMessageFrame> frames = duel.Messages.DrainFrames();
        AssertTrue(frames.Any(static f => f.MessageType == GameMessage.Hint && f.RawMessage[1] == 200));

        EgoCard? conjuredDragon = duel.Players[0].Hand.FirstOrDefault(static c => c.Code == blueEyesCode);
        AssertTrue(conjuredDragon is not null);
        AssertEqual(3500, conjuredDragon!.GetAttack());
        AssertTrue(conjuredDragon.HasActiveEffect(EgoEffectCode.Pierce) || conjuredDragon.AppliedStamps.Count == 1);

        // 决斗中 1 次限制生效，再次进入空闲提示不可重复发动
        while (duel.CurrentPrompt is not EgoIdlePrompt && !duel.IsEnded)
            duel.Step();
        EgoIdlePrompt afterSkillIdle = (EgoIdlePrompt)duel.CurrentPrompt!;
        AssertEqual(0, afterSkillIdle.ActivatableSkills?.Count ?? 0);
    }

    [Fact]
    public void RoguelikeInstanceStampIsolatesTwinCopiesAndRelicCountersTriggerAutomatically()
    {
        const uint twinWarriorCode = 99300020U;

        // 故意返回同一个共享 EgoCardData 实例，验证 EgoDuel 内部强制 Clone 隔离
        EgoCardData sharedTemplate = EgoCardData.CreateSimpleMonster(twinWarriorCode, 1800, 1200, 4, CardAttribute.Fire, EgoRace.Warrior);

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = code => code == twinWarriorCode ? sharedTemplate : null
        });

        for (int i = 0; i < 5; i++)
        {
            duel.AddCard(twinWarriorCode, 0, 0, CardLocation.Deck);
            duel.AddCard(twinWarriorCode, 1, 1, CardLocation.Deck);
        }

        EgoCard copyA = duel.AddCard(twinWarriorCode, 0, 0, CardLocation.Hand);
        EgoCard copyB = duel.AddCard(twinWarriorCode, 0, 0, CardLocation.Hand);

        EgoCardStamp berserkStamp = new()
        {
            Key = "stamp:berserk_800",
            Name = "狂战刻印",
            AttackDelta = 800,
            LevelDelta = 1,
            GrantedKeywords = [EgoEffectCode.Pierce]
        };

        duel.ApplyStamp(copyA, berserkStamp);

        // 仅 copyA 获得 +800 ATK、+1 星与贯通印记，copyB 与原始模板完全不受污染
        AssertEqual(2600, copyA.Data.Attack);
        AssertEqual(5, (int)copyA.Data.Level);
        AssertEqual(1, copyA.AppliedStamps.Count);

        AssertEqual(1800, copyB.Data.Attack);
        AssertEqual(4, (int)copyB.Data.Level);
        AssertEqual(0, copyB.AppliedStamps.Count);
        AssertEqual(1800, sharedTemplate.Attack);

        // 装备肉鸽圣遗物：每累计 2 次特殊召唤成功，抽 1 张并回复 500 LP
        EgoRelicInstance relic = duel.RegisterRelic(0, new EgoRelicDefinition
        {
            Key = "ego:relic_summon_engine",
            Name = "召唤共鸣圣杯",
            Rarity = "legendary",
            TriggerEvent = EgoEffectCode.EventSpSummonSuccess,
            EveryNTriggers = 2,
            Actions =
            [
                new DrawAction(EgoTargetPlayer.Self, 1),
                new RecoverAction(EgoTargetPlayer.Self, 500)
            ]
        });

        duel.Start();
        while (duel.CurrentPrompt is not EgoIdlePrompt && !duel.IsEnded)
            duel.Step();

        // 第 1 次特召（copyB）：进度 1/2，尚未触发
        AssertTrue(duel.SpecialSummon(copyB, 0, CardPosition.FaceUpAttack));
        AssertEqual(1, relic.ProgressCounter);
        AssertEqual(0, relic.TotalTriggers);
        AssertEqual(8000, duel.Players[0].LifePoints);

        // 第 2 次特召（copyA）：进度达到 2/2，自动触发圣遗物！
        int handBefore = duel.Players[0].Hand.Count;
        AssertTrue(duel.SpecialSummon(copyA, 0, CardPosition.FaceUpAttack));
        AssertEqual(0, relic.ProgressCounter);
        AssertEqual(1, relic.TotalTriggers);
        AssertEqual(8500, duel.Players[0].LifePoints);
        AssertEqual(handBefore - 1 + 1, duel.Players[0].Hand.Count);
        AssertTrue(copyA.HasActiveEffect(EgoEffectCode.Pierce));
        AssertTrue(!copyB.HasActiveEffect(EgoEffectCode.Pierce));
    }

    [Fact]
    public void ErcLoaderSupportsSkillAndRelicConfigKindsInIsolatedEgoCatalog()
    {
        if (!EgoErcLoader.IsAvailable)
            return;

        const string ercSource = """
            skill "ego:destiny_draw" {
                name: "命运抽卡",
                speed: "rule",
                character: "暗游戏",
                max_uses_per_turn: 1,
                max_uses_per_duel: 1,
                desc: "基本分减少2000以上时发动。"
            }

            relic "ego:astral_watch" {
                name: "星界魔导怀表",
                rarity: "legendary",
                trigger: "on_spsummon",
                every_n: 2,
                desc: "每特召2次抽1张卡。"
            }
            """;

        EgoContentCatalog catalog = new();
        EgoErcLoadResult result = EgoErcLoader.LoadIntoCatalog(catalog, ercSource, "ego/skills/test.erc");
        AssertTrue(result.Success);
        AssertTrue(catalog.TryGetSkill("ego:destiny_draw", out EgoSkillManifest? skill) && skill is not null);
        AssertEqual((int)EgoSkillSpeed.Rule, (int)skill!.Speed);
        AssertEqual("暗游戏", skill.Character ?? string.Empty);

        AssertTrue(catalog.TryGetRelic("ego:astral_watch", out EgoRelicManifest? relic) && relic is not null);
        AssertEqual("legendary", relic!.Rarity);
        AssertEqual(2, relic.EveryN);

        // 同时验证 EgoComposerDocument.EmitErcConfig() 输出的 .erc 可直接被真实 EraEngine 编译器解析
        EgoComposerDocument skillComposerDoc = new()
        {
            EntityKind = EgoComposerEntityKind.Skill,
            Key = "ego:emitted_skill",
            Name = "组合导出技能",
            Character = "游城十代",
            SkillSpeed = EgoSkillSpeed.Rule
        };
        EgoErcLoadResult emittedRes = EgoErcLoader.LoadIntoCatalog(catalog, skillComposerDoc.EmitErcConfig(), "ego/skills/emitted.erc");
        AssertTrue(emittedRes.Success);
        AssertTrue(catalog.TryGetSkill("ego:emitted_skill", out _));
    }
}
