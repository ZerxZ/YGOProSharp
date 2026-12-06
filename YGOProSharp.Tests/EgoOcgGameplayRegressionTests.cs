using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EgoOcgGameplayRegressionTests
{
    [Fact]
    public void SpellTrapNeverPlacedSidewaysAndNormalizesAllZonePositionsAndQueryAlias()
    {
        const uint normalSpellCode = 99100001U;
        const uint trapCode = 99100002U;
        const uint linkMonsterCode = 99100003U;
        const uint altArtCode = 99100004U;
        const uint baseArtCode = 89631139U;

        EgoScriptRegistry registry = new();
        registry.RegisterScript(normalSpellCode, new InlineCardScript((duel, card) =>
        {
            EgoEffect e1 = duel.CreateEffect(card);
            e1.Type = EgoEffectType.Activate;
            e1.Code = EgoEffectCode.FreeChain;
            e1.Operation = static ctx => ctx.Duel.Damage(1 - ctx.TriggerPlayer, 500, EgoReason.Effect);
            card.RegisterEffect(e1);
        }));
        registry.RegisterScript(trapCode, new InlineCardScript((duel, card) =>
        {
            EgoEffect e1 = duel.CreateEffect(card);
            e1.Type = EgoEffectType.Activate;
            e1.Code = EgoEffectCode.FreeChain;
            e1.Operation = static ctx => ctx.Duel.Recover(ctx.TriggerPlayer, 400, EgoReason.Effect);
            card.RegisterEffect(e1);
        }));

        Dictionary<uint, EgoCardData> cardDb = new()
        {
            [normalSpellCode] = EgoCardData.CreateSimpleSpell(normalSpellCode),
            [trapCode] = EgoCardData.CreateSimpleTrap(trapCode),
            [linkMonsterCode] = new EgoCardData
            {
                Code = linkMonsterCode,
                Type = (uint)(CardType.Monster | CardType.Link | CardType.Effect),
                Level = 2,
                Attack = 2000,
                Defense = 0,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Cyberse,
                LinkMarker = 0x005
            },
            [altArtCode] = new EgoCardData
            {
                Code = altArtCode,
                Alias = baseArtCode,
                Type = (uint)(CardType.Monster | CardType.Normal),
                Level = 8,
                Attack = 3000,
                Defense = 2500,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Dragon
            }
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 2,
            Team1StartHand = 1,
            CardReader = code => cardDb.TryGetValue(code, out EgoCardData? d) ? d : null,
            ScriptRegistry = registry
        });

        duel.AddCard(normalSpellCode, 0, 0, CardLocation.Deck);
        duel.AddCard(normalSpellCode, 0, 0, CardLocation.Deck);
        duel.AddCard(trapCode, 0, 0, CardLocation.Deck);
        duel.AddCard(normalSpellCode, 1, 1, CardLocation.Deck);
        duel.AddCard(normalSpellCode, 1, 1, CardLocation.Deck);

        // 1. 强行传入非法横置位 FaceDownDefence (0x8) 到魔陷区，也必须自动规范化为竖置 FaceDown (0xA)
        EgoCard forcedSet = duel.AddCard(trapCode, 1, 1, CardLocation.SpellZone, 0, CardPosition.FaceDownDefence);
        AssertEqual((int)CardPosition.FaceDown, (int)forcedSet.Position);

        // 2. Link 怪兽即便以守备姿态特召，也必须强制表侧攻击 (0x1)
        EgoCard linkMon = duel.AddCard(linkMonsterCode, 0, 0, CardLocation.Extra);
        AssertTrue(duel.SpecialSummon(linkMon, 0, CardPosition.FaceUpDefence));
        AssertEqual((int)CardPosition.FaceUpAttack, (int)linkMon.Position);

        // 3. 验证 QUERY_ALIAS 写出真实 get_code()（对齐 card.cpp:186：异画为基卡卡密，普通未改名卡为自身卡密）
        EgoCard altCard = duel.AddCard(altArtCode, 0, 0, CardLocation.Grave);
        AssertEqual((int)CardPosition.FaceUp, (int)altCard.Position);

        Span<byte> qBuf = stackalloc byte[64];
        int writtenAlt = altCard.WriteQueryInfos(qBuf, (uint)Query.Alias);
        AssertEqual(12, writtenAlt);
        AssertEqual(baseArtCode, BinaryPrimitives.ReadUInt32LittleEndian(qBuf.Slice(8, 4)));

        int writtenNonAlias = linkMon.WriteQueryInfos(qBuf, (uint)Query.Alias);
        AssertEqual(12, writtenNonAlias);
        AssertEqual(linkMonsterCode, BinaryPrimitives.ReadUInt32LittleEndian(qBuf.Slice(8, 4)));

        // 4. 正常对局流程中盖放陷阱与发动魔法：验证魔陷永远竖置（0xA / 0x5），手牌为 0xA，墓地为 0x5
        duel.Start();
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.Players[0].Hand.All(static c => c.Position == CardPosition.FaceDown));

        _ = duel.Messages.DrainFrames();
        // 盖放手牌第一张（陷阱卡）
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpellTrapSet, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        EgoCard setTrap = duel.Players[0].EnumerateSpells().First();
        AssertEqual((int)CardPosition.FaceDown, (int)setTrap.Position);

        // 线协议 MSG_SET 的位置高字节同样必须是 0x0A（竖置背面），绝不能是 0x08（横置守备）
        IReadOnlyList<EgoMessageFrame> setFrames = duel.Messages.DrainFrames();
        EgoMessageFrame setFrame = setFrames.First(static f => f.MessageType == GameMessage.Set);
        uint setInfoLoc = BinaryPrimitives.ReadUInt32LittleEndian(setFrame.RawMessage.AsSpan(5, 4));
        AssertEqual((byte)CardPosition.FaceDown, (byte)(setInfoLoc >> 24));

        // 发动手牌中的通常魔法，验证发动置入魔陷区瞬间为 FaceUp (0x5)，结算后进墓地同样为 FaceUp (0x5)
        List<CardPosition> observedSpellZonePositions = [];
        duel.EventEmitted += ev =>
        {
            if (ev is EgoCardMovedEvent moved && moved.Card.Code == normalSpellCode && moved.Card.Location == CardLocation.SpellZone)
                observedSpellZonePositions.Add(moved.Card.Position);
        };
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(observedSpellZonePositions.Count > 0);
        AssertTrue(observedSpellZonePositions.All(static p => p == CardPosition.FaceUp));
        AssertEqual((int)CardPosition.FaceUp, (int)duel.Players[0].Grave[^1].Position);
    }

    [Fact]
    public void CoreDuelRulesEnforceSpSummonOnlyBlockSpSummonProcFieldAuraPierceTributeParamAndEventTraps()
    {
        const uint spOnlyMon = 99100101U;
        const uint ritualMon = 99100102U;
        const uint auraMon = 99100103U;
        const uint pierceMon = 99100104U;
        const uint defWallMon = 99100105U;
        const uint highLevelMon = 99100106U;
        const uint attackTrap = 99100107U;

        EgoScriptRegistry registry = new();
        // 规则特召怪兽（带 ReviveLimit + EFFECT_SPSUMMON_PROC）
        registry.RegisterScript(spOnlyMon, new InlineCardScript((duel, card) =>
        {
            card.ReviveLimitEnabled = true;
            EgoEffect proc = duel.CreateEffect(card);
            proc.Type = EgoEffectType.Field;
            proc.Code = EgoEffectCode.SpSummonProc;
            proc.Property = EgoEffectFlag.Uncopyable;
            proc.Range = CardLocation.Hand;
            proc.Condition = static ctx => ctx.Duel.GetLocationCount(ctx.TriggerPlayer, CardLocation.MonsterZone) > 0;
            card.RegisterEffect(proc);
        }));

        // 全场己方怪兽 +500 ATK 光环
        registry.RegisterScript(auraMon, new InlineCardScript((duel, card) =>
        {
            EgoEffect aura = duel.CreateEffect(card);
            aura.Type = EgoEffectType.Field;
            aura.Code = EgoEffectCode.UpdateAttack;
            aura.Range = CardLocation.MonsterZone;
            aura.TargetRangeSelf = (uint)CardLocation.MonsterZone;
            aura.IntValue = 500;
            card.RegisterEffect(aura);
        }));

        // 贯通怪兽
        registry.RegisterScript(pierceMon, new InlineCardScript((duel, card) =>
        {
            EgoEffect p = duel.CreateEffect(card);
            p.Type = EgoEffectType.Single;
            p.Code = EgoEffectCode.Pierce;
            card.RegisterEffect(p);
        }));

        // 仅在攻击宣言时触发的陷阱（模拟魔法筒：EVENT_ATTACK_ANNOUNCE）
        registry.RegisterScript(attackTrap, new InlineCardScript((duel, card) =>
        {
            EgoEffect e1 = duel.CreateEffect(card);
            e1.Type = EgoEffectType.Activate;
            e1.Code = EgoEffectCode.EventAttackAnnounce;
            e1.Condition = static ctx => ctx.TriggerPlayer != ctx.Duel.TurnPlayer;
            e1.Operation = static ctx =>
            {
                if (ctx.Duel.NegateAttack())
                    ctx.Duel.Damage(1 - ctx.TriggerPlayer, 1000, EgoReason.Effect);
            };
            card.RegisterEffect(e1);
        }));

        Dictionary<uint, EgoCardData> db = new()
        {
            [spOnlyMon] = new EgoCardData
            {
                Code = spOnlyMon,
                Type = (uint)(CardType.Monster | CardType.Effect | CardType.SpSummon),
                Level = 8,
                Attack = 3000,
                Defense = 2500,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Dragon
            },
            [ritualMon] = new EgoCardData
            {
                Code = ritualMon,
                Type = (uint)(CardType.Monster | CardType.Ritual | CardType.Effect),
                Level = 4,
                Attack = 1800,
                Defense = 1200,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Warrior
            },
            [auraMon] = EgoCardData.CreateSimpleMonster(auraMon, 1500, 1000, 4, CardAttribute.Light, EgoRace.Spellcaster, isEffect: true),
            [pierceMon] = EgoCardData.CreateSimpleMonster(pierceMon, 2000, 1000, 4, CardAttribute.Earth, EgoRace.Warrior, isEffect: true),
            [defWallMon] = EgoCardData.CreateSimpleMonster(defWallMon, 500, 1200, 4, CardAttribute.Earth, EgoRace.Rock),
            [highLevelMon] = EgoCardData.CreateSimpleMonster(highLevelMon, 2400, 2000, 6, CardAttribute.Dark, EgoRace.Fiend),
            [attackTrap] = EgoCardData.CreateSimpleTrap(attackTrap)
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle | EgoDuelFlags.AttackFirstTurn,
            Team0StartHand = 3,
            Team1StartHand = 1,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null,
            ScriptRegistry = registry
        });

        // P0 场上预置 1 只表侧守备怪兽（测试 MSG_SELECT_TRIBUTE release_param == 1，而非守备位 4）
        duel.AddCard(defWallMon, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpDefence);
        // P1 场上预置 1 只表侧守备怪兽（测试贯通伤害）与 1 张盖放的攻击反应陷阱（上一回合盖放）
        duel.AddCard(defWallMon, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpDefence);
        EgoCard p1Trap = duel.AddCard(attackTrap, 1, 1, CardLocation.SpellZone, 0, CardPosition.FaceDown);
        p1Trap.Status &= ~EgoCardStatus.SetTurn;

        // P0 手牌：spOnlyMon, ritualMon, highLevelMon
        duel.AddCard(auraMon, 0, 0, CardLocation.Deck);
        duel.AddCard(highLevelMon, 0, 0, CardLocation.Deck);
        duel.AddCard(ritualMon, 0, 0, CardLocation.Deck);
        duel.AddCard(spOnlyMon, 0, 0, CardLocation.Deck);

        duel.AddCard(attackTrap, 1, 1, CardLocation.Deck);
        duel.AddCard(attackTrap, 1, 1, CardLocation.Deck);

        duel.Start();
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        EgoIdlePrompt idle = (EgoIdlePrompt)duel.CurrentPrompt!;

        // 1. 特殊召唤怪兽与仪式怪兽绝不能出现在 Summonable / MonsterSetable 中；但 spOnlyMon 必须出现在 SpSummonable 中！
        AssertFalse(idle.Summonable.Any(static c => c.Code is spOnlyMon or ritualMon));
        AssertFalse(idle.MonsterSetable.Any(static c => c.Code is spOnlyMon or ritualMon));
        AssertTrue(idle.SpSummonable.Any(static c => c.Code == spOnlyMon));
        // highLevelMon 可上级召唤（场上已有 1 只守备怪兽做祭品）
        AssertTrue(idle.Summonable.Any(static c => c.Code == highLevelMon));

        // 2. 验证 MSG_SELECT_TRIBUTE 的 release_param 字节必须是 1，而不是守备姿态 4！
        _ = duel.Messages.DrainFrames();
        int highIdx = idle.Summonable.ToList().FindIndex(static c => c.Code == highLevelMon);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, highIdx));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.CurrentPrompt is EgoTributePrompt);
        EgoMessageFrame tribFrame = duel.Messages.DrainFrames().First(static f => f.MessageType == GameMessage.SelectTribute);
        // Header: msg(1) + player(1) + cancel(1) + min(1) + max(1) + count(1) = 6; card entry = code(4)+ctrl(1)+loc(1)+seq(1)+releaseParam(1) -> byte 13
        AssertEqual((byte)1, tribFrame.RawMessage[13]);

        // 取消上级召唤回到 Idle
        duel.SetResponse(-1);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());

        // 3. 通过 EFFECT_SPSUMMON_PROC 规则特召 spOnlyMon 上场
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpecialSummon, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.Players[0].EnumerateMonsters().Any(static c => c.Code == spOnlyMon));

        // 4. 验证全场光环 EFFECT_TYPE_FIELD 动态加攻，以及 PhaseEnd 重置生效
        EgoCard auraCard = duel.AddCard(auraMon, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        EgoCard pierceCard = duel.AddCard(pierceMon, 0, 0, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
        AssertEqual(2500, pierceCard.GetAttack()); // 2000 + 500 光环

        duel.AddAttackModifier(pierceCard, 300, EgoResetFlags.PhaseEnd);
        AssertEqual(2800, pierceCard.GetAttack());

        // 5. 进战阶用贯通怪攻击 P1 守备怪 -> 先触发 P1 盖放的 EVENT_ATTACK_ANNOUNCE 陷阱！
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        EgoBattlePrompt bp = (EgoBattlePrompt)duel.CurrentPrompt!;
        int pierceAtkIdx = bp.Attackable.ToList().FindIndex(static a => a.Card.Code == pierceMon);
        AssertTrue(pierceAtkIdx >= 0);

        duel.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, pierceAtkIdx));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        // 必须触发 P1 盖放的攻击反应陷阱提示！
        AssertTrue(duel.CurrentPrompt is EgoChainPrompt { Player: 1, Candidates.Count: 1 });

        // P1 发动攻击反应陷阱 -> 攻击被无效且 P0 受到 1000 效果伤害！
        duel.SetResponse(0);
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertEqual(7000, duel.Players[0].LifePoints);
        AssertEqual(8000, duel.Players[1].LifePoints);

        // 随后由 spOnlyMon 发起攻击（P1 陷阱已进墓，不再触发）-> 验证 spOnlyMon(3500) 击破守备怪但无贯通，P1 保持 8000 LP
        EgoBattlePrompt bp2 = (EgoBattlePrompt)duel.CurrentPrompt!;
        int spAtkIdx = bp2.Attackable.ToList().FindIndex(static a => a.Card.Code == spOnlyMon);
        duel.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, spAtkIdx));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertEqual(8000, duel.Players[1].LifePoints);
        AssertEqual(0, duel.QueryFieldCount(1, CardLocation.MonsterZone));

        // 放入新守备怪测试贯通伤害
        duel.AddCard(defWallMon, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpDefence);
        pierceCard.AttackedCount = 0;
        duel.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.ToEndPhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());

        // Turn 2 开始后，Turn 1 施加的 PhaseEnd (+300) 修正必须已过期，仅保留 auraCard (+500) 光环！
        AssertEqual(2500, pierceCard.GetAttack());
        AssertTrue(auraCard.IsOnField);

        // 6. 验证 EgoDuelSession 正确透传 AllowDebugApi 与 ScriptExecutionTimeout，且 CLI 引擎选择解析正确
        using EgoDuelSession session = EgoDuelSession.Create(new EgoDuelOptions
        {
            AllowDebugApi = true,
            ScriptExecutionTimeout = TimeSpan.FromMilliseconds(750)
        });
        AssertTrue(session.Duel.Options.AllowDebugApi);
        AssertEqual(TimeSpan.FromMilliseconds(750), session.Duel.Options.ScriptExecutionTimeout);

        AssertEqual("ygo", CliOptionsFactory.ResolveOcgEngine(CliConfiguration.Load([])));
        AssertEqual("ego", CliOptionsFactory.ResolveOcgEngine(CliConfiguration.Load(["OcgEngine=ego"])));
        AssertEqual("ego", CliOptionsFactory.ResolveOcgEngine(CliConfiguration.Load(["Engine=egoocg"])));
    }

    [Fact]
    public void Lua54CompatTranspilerAndSandboxedStdlibHandleBitwiseHexCommentsAndCallbackFilters()
    {
        // 1. 纯托管 Lua 5.4 -> 5.2 转译器验证（位运算、整除、<const>、Unicode 转义、十六进制紧贴注释/运算符修复）
        string transpiled = EgoLua54CompatTranspiler.TranspileToLua52("""
            local A <const> = 0x10000--trailing comment
            local B = 0xd7e0000+0x10000*2
            local C = (A | 0x0F) & ~0x01
            local D = (1 << 4) >> 2
            local E = 7 // 2
            local F = "\u{4E2D}"
            """);
        AssertTrue(transpiled.Contains("0x10000 --trailing comment", StringComparison.Ordinal));
        AssertTrue(transpiled.Contains("0xd7e0000 +", StringComparison.Ordinal));
        AssertTrue(transpiled.Contains("__ego_bor(", StringComparison.Ordinal));
        AssertTrue(transpiled.Contains("__ego_band(", StringComparison.Ordinal));
        AssertTrue(transpiled.Contains("__ego_bnot(", StringComparison.Ordinal));
        AssertTrue(transpiled.Contains("__ego_shl(", StringComparison.Ordinal));
        AssertTrue(transpiled.Contains("__ego_shr(", StringComparison.Ordinal));
        AssertTrue(transpiled.Contains("__ego_idiv(", StringComparison.Ordinal));
        AssertFalse(transpiled.Contains("<const>", StringComparison.Ordinal));

        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;

        // 2. 验证 Lua 5.4 位运算实跑、沙箱危险全局剥离、string.rep 64KiB 限流、以及带过滤函数的真实 YGOPro Lua 卡片回调
        const uint luaCardCode = 99100201U;
        const uint dragonCode = 99100202U;
        List<string> logs = [];
        EgoScriptRegistry reg = new();
        reg.RegisterLegacyLuaCardSource(luaCardCode, """
            function c99100201.initial_effect(c)
                assert(os == nil and io == nil and package == nil and debug == nil and load == nil and dofile == nil and string.dump == nil)
                local ok_rep = pcall(function() return string.rep("A", 100000) end)
                assert(not ok_rep)
                local mask <const> = (0x10 | 0x05) & ~0x01
                assert(mask == 0x14 and (7 // 2) == 3 and (1 << 3) == 8)
                assert(type(c) == "userdata")

                local e1=Effect.CreateEffect(c)
                e1:SetCategory(CATEGORY_DESTROY+CATEGORY_DAMAGE)
                e1:SetProperty(EFFECT_FLAG_CARD_TARGET)
                e1:SetType(EFFECT_TYPE_ACTIVATE)
                e1:SetCode(EVENT_FREE_CHAIN)
                e1:SetTarget(c99100201.tg)
                e1:SetOperation(c99100201.op)
                c:RegisterEffect(e1)
            end
            function c99100201.filter(c, race)
                return c:IsFaceup() and c:IsRace(race)
            end
            function c99100201.tg(e,tp,eg,ep,ev,re,r,rp,chk)
                if chk==0 then return Duel.IsExistingTarget(c99100201.filter,tp,0,LOCATION_MZONE,1,nil,RACE_DRAGON) end
                local g=Duel.SelectTarget(tp,c99100201.filter,tp,0,LOCATION_MZONE,1,1,nil,RACE_DRAGON)
                Duel.SetTargetPlayer(1-tp)
                Duel.SetTargetParam(600)
                Duel.SetOperationInfo(0,CATEGORY_DESTROY,g,1,0,0)
            end
            function c99100201.op(e,tp,eg,ep,ev,re,r,rp)
                local tc=Duel.GetFirstTarget()
                local p,d=Duel.GetChainInfo(0,CHAININFO_TARGET_PLAYER,CHAININFO_TARGET_PARAM)
                if tc and tc:IsRelateToEffect(e) and Duel.Destroy(tc,REASON_EFFECT)>0 then
                    Duel.Damage(p,d,REASON_EFFECT)
                end
            end
            """, $"c{luaCardCode}.lua");

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 1,
            Team1StartHand = 0,
            CardReader = code => code == luaCardCode
                ? EgoCardData.CreateSimpleSpell(luaCardCode)
                : EgoCardData.CreateSimpleMonster(dragonCode, 2500, 2000, 7, CardAttribute.Light, EgoRace.Dragon),
            ScriptRegistry = reg,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (m, t) => { if (t == EgoLogType.Error) logs.Add(m); }
        });

        duel.AddCard(luaCardCode, 0, 0, CardLocation.Deck);
        duel.AddCard(luaCardCode, 0, 0, CardLocation.Deck);
        duel.AddCard(dragonCode, 1, 1, CardLocation.Deck);
        duel.AddCard(dragonCode, 1, 1, CardLocation.Deck);

        duel.Start();
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        // 对手场上还没有龙族怪兽时，target(chk==0) 必须返回 false，魔法卡不能出现在 Activatable 中！
        AssertEqual(0, ((EgoIdlePrompt)duel.CurrentPrompt!).Activatable.Count);

        // 放入对手 1 只龙族怪兽，重新进入下一步检查即可发动并取对象破坏 + 600 伤害！
        duel.AddCard(dragonCode, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step()); // Turn 2 (P1)
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step()); // Turn 3 (P0)

        EgoIdlePrompt t3Idle = (EgoIdlePrompt)duel.CurrentPrompt!;
        AssertTrue(t3Idle.Activatable.Count > 0);
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertTrue(duel.CurrentPrompt is EgoCardSelectPrompt { Candidates.Count: 1 });

        duel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertEqual(0, duel.QueryFieldCount(1, CardLocation.MonsterZone));
        AssertEqual(7400, duel.Players[1].LifePoints);
        AssertEqual(0, logs.Count);
    }

    [Fact]
    public void RealOfficialYgoProCoreScriptsAndBlueEyesVsBurnDuelRunWithZeroErrorsWhenLocalAssetsExist()
    {
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;

        string root = FindRepositoryRoot();
        string cliBinDir = Path.Combine(root, "YGOProSharp.Cli", "bin", "Release", "net10.0");
        string cdbPath = Path.Combine(cliBinDir, "cards.cdb");
        string constantLua = Path.Combine(cliBinDir, "script", "constant.lua");
        string deck1Path = Path.Combine(cliBinDir, "Decks", "AI_BlueEyes.ydk");
        string deck2Path = Path.Combine(cliBinDir, "Decks", "AI_Burn.ydk");

        if (!File.Exists(cdbPath) || !File.Exists(constantLua) || !File.Exists(deck1Path) || !File.Exists(deck2Path))
            return;

        SqliteCardDatabaseManager dbMgr = new();
        ICardRepository repo = dbMgr.LoadCards([cdbPath]);
        RepositoryCardDataProvider cardProvider = new(repo);
        FileScriptProvider scriptProvider = new(cliBinDir, "script");

        static (List<int> Main, List<int> Extra) ParseYdk(string path)
        {
            List<int> main = [], extra = [];
            string section = "";
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.StartsWith("#main", StringComparison.Ordinal)) { section = "main"; continue; }
                if (line.StartsWith("#extra", StringComparison.Ordinal)) { section = "extra"; continue; }
                if (line.StartsWith("!side", StringComparison.Ordinal)) { section = "side"; continue; }
                if (int.TryParse(line, out int id))
                {
                    if (section == "main") main.Add(id);
                    else if (section == "extra") extra.Add(id);
                }
            }
            return (main, extra);
        }

        (List<int> m1, List<int> e1) = ParseYdk(deck1Path);
        (List<int> m2, List<int> e2) = ParseYdk(deck2Path);

        using EgoOcgRuntime runtime = new();
        runtime.Initialize(new OcgRuntimeOptions(cliBinDir, "script", "cards.cdb", cardProvider, scriptProvider));
        using EgoDuelSession session = (EgoDuelSession)runtime.DuelFactory.Create(12345U);

        List<string> errors = [];
        session.SetErrorHandler(errors.Add);
        session.InitPlayers(8000, 5, 1);

        foreach (int id in m1) session.AddCard(id, 0, CardLocation.Deck);
        foreach (int id in e1) session.AddCard(id, 0, CardLocation.Extra);
        foreach (int id in m2) session.AddCard(id, 1, CardLocation.Deck);
        foreach (int id in e2) session.AddCard(id, 1, CardLocation.Extra);

        AssertEqual(0, errors.Count);

        session.Start(5 << 16);
        _ = session.StepDirect();

        int actions = 0;
        HashSet<string> activated = [];
        for (int step = 0; step < 100 && !session.Duel.IsEnded && session.Duel.TurnCount <= 5; step++)
        {
            EgoPendingPrompt? prompt = session.Duel.CurrentPrompt;
            if (prompt is null)
            {
                _ = session.StepDirect();
                continue;
            }

            switch (prompt)
            {
                case EgoIdlePrompt idle:
                    if (idle.Activatable.Count > 0 && activated.Add($"{session.Duel.TurnCount}:{idle.Activatable[0].Handler.CardId}"))
                    {
                        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
                        actions++;
                    }
                    else if (idle.Summonable.Count > 0)
                    {
                        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
                        actions++;
                    }
                    else if (idle.SpellTrapSetable.Count > 0 && session.QueryFieldCount(idle.Player, CardLocation.SpellZone) < 3)
                    {
                        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpellTrapSet, 0));
                        actions++;
                    }
                    else if (idle.CanEnterBattle && session.QueryFieldCount(idle.Player, CardLocation.MonsterZone) > 0)
                    {
                        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase));
                    }
                    else
                    {
                        session.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase));
                    }
                    break;

                case EgoBattlePrompt battle:
                    if (battle.Attackable.Count > 0)
                    {
                        session.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
                        actions++;
                    }
                    else
                    {
                        session.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.ToEndPhase));
                    }
                    break;

                case EgoCardSelectPrompt cs:
                    session.SetResponse(EgoResponseDecoder.EncodeCardSelection(Enumerable.Range(0, cs.MinCount).Select(static i => (byte)i).ToArray()));
                    break;

                case EgoTributePrompt tr:
                    session.SetResponse(EgoResponseDecoder.EncodeCardSelection(Enumerable.Range(0, tr.RequiredCount).Select(static i => (byte)i).ToArray()));
                    break;

                case EgoAttackTargetPrompt:
                    session.SetResponse(EgoResponseDecoder.EncodeCardSelection(0));
                    break;

                case EgoChainPrompt:
                    session.SetResponse(-1);
                    break;

                case EgoYesNoPrompt:
                    session.SetResponse(1);
                    break;

                case EgoOptionPrompt:
                    session.SetResponse(0);
                    break;

                case EgoPositionPrompt:
                    session.SetResponse((int)CardPosition.FaceUpAttack);
                    break;

                case EgoPlacePrompt pl:
                    session.SetResponse(EgoResponseDecoder.EncodePlaceSelection(pl.PickDefaultZones()));
                    break;
            }

            _ = session.StepDirect();

            // 严禁任何魔陷区卡片出现横置位（0x4 / 0x8）
            for (int p = 0; p < 2; p++)
            {
                foreach (EgoCard st in session.Duel.Players[p].EnumerateSpells())
                    AssertTrue(st.Position is CardPosition.FaceUp or CardPosition.FaceDown);
            }
        }

        AssertEqual(0, errors.Count);
        AssertTrue(actions >= 10);
    }

    [Fact]
    public void EgoOcgRealScriptSemanticsPreventStackOverflowPreserveChainContextAndMultiReturnApis()
    {
        // 1. 验证十六进制字面量紧贴 ] / } / ) 时转译器自动补空格，防止 Lua-CSharp 报 malformed number
        string transpiled = EgoLua54CompatTranspiler.TranspileToLua52("c69031175.mentioned_counter={[0x1002]=true,[0x37]=false}");
        AssertTrue(transpiled.Contains("[0x1002 ]", StringComparison.Ordinal));
        AssertTrue(transpiled.Contains("[0x37 ]", StringComparison.Ordinal));

        const uint spellCode = 99500001U;
        const uint handTrapCode = 99500002U;
        const uint fusionMonCode = 99500003U;
        const uint triggerMonCode = 99500004U;

        bool fusionConditionSpuriouslyCalled = false;
        bool triggerConditionSpuriouslyCalled = false;
        bool handTrapSawValidChainContext = false;

        EgoScriptRegistry registry = new();
        // 模拟带 EFFECT_FUSION_MATERIAL 与 SINGLE+TRIGGER_O 的融合怪兽：GetAttack/IsType/HasActiveEffect 不得误调它们的 Condition
        registry.RegisterScript(fusionMonCode, new InlineCardScript((duel, card) =>
        {
            EgoEffect fmat = duel.CreateEffect(card);
            fmat.Type = EgoEffectType.Single;
            fmat.Code = EgoEffectCode.FusionMaterial;
            fmat.Condition = _ => { fusionConditionSpuriouslyCalled = true; return false; };
            card.RegisterEffect(fmat);

            EgoEffect trig = duel.CreateEffect(card);
            trig.Type = EgoEffectType.Single | EgoEffectType.TriggerOptional;
            trig.Code = EgoEffectCode.EventBattleStart;
            trig.Condition = _ => { triggerConditionSpuriouslyCalled = true; return false; };
            card.RegisterEffect(trig);
        }));

        // 模拟发动抽卡魔法（挂 OperationInfo）
        registry.RegisterScript(spellCode, new InlineCardScript((duel, card) =>
        {
            EgoEffect e1 = duel.CreateEffect(card);
            e1.Type = EgoEffectType.Activate;
            e1.Code = EgoEffectCode.FreeChain;
            e1.Category = (ulong)EgoEffectCategory.Draw;
            e1.Target = ctx =>
            {
                duel.LuaBridge.DuelSetOperationInfo(0, (ulong)EgoEffectCategory.Draw, null, 0, ctx.TriggerPlayer, 1);
                return true;
            };
            e1.Operation = ctx => duel.Draw(ctx.TriggerPlayer, 1, EgoReason.Effect);
            card.RegisterEffect(e1);
        }));

        // 模拟灰流丽（EVENT_CHAINING 手坑）：Condition 必须收到非空 re / eg / ev==1
        registry.RegisterScript(handTrapCode, new InlineCardScript((duel, card) =>
        {
            EgoEffect e1 = duel.CreateEffect(card);
            e1.Type = EgoEffectType.QuickOptional;
            e1.Code = EgoEffectCode.EventChainActivated;
            e1.Range = CardLocation.Hand;
            e1.Condition = ctx =>
            {
                if (ctx.ReasonEffect is not null &&
                    ctx.EventGroup is { Count: 1 } &&
                    ctx.EventValue == 1 &&
                    ctx.ReasonEffect.IsHasCategory((ulong)EgoEffectCategory.Draw))
                {
                    handTrapSawValidChainContext = true;
                    return true;
                }
                return false;
            };
            e1.Operation = ctx => duel.NegateEffect(ctx.EventValue);
            card.RegisterEffect(e1);
        }));

        Dictionary<uint, EgoCardData> db = new()
        {
            [spellCode] = new() { Code = spellCode, Type = (uint)CardType.Spell },
            [handTrapCode] = new() { Code = handTrapCode, Type = (uint)(CardType.Monster | CardType.Effect), Level = 3, Attack = 0, Defense = 1800, Race = EgoRace.Zombie, Attribute = 0x04 },
            [fusionMonCode] = new() { Code = fusionMonCode, Type = (uint)(CardType.Monster | CardType.Fusion | CardType.Effect), Level = 8, Attack = 2800, Defense = 2500, Race = EgoRace.Fairy, Attribute = 0x10 },
            [triggerMonCode] = new() { Code = triggerMonCode, Type = (uint)(CardType.Monster | CardType.Normal), Level = 4, Attack = 1600, Defense = 1000, Race = EgoRace.Warrior, Attribute = 0x01 }
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 1,
            Team1StartHand = 1,
            CardReader = code => db.TryGetValue(code, out var d) ? d : null,
            ScriptRegistry = registry,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate()
        });

        for (int i = 0; i < 4; i++)
        {
            duel.AddCard(spellCode, 0, 0, CardLocation.Deck, 0, CardPosition.FaceDownDefence);
            duel.AddCard(handTrapCode, 1, 1, CardLocation.Deck, 0, CardPosition.FaceDownDefence);
        }
        duel.AddCard(fusionMonCode, 0, 0, CardLocation.Extra, 0, CardPosition.FaceDownDefence);
        duel.AddCard(triggerMonCode, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);

        duel.Start();
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());

        // 2. 验证自指场地光环（模拟无限泡影 e4：EFFECT_DISABLE 的 TargetFilter 反查 c.IsType）绝不递归栈溢出
        EgoCard fieldSpellTarget = duel.Players[0].Hand[0];
        EgoEffect selfRefDisable = duel.CreateEffect(fieldSpellTarget);
        selfRefDisable.Type = EgoEffectType.Field;
        selfRefDisable.Code = EgoEffectCode.Disable;
        selfRefDisable.TargetRangeSelf = (uint)CardLocation.Onfield;
        selfRefDisable.TargetRangeOpp = (uint)CardLocation.Onfield;
        selfRefDisable.TargetFilter = (_, c) => c.IsType(CardType.Spell | CardType.Trap | CardType.Monster);
        selfRefDisable.SetLabels([2L, 999L]);
        duel.RegisterFieldEffect(selfRefDisable, 0);

        EgoCard monOnField = duel.Players[0].EnumerateMonsters().First();
        AssertEqual(1600, monOnField.GetAttack());
        AssertTrue(monOnField.IsDisabled);
        AssertEqual(2, selfRefDisable.Labels.Count);
        AssertEqual(2L, selfRefDisable.Labels[0]);
        AssertEqual(999L, selfRefDisable.Labels[1]);

        // 3. 验证融合怪兽查询不会误触发 EFFECT_FUSION_MATERIAL / SINGLE+TRIGGER_O 的 Condition
        EgoCard fusionMon = duel.Players[0].Extra[0];
        AssertEqual(2800, fusionMon.GetAttack());
        AssertTrue(fusionMon.IsType(CardType.Fusion));
        AssertFalse(fusionConditionSpuriouslyCalled);
        AssertFalse(triggerConditionSpuriouslyCalled);

        // 4. 验证 CheckPhaseActivity 与新增桥接方法
        AssertTrue(duel.LuaBridge.DuelCheckPhaseActivity());
        AssertTrue(duel.LuaBridge.DuelIsPlayerCanSSet(0));
        AssertEqual(0, duel.LuaBridge.DuelGetMustMaterial(0, EgoEffectCode.MustBeXMaterial).Count);
        AssertTrue(duel.LuaBridge.DuelGetFusionMaterial(0).Count >= 1);
        AssertTrue(duel.LuaBridge.DuelGetSynchroMaterial(0).Count >= 1);

        // 5. P0 发动抽卡魔法 -> 必须自动向 P1 灰流丽手坑传递有效 re/eg/ev，并进入 P1 SelectChain 询问
        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
        AssertFalse(duel.LuaBridge.DuelCheckPhaseActivity());
        AssertTrue(handTrapSawValidChainContext);
        AssertTrue(duel.CurrentPrompt is EgoChainPrompt chainPrompt && chainPrompt.Player == 1);

        // 6. 若启用 Lua-CSharp，验证实卡脚本中的 [0x1002]=true、多值 SetLabel/GetLabel、多返回 GetFirstTarget、Card.IsHasEffect 返回 Effect 对象与 Duel.GetOperationInfo
        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            List<string> luaErrors = [];
            string probeLua = """
                local t = {[0x1002]=true}
                function c99500099_probe(c)
                    local e = Effect.CreateEffect(c)
                    e:SetType(EFFECT_TYPE_SINGLE)
                    e:SetCode(EFFECT_PUBLIC)
                    e:SetLabel(3, 42)
                    c:RegisterEffect(e)
                    local a, b = e:GetLabel()
                    local hit = c:IsHasEffect(EFFECT_PUBLIC)
                    assert(t[0x1002] == true, "hex bracket table")
                    assert(a == 3 and b == 42, "multi label")
                    assert(hit ~= nil and hit:GetCode() == EFFECT_PUBLIC, "IsHasEffect returns Effect")
                    Duel.AddCustomActivityCounter(99500099, 3, function(card) return card:IsRace(RACE_WARRIOR) end)
                    assert(Duel.GetCustomActivityCount(99500099, 0, 3) == 0, "custom activity count")
                    local ex, tg, tc, tp, dv = Duel.GetOperationInfo(1, CATEGORY_DRAW)
                    assert(ex == true and dv == 1, "GetOperationInfo 5-tuple")
                end
                """;
            using EgoDuel luaDuel = new(new EgoDuelOptions
            {
                Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
                Team0StartHand = 1,
                Team1StartHand = 1,
                CardReader = code => db.TryGetValue(code, out var d) ? d : null,
                ScriptRegistry = registry,
                LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
                LogHandler = (msg, kind) => { if (kind == EgoLogType.Error) luaErrors.Add(msg); }
            });
            for (int i = 0; i < 3; i++)
            {
                luaDuel.AddCard(spellCode, 0, 0, CardLocation.Deck, 0, CardPosition.FaceDownDefence);
                luaDuel.AddCard(handTrapCode, 1, 1, CardLocation.Deck, 0, CardPosition.FaceDownDefence);
            }
            luaDuel.AddCard(triggerMonCode, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
            luaDuel.Start();
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)luaDuel.Step());
            luaDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)luaDuel.Step());
            AssertTrue(luaDuel.LoadLegacyLuaSource("c99500099_probe.lua", System.Text.Encoding.UTF8.GetBytes(probeLua)));
            AssertTrue(luaDuel.LoadLegacyLuaSource("c99500099_run.lua", System.Text.Encoding.UTF8.GetBytes("c99500099_probe(Duel.GetFieldCard(0, LOCATION_MZONE, 0))")));
            AssertEqual(0, luaErrors.Count);
        }
    }

    [Fact]
    public void EgoOcgAchievesFullOfficialOcgCoreLuaApiParity()
    {
        // 从当前测试程序集向上定位仓库根目录下的官方 ygopro-core lib*.cpp
        string? repoRoot = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(repoRoot) &&
               !Directory.Exists(Path.Combine(repoRoot, "YGOProSharp.Native", "ygopro-core")))
        {
            repoRoot = Path.GetDirectoryName(repoRoot);
        }
        if (string.IsNullOrEmpty(repoRoot))
            throw new InvalidOperationException("Unable to locate YGOProSharp.Native/ygopro-core directory.");

        string coreDir = Path.Combine(repoRoot!, "YGOProSharp.Native", "ygopro-core");
        (string Library, string FileName, string ArrayToken)[] targets =
        [
            ("Duel", "libduel.cpp", "duellib[]"),
            ("Card", "libcard.cpp", "cardlib[]"),
            ("Effect", "libeffect.cpp", "effectlib[]"),
            ("Group", "libgroup.cpp", "grouplib[]"),
            ("Debug", "libdebug.cpp", "debuglib[]")
        ];

        HashSet<(string Lib, string Name)> generated = EgoLuaBridge.GeneratedMethods
            .Select(static m => (m.Library, m.LuaName))
            .ToHashSet();

        Dictionary<string, List<string>> officialAllByLib = new(StringComparer.Ordinal);
        List<string> missingInBridge = [];
        int totalNonMeta = 0;

        foreach ((string library, string fileName, string arrayToken) in targets)
        {
            string cpp = File.ReadAllText(Path.Combine(coreDir, fileName));
            int arrIdx = cpp.IndexOf(arrayToken, StringComparison.Ordinal);
            if (arrIdx < 0)
                throw new InvalidOperationException($"Array {arrayToken} not found in {fileName}.");
            int openBrace = cpp.IndexOf('{', arrIdx);
            int closeBrace = cpp.IndexOf("};", openBrace, StringComparison.Ordinal);
            AssertTrue(openBrace >= 0 && closeBrace > openBrace);

            string body = cpp.Substring(openBrace, closeBrace - openBrace);
            List<string> names = System.Text.RegularExpressions.Regex
                .Matches(body, @"\{\s*""(\w+)""\s*,")
                .Select(static m => m.Groups[1].Value)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            officialAllByLib[library] = names;
            foreach (string name in names)
            {
                if (name.StartsWith("__", StringComparison.Ordinal))
                    continue;
                totalNonMeta++;
                if (!generated.Contains((library, name)))
                    missingInBridge.Add($"{library}.{name}");
            }
        }

        if (totalNonMeta < 610)
            throw new InvalidOperationException($"Expected >= 610 official ocgcore APIs, found {totalNonMeta}.");
        if (missingInBridge.Count > 0)
            throw new InvalidOperationException($"Missing [EgoLuaMethod] APIs ({missingInBridge.Count}): {string.Join(", ", missingInBridge)}");

        // 在 EraScript / Lua 运行时可用时，进一步逐一核验全部 616 个 API（含 Group 元方法）在真实 Lua 全局表中均可调用
        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            List<string> luaErrors = [];
            using EgoDuel duel = new(new EgoDuelOptions
            {
                Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
                AllowDebugApi = true,
                LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
                LogHandler = (msg, kind) => { if (kind == EgoLogType.Error) luaErrors.Add(msg); }
            });

            System.Text.StringBuilder checkScript = new();
            checkScript.AppendLine("local missing = {}");
            foreach ((string lib, List<string> names) in officialAllByLib)
            {
                foreach (string name in names)
                {
                    checkScript.AppendLine($"if type({lib}[\"{name}\"]) ~= \"function\" then table.insert(missing, \"{lib}.{name}\") end");
                }
            }
            checkScript.AppendLine("assert(#missing == 0, \"Missing in Lua VM: \" .. table.concat(missing, \", \"))");

            if (!duel.LoadLegacyLuaSource("c99600001_parity.lua", System.Text.Encoding.UTF8.GetBytes(checkScript.ToString())))
                throw new InvalidOperationException(string.Join(" | ", luaErrors));
            AssertEqual(0, luaErrors.Count);
        }
    }

    [Fact]
    public void EgoOcgNewOfficialApisExerciseBattleChainRelationsCopyGroupAndDebugSemantics()
    {
        const uint monACode = 99610001U;
        const uint monBCode = 99610002U;
        const uint highLvCode = 99610003U;
        const uint equipCode = 99610004U;
        const uint fieldSpellCode = 99610005U;
        const uint linkCode = 99610006U;
        const uint pendCode = 99610007U;

        Dictionary<uint, EgoCardData> db = new()
        {
            [monACode] = EgoCardData.CreateSimpleMonster(monACode, 1800, 1200, 4, CardAttribute.Light, EgoRace.Warrior),
            [monBCode] = EgoCardData.CreateSimpleMonster(monBCode, 1500, 1000, 3, CardAttribute.Dark, EgoRace.Spellcaster),
            [highLvCode] = EgoCardData.CreateSimpleMonster(highLvCode, 2800, 2000, 7, CardAttribute.Fire, EgoRace.Dragon),
            [equipCode] = new EgoCardData { Code = equipCode, Type = (uint)(CardType.Spell | CardType.Equip) },
            [fieldSpellCode] = new EgoCardData { Code = fieldSpellCode, Type = (uint)(CardType.Spell | CardType.Field) },
            [linkCode] = new EgoCardData
            {
                Code = linkCode,
                Type = (uint)(CardType.Monster | CardType.Link),
                Attack = 2000,
                Level = 2,
                Attribute = (uint)CardAttribute.Earth,
                Race = EgoRace.Cyberse,
                LinkMarker = (uint)(EgoLinkMarker.BottomLeft | EgoLinkMarker.BottomRight)
            },
            [pendCode] = new EgoCardData
            {
                Code = pendCode,
                Type = (uint)(CardType.Monster | CardType.Pendulum | CardType.Effect),
                Attack = 1600,
                Defense = 1400,
                Level = 4,
                LScale = 2,
                RScale = 7,
                Attribute = (uint)CardAttribute.Wind,
                Race = EgoRace.Dragon
            }
        };

        EgoScriptRegistry registry = new();
        registry.RegisterScript(monBCode, new InlineCardScript((d, c) =>
        {
            EgoEffect boost = d.CreateEffect(c);
            boost.Type = EgoEffectType.Single;
            boost.Code = EgoEffectCode.UpdateAttack;
            boost.IntValue = 500;
            c.RegisterEffect(boost);
        }));

        List<string> luaErrors = [];
        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            AllowDebugApi = true,
            CardReader = code => db.TryGetValue(code, out var d) ? d : null,
            ScriptRegistry = registry,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
            LogHandler = (msg, kind) => { if (kind == EgoLogType.Error) luaErrors.Add(msg); }
        });

        // 1. Debug 残局 API 链条
        duel.LuaBridge.DebugReloadFieldBegin(0, 5);
        duel.LuaBridge.DebugSetPlayerInfo(0, 8000, 0, 1);
        duel.LuaBridge.DebugSetPlayerInfo(1, 8000, 0, 1);
        EgoCard mA = duel.LuaBridge.DebugAddCard(monACode, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack, proc: true);
        EgoCard mB = duel.LuaBridge.DebugAddCard(monBCode, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack, proc: true);
        EgoCard oppMon = duel.LuaBridge.DebugAddCard(monACode, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack, proc: true);
        EgoCard highLv = duel.LuaBridge.DebugAddCard(highLvCode, 0, 0, CardLocation.Hand, 0, CardPosition.FaceDown);
        EgoCard eq = duel.LuaBridge.DebugAddCard(equipCode, 0, 0, CardLocation.SpellZone, 0, CardPosition.FaceUp);
        EgoCard fieldCard = duel.LuaBridge.DebugAddCard(fieldSpellCode, 0, 0, CardLocation.FieldZone, 5, CardPosition.FaceUp);
        EgoCard linkCard = duel.LuaBridge.DebugAddCard(linkCode, 0, 0, CardLocation.MonsterZone, 5, CardPosition.FaceUpAttack, proc: true);
        EgoCard pendCard = duel.LuaBridge.DebugAddCard(pendCode, 0, 0, CardLocation.Hand, 0, CardPosition.FaceDown);
        duel.LuaBridge.DebugPreSummon(mA, EgoSummonType.Special, CardLocation.Hand);
        AssertTrue(duel.LuaBridge.DebugPreEquip(eq, mA));
        duel.LuaBridge.DebugPreSetTarget(fieldCard, mA);
        duel.LuaBridge.DebugPreAddCounter(mA, 0x1, 3);
        duel.LuaBridge.DebugSetAIName("EgoBot");
        duel.LuaBridge.DebugShowHint("Puzzle Ready");
        duel.LuaBridge.DebugReloadFieldEnd();

        AssertTrue(mA.IsStatus(EgoCardStatus.ProcComplete));
        AssertEqual(1, duel.LuaBridge.CardGetEquipCount(mA));
        AssertEqual(2, duel.LuaBridge.CardGetOwnerTargetCount(mA)); // DebugPreEquip + DebugPreSetTarget
        AssertEqual(3, duel.LuaBridge.DuelGetCounter(0, 1, 0, 0x1));

        // 2. Card / Duel 空间、属性、关联、二重、复制与重置、战伤与硬币骰子覆盖
        AssertTrue(duel.LuaBridge.DuelIsEnvironment(fieldSpellCode, 0, CardLocation.Onfield));
        AssertTrue(duel.LuaBridge.CardIsHasLevel(mA));
        AssertTrue(!duel.LuaBridge.CardIsHasLevel(linkCard));
        AssertTrue(!duel.LuaBridge.CardIsHasDefense(linkCard));
        AssertTrue(duel.LuaBridge.CardIsLinkMarker(linkCard, (uint)EgoLinkMarker.BottomLeft));
        AssertTrue(duel.LuaBridge.CardIsAllCardTypes(mA, (uint)CardType.Monster));
        AssertTrue(duel.LuaBridge.CardIsAllTypes(pendCard, (uint)(CardType.Monster | CardType.Pendulum)));
        AssertEqual(2U, duel.LuaBridge.CardGetOriginalLeftScale(pendCard));
        AssertEqual(7U, duel.LuaBridge.CardGetOriginalRightScale(pendCard));
        AssertEqual(2, duel.LuaBridge.CardGetTributeRequirement(highLv));
        AssertTrue(duel.LuaBridge.DuelCheckTribute(highLv, 2, 2));

        duel.LuaBridge.CardEnableDualState(mA);
        AssertTrue(duel.LuaBridge.CardIsDualState(mA));
        duel.LuaBridge.CardCreateRelation(mA, mB, EgoResetFlags.LeaveField);
        AssertTrue(duel.LuaBridge.CardIsRelateToCard(mA, mB));
        duel.LuaBridge.CardReleaseRelation(mA, mB);
        AssertTrue(!duel.LuaBridge.CardIsRelateToCard(mA, mB));

        duel.LuaBridge.DuelSwapSequence(mA, mB);
        AssertEqual(1, mA.Sequence);
        AssertEqual(0, mB.Sequence);

        // CopyEffect + ResetEffect(copyId, RESET_COPY)
        int atkBeforeCopy = mA.GetAttack();
        uint copyId = duel.LuaBridge.CardCopyEffect(mA, monBCode, EgoResetFlags.PhaseEnd, 1);
        AssertTrue(copyId != 0);
        AssertEqual(atkBeforeCopy + 500, mA.GetAttack());
        duel.LuaBridge.CardResetEffect(mA, copyId, (uint)EgoResetFlags.Copy);
        AssertEqual(atkBeforeCopy, mA.GetAttack());

        // SendtoExtraP + Previous*OnField 快照
        AssertEqual(1, duel.LuaBridge.DuelSendtoExtraP(pendCard, 0, EgoReason.Effect));
        AssertEqual((int)CardLocation.Extra, (int)pendCard.Location);
        AssertTrue(pendCard.IsFaceUp);

        // 灵摆刻度发动与 MoveToField(LOCATION_PZONE) 回归断言：
        // 1) 从手牌通过真实 Main1 Idle 交互发动 EFFECT_TYPE_ACTIVATE 必须移入空闲灵摆区（0/4 槽）且留在场上，绝不留在手牌重复触发；
        // 2) 当 0 号灵摆区被占时，MoveToField(LOCATION_PZONE) 自动落到 4 号灵摆区并标记 IsInPendulumZone；
        // 3) 灵摆卡从场上送墓自动表侧进入额外卡组，且 PreviousLocation 精确反映 PendulumZone。
        using (EgoDuel pDuel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            CardReader = code => db.TryGetValue(code, out var d) ? d : null
        }))
        {
            for (int i = 0; i < 4; i++)
            {
                pDuel.AddCard(monACode, 0, 0, CardLocation.Deck);
                pDuel.AddCard(monACode, 1, 1, CardLocation.Deck);
            }
            EgoCard pendScale1 = pDuel.AddCard(pendCode, 0, 0, CardLocation.Deck);
            EgoCard pendScale2 = pDuel.AddCard(pendCode, 0, 0, CardLocation.Deck);
            pDuel.AddCard(monACode, 1, 1, CardLocation.Deck);

            EgoEffect pAct1 = pDuel.CreateEffect(pendScale1);
            pAct1.Type = EgoEffectType.Activate;
            pAct1.Code = EgoEffectCode.FreeChain;
            pAct1.Range = CardLocation.Hand;
            pAct1.Description = 1160;
            pendScale1.RegisterEffect(pAct1);

            pDuel.Start();
            pDuel.Step();
            AssertTrue(pDuel.CurrentPrompt is EgoIdlePrompt);
            EgoIdlePrompt idle1 = (EgoIdlePrompt)pDuel.CurrentPrompt!;
            int actIdx = idle1.Activatable.ToList().FindIndex(e => ReferenceEquals(e, pAct1));
            AssertTrue(actIdx >= 0);

            // 发动第 1 张灵摆刻度：从手牌进入 0 号灵摆区并在连锁结算后保留在场
            pDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, actIdx));
            pDuel.Step();
            while (pDuel.CurrentPrompt is EgoChainPrompt)
            {
                pDuel.SetResponse(-1);
                pDuel.Step();
            }

            AssertEqual((int)CardLocation.SpellZone, (int)pendScale1.Location);
            AssertEqual(0, pendScale1.Sequence);
            AssertTrue(pendScale1.IsInPendulumZone);
            AssertTrue(pDuel.LuaBridge.CardIsLocation(pendScale1, CardLocation.PendulumZone));
            AssertTrue((pendScale1.GetTypeFlags() & (uint)CardType.Spell) != 0);
            AssertTrue(!pDuel.LuaBridge.EffectIsActivatable(pAct1, 0));
            AssertTrue(pDuel.CurrentPrompt is EgoIdlePrompt idle2 && !idle2.Activatable.Any(e => ReferenceEquals(e, pAct1)));

            // MoveToField(LOCATION_PZONE) 在 0 号已占时必须落到 4 号右灵摆区而非普通魔陷槽
            AssertTrue(pDuel.LuaBridge.DuelMoveToField(pendScale2, 0, 0, CardLocation.PendulumZone, CardPosition.FaceUp, enabled: true));
            AssertEqual((int)CardLocation.SpellZone, (int)pendScale2.Location);
            AssertEqual(4, pendScale2.Sequence);
            AssertTrue(pendScale2.IsInPendulumZone);
            AssertTrue(pDuel.LuaBridge.CardIsLocation(pendScale2, CardLocation.PendulumZone));

            // 灵摆卡从灵摆区送墓时必须改为表侧进入额外卡组，并记录 PreviousLocation=PendulumZone
            pDuel.SendToGrave(pendScale1, EgoReason.Effect);
            AssertEqual((int)CardLocation.Extra, (int)pendScale1.Location);
            AssertTrue(pendScale1.IsFaceUp);
            AssertTrue(!pendScale1.IsInPendulumZone);
            AssertTrue(pDuel.LuaBridge.CardIsPreviousLocation(pendScale1, CardLocation.PendulumZone));
        }

        int mABeforeLeaveAtk = mA.GetAttack();
        duel.SendToGrave(mA, EgoReason.Effect);
        AssertEqual(monACode, duel.LuaBridge.CardGetPreviousCodeOnField(mA));
        AssertEqual(mABeforeLeaveAtk, duel.LuaBridge.CardGetPreviousAttackOnField(mA));
        AssertEqual(4U, duel.LuaBridge.CardGetPreviousLevelOnField(mA));
        AssertTrue(ReferenceEquals(eq.PreviousEquipTarget, mA));

        // 硬币/骰子结果记录与改写 + 交换控制权 + 卡组与墓地互换
        duel.LuaBridge.DuelSetCoinResult(1, 0, 1);
        AssertEqual(1, duel.LuaBridge.DuelGetCoinResult());
        duel.LuaBridge.DuelSetDiceResult(6, 5, 4, 3, 2);
        AssertEqual(6, duel.LuaBridge.DuelGetDiceResult());
        AssertTrue(duel.LuaBridge.DuelSwapControl(mB, oppMon));
        AssertEqual(1, mB.Controller);
        AssertEqual(0, oppMon.Controller);

        // Effect.GetFieldID / GetRange / IsHasRange / IsActivatable
        EgoEffect testEff = duel.CreateEffect(oppMon);
        testEff.Type = EgoEffectType.Ignition;
        testEff.Range = CardLocation.MonsterZone;
        oppMon.RegisterEffect(testEff);
        AssertTrue(duel.LuaBridge.EffectGetFieldID(testEff) != 0);
        AssertEqual((uint)CardLocation.MonsterZone, duel.LuaBridge.EffectGetRange(testEff));
        AssertTrue(duel.LuaBridge.EffectIsHasRange(testEff, CardLocation.MonsterZone));
        AssertTrue(duel.LuaBridge.EffectIsActivatable(testEff, 0));

        // 3. Lua VM 端多返回值 + Group.Remove / SelectWithSumEqual / Group 集合运算符 (& | ~)
        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            string luaCheck = """
                local c1 = Duel.GetFieldCard(0, LOCATION_MZONE, 0)
                local c2 = Duel.GetFieldCard(1, LOCATION_MZONE, 0)
                local g1 = Group.FromCards(c1, c2)
                local g2 = Group.FromCards(c2)
                local gUnion = g1 | g2
                local gInter = g1 & g2
                local gXor = g1 ~ g2
                assert(#gUnion == 2 and #gInter == 1 and #gXor == 1, "Group bitwise operators failed")
                gUnion:Remove(function(c) return c == c2 end, nil)
                assert(#gUnion == 1 and gUnion:IsContains(c1), "Group.Remove failed")
                local sumG = g1:SelectWithSumEqual(0, Card.GetLevel, 7, 2, 2)
                assert(#sumG == 2, "Group.SelectWithSumEqual failed")
                Duel.SetCoinResult(1, 0, 1)
                local r1, r2, r3 = Duel.GetCoinResult()
                assert(r1 == 1 and r2 == 0 and r3 == 1, "Coin multi-return failed")
                Duel.SetDiceResult(6, 4, 2, 1, 5)
                local d1, d2, d3, d4, d5 = Duel.GetDiceResult()
                assert(d1 == 6 and d2 == 4 and d5 == 5, "Dice multi-return failed")
                local szCnt, szMask = Duel.GetSZoneCount(0)
                assert(szCnt == 5 and szMask == 0, "GetSZoneCount 2-tuple C++ unusable-mask polarity failed")
                local mCnt, mMask = Duel.GetMZoneCount(0)
                assert(mCnt == 4 and (mMask & 0x1f) ~= 0 and (mMask & 0x60) == 0x60, "GetMZoneCount 2-tuple C++ unusable-mask polarity failed")
                local atkGrp, canDirect = c1:GetAttackableTarget()
                assert(#atkGrp == 1 and canDirect == false, "GetAttackableTarget 2-tuple failed")
                assert(Duel.CheckChainUniqueness() == true, "CheckChainUniqueness failed")
                """;
            if (!duel.LoadLegacyLuaSource("c99610099_apis.lua", System.Text.Encoding.UTF8.GetBytes(luaCheck)))
                throw new InvalidOperationException(string.Join(" | ", luaErrors));
            AssertEqual(0, luaErrors.Count);
        }
    }

    [Fact]
    public void EgoOcgUnknownQuestionMarkStatsTreatMinusTwoBaseAsZeroDuringUpdates()
    {
        // 回归验证：原本攻守为「?」(cards.cdb 存 -2) 的怪兽叠加 +2100 增攻/增守时必须精确等于 2100（绝非 -2 + 2100 = 2098），
        // 同时 Card.GetTextAttack / GetTextDefense 保持返回原始 -2。
        const uint questionMonCode = 99620001U;
        Dictionary<uint, EgoCardData> db = new()
        {
            [questionMonCode] = new EgoCardData
            {
                Code = questionMonCode,
                Type = (uint)(CardType.Monster | CardType.Effect),
                Level = 1,
                Attack = -2,
                Defense = -2,
                Attribute = (uint)CardAttribute.Dark,
                Race = EgoRace.Fiend
            }
        };

        EgoScriptRegistry registry = new();
        registry.RegisterScript(questionMonCode, new InlineCardScript((d, c) =>
        {
            EgoEffect upAtk = d.CreateEffect(c);
            upAtk.Type = EgoEffectType.Single;
            upAtk.Code = EgoEffectCode.UpdateAttack;
            upAtk.IntValue = 2100;
            c.RegisterEffect(upAtk);

            EgoEffect upDef = d.CreateEffect(c);
            upDef.Type = EgoEffectType.Single;
            upDef.Code = EgoEffectCode.UpdateDefense;
            upDef.IntValue = 2100;
            c.RegisterEffect(upDef);
        }));

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            AllowDebugApi = true,
            CardReader = code => db.TryGetValue(code, out var d) ? d : null,
            ScriptRegistry = registry
        });

        duel.LuaBridge.DebugReloadFieldBegin(0, 5);
        duel.LuaBridge.DebugSetPlayerInfo(0, 8000, 0, 1);
        duel.LuaBridge.DebugSetPlayerInfo(1, 8000, 0, 1);
        EgoCard qMon = duel.LuaBridge.DebugAddCard(questionMonCode, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack, proc: true);
        duel.LuaBridge.DebugReloadFieldEnd();

        AssertEqual(-2, duel.LuaBridge.CardGetTextAttack(qMon));
        AssertEqual(-2, duel.LuaBridge.CardGetTextDefense(qMon));
        AssertEqual(0, qMon.GetBaseAttack());
        AssertEqual(0, qMon.GetBaseDefense());
        AssertEqual(2100, qMon.GetAttack());
        AssertEqual(2100, qMon.GetDefense());
    }

    [Fact]
    public void EgoOcgFixesOverlayMovePacketPlayerAvoidBattleDamageQueryAliasExtraProcAndSelectPlace()
    {
        const uint matCode = 99630001U;
        const uint xyzCode = 99630002U;
        const uint coreDragonCode = 99630003U;
        const uint cyberDragonCode = 70095154U;
        const uint contactFus1Code = 99630004U;
        const uint contactFus2Code = 100630005U;
        const uint actSpellCode = 99630006U;
        const uint trapCode = 99630007U;

        Dictionary<uint, EgoCardData> db = new()
        {
            [matCode] = EgoCardData.CreateSimpleMonster(matCode, 1800, 1000, 4, CardAttribute.Light, EgoRace.Machine),
            [xyzCode] = new EgoCardData
            {
                Code = xyzCode,
                Type = (uint)(CardType.Monster | CardType.Xyz | CardType.Effect),
                Level = 4,
                Attack = 2500,
                Defense = 2000,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Machine
            },
            [coreDragonCode] = EgoCardData.CreateSimpleMonster(coreDragonCode, 400, 1500, 2, CardAttribute.Light, EgoRace.Machine),
            [contactFus1Code] = new EgoCardData
            {
                Code = contactFus1Code,
                Type = (uint)(CardType.Monster | CardType.Fusion | CardType.Effect),
                Level = 8,
                Attack = 2800,
                Defense = 2100,
                Attribute = (uint)CardAttribute.Dark,
                Race = EgoRace.Machine
            },
            [contactFus2Code] = new EgoCardData
            {
                Code = contactFus2Code,
                Type = (uint)(CardType.Monster | CardType.Fusion | CardType.Effect),
                Level = 8,
                Attack = 3000,
                Defense = 2500,
                Attribute = (uint)CardAttribute.Dark,
                Race = EgoRace.Machine
            },
            [actSpellCode] = EgoCardData.CreateSimpleSpell(actSpellCode),
            [trapCode] = EgoCardData.CreateSimpleTrap(trapCode)
        };

        EgoScriptRegistry reg = new();
        reg.RegisterScript(coreDragonCode, new InlineCardScript((d, c) =>
        {
            EgoEffect chg = d.CreateEffect(c);
            chg.Type = EgoEffectType.Single;
            chg.Code = EgoEffectCode.ChangeCode;
            chg.Property = EgoEffectFlag.SingleRange;
            chg.Range = CardLocation.MonsterZone | CardLocation.Grave;
            chg.IntValue = (int)cyberDragonCode;
            c.RegisterEffect(chg);
        }));
        reg.RegisterScript(contactFus1Code, new InlineCardScript((d, c) =>
        {
            EgoEffect proc = d.CreateEffect(c);
            proc.Type = EgoEffectType.Field;
            proc.Code = EgoEffectCode.SpSummonProc;
            proc.Property = EgoEffectFlag.Uncopyable;
            proc.Range = CardLocation.Extra;
            proc.Condition = static ctx => ctx.Duel.GetLocationCountFromEx(ctx.TriggerPlayer, ctx.Handler) > 0;
            c.RegisterEffect(proc);
        }));
        reg.RegisterScript(actSpellCode, new InlineCardScript((d, c) =>
        {
            EgoEffect act = d.CreateEffect(c);
            act.Type = EgoEffectType.Activate;
            act.Code = EgoEffectCode.FreeChain;
            act.Operation = static ctx => ctx.Duel.Recover(ctx.TriggerPlayer, 300, EgoReason.Effect);
            c.RegisterEffect(act);
        }));

        // 1 & 2 & 3 & 4a: 验证 Overlay MSG_MOVE 与叠放坐标、玩家级 AvoidBattleDamage、改名卡 Query.Code/Alias、以及满主怪兽区下的额外规则特召
        using (EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null,
            ScriptRegistry = reg
        }))
        {
            for (int i = 0; i < 5; i++)
            {
                duel.AddCard(matCode, 0, 0, CardLocation.Deck);
                duel.AddCard(matCode, 1, 1, CardLocation.Deck);
            }

            EgoCard m0 = duel.AddCard(matCode, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
            EgoCard m1 = duel.AddCard(coreDragonCode, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
            EgoCard xyz = duel.AddCard(xyzCode, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
            _ = duel.AddCard(matCode, 0, 0, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
            _ = duel.AddCard(matCode, 0, 0, CardLocation.MonsterZone, 4, CardPosition.FaceUpAttack);
            EgoCard fus = duel.AddCard(contactFus1Code, 0, 0, CardLocation.Extra);

            // (Defect 3) 改名卡 Query.Code 保持原卡密，Query.Alias 输出当前生效卡密
            Span<byte> qBuf = stackalloc byte[64];
            int qLen = m1.WriteQueryInfos(qBuf, (uint)(Query.Code | Query.Alias));
            AssertEqual(16, qLen);
            AssertEqual(coreDragonCode, BinaryPrimitives.ReadUInt32LittleEndian(qBuf.Slice(8, 4)));
            AssertEqual(cyberDragonCode, BinaryPrimitives.ReadUInt32LittleEndian(qBuf.Slice(12, 4)));

            // (Defect 4a) 5 个主怪兽区全满但 EMZ 空闲时，MR5 下额外卡组可用格位数为 1，且 Idle 可见额外规则特召
            AssertEqual(0, duel.GetLocationCount(0, CardLocation.MonsterZone));
            AssertEqual(1, duel.GetLocationCountFromEx(0, fus));

            duel.Start();
            // 先进入先攻 Main1，验证满主怪兽区时 Extra Deck SpSummonProc 仍在可特召列表中并可特召至 EMZ
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
            EgoIdlePrompt idle1 = (EgoIdlePrompt)duel.CurrentPrompt!;
            AssertTrue(idle1.SpSummonable.Contains(fus));

            duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpecialSummon, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
            AssertEqual((int)CardLocation.MonsterZone, (int)fus.Location);
            AssertTrue(fus.Sequence is 5 or 6);

            // (Defect 1) Overlay 发出 MSG_MOVE 到 MonsterZone|Overlay 并正确清理原主怪兽格
            _ = duel.Messages.DrainFrames();
            duel.Overlay(xyz, [m0]);
            AssertTrue(duel.Players[0].MonsterZones[0] is null);
            AssertEqual((int)CardLocation.Overlay, (int)m0.Location);
            AssertTrue(ReferenceEquals(xyz, m0.OverlayTarget));
            uint matInfoLoc = m0.GetInfoLocation();
            AssertEqual((byte)(CardLocation.MonsterZone | CardLocation.Overlay), (byte)((matInfoLoc >> 8) & 0xFF));
            AssertEqual((byte)2, (byte)((matInfoLoc >> 16) & 0xFF));
            AssertEqual((byte)0, (byte)((matInfoLoc >> 24) & 0xFF));
            IReadOnlyList<EgoMessageFrame> ovFrames = duel.Messages.DrainFrames();
            EgoMessageFrame moveFrame = ovFrames.First(static f => f.MessageType == GameMessage.Move);
            uint wireCurInfo = BinaryPrimitives.ReadUInt32LittleEndian(moveFrame.RawMessage.AsSpan(9, 4));
            AssertEqual(matInfoLoc, wireCurInfo);

            // 推到 Turn 2 Battle Phase 验证玩家级 AvoidBattleDamage（Defect 2）
            duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step()); // P1 Main1

            // 给玩家 0 注册玩家级 EFFECT_AVOID_BATTLE_DAMAGE = 1
            EgoEffect avoid = duel.CreateEffect(xyz);
            avoid.Type = EgoEffectType.Field;
            avoid.Code = EgoEffectCode.AvoidBattleDamage;
            avoid.Property = EgoEffectFlag.PlayerTarget;
            avoid.TargetRangeSelf = 1;
            avoid.TargetRangeOpp = 0;
            avoid.IntValue = 1;
            duel.RegisterFieldEffect(avoid, 0);
            // 清空 P0 场上怪兽以便 P1 直接攻击测试玩家级免战伤
            foreach (EgoCard fc in duel.Players[0].EnumerateMonsters().ToList())
                duel.SendToGrave(fc, EgoReason.Rule);

            EgoCard p1Attacker = duel.AddCard(matCode, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
            duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToBattlePhase, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step()); // P1 BattleCmd
            AssertTrue(((EgoBattlePrompt)duel.CurrentPrompt!).Attackable.Any(a => ReferenceEquals(a.Card, p1Attacker)));
            duel.SetResponse(EgoResponseDecoder.EncodeBattleCommand(EgoBattleCommand.Attack, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)duel.Step());
            AssertEqual(8000, duel.Players[0].LifePoints);
        }

        // 4b: 验证 EraScript 运行时下 GetID() 三返回值、多张融合怪兽独立 getmetatable(c).material、以及 ACTIVITY_CHAIN 传参 Effect
        if (EraScriptEgoRuntimeFactory.IsAvailable)
        {
            List<string> luaErrors = [];
            EgoScriptRegistry luaReg = new();
            luaReg.RegisterLegacyLuaCardSource(contactFus1Code, """
                local s, id, o = GetID()
                assert(id == 99630004 and o == 1, "GetID official offset failed")
                function s.initial_effect(c)
                    local mt = getmetatable(c)
                    if mt.material == nil then
                        mt.material = { [70095154] = true }
                    end
                    Duel.AddCustomActivityCounter(id, ACTIVITY_CHAIN, s.chainfilter)
                end
                function s.chainfilter(re, tp, cid)
                    return not re:IsActiveType(TYPE_SPELL)
                end
                """);
            luaReg.RegisterLegacyLuaCardSource(contactFus2Code, """
                local s, id, o = GetID()
                assert(id == 100630005 and o == 100, "GetID custom offset failed")
                function s.initial_effect(c)
                    local mt = getmetatable(c)
                    if mt.material == nil then
                        mt.material = { [99630001] = true }
                    end
                end
                """);
            luaReg.RegisterLegacyLuaCardSource(actSpellCode, """
                local s, id = GetID()
                function s.initial_effect(c)
                    local e1 = Effect.CreateEffect(c)
                    e1:SetType(EFFECT_TYPE_ACTIVATE)
                    e1:SetCode(EVENT_FREE_CHAIN)
                    e1:SetOperation(function(e, tp) Duel.Recover(tp, 100, REASON_EFFECT) end)
                    c:RegisterEffect(e1)
                end
                """);

            using EgoDuel luaDuel = new(new EgoDuelOptions
            {
                Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
                AllowDebugApi = true,
                Team0StartHand = 1,
                Team1StartHand = 0,
                CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null,
                ScriptRegistry = luaReg,
                LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate(),
                LogHandler = (msg, kind) => { if (kind == EgoLogType.Error) luaErrors.Add(msg); }
            });

            // 牌堆列表末尾最先起手抽出，确保 actSpellCode 在先攻起手手牌中
            luaDuel.AddCard(matCode, 0, 0, CardLocation.Deck);
            luaDuel.AddCard(actSpellCode, 0, 0, CardLocation.Deck);
            luaDuel.AddCard(matCode, 1, 1, CardLocation.Deck);
            _ = luaDuel.AddCard(contactFus1Code, 0, 0, CardLocation.Extra);
            _ = luaDuel.AddCard(contactFus2Code, 0, 0, CardLocation.Extra);

            luaDuel.Start();
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)luaDuel.Step());
            AssertEqual(0, luaErrors.Count);

            // 验证两张不同融合怪兽各自通过 getmetatable(c) 写入的 c.material 互不污染且均可直接从 Card 代理读取
            string verifyMeta = """
                local ex = Duel.GetFieldGroup(0, LOCATION_EXTRA, 0)
                local found1, found2 = false, false
                for tc in ex:Iter() do
                    if tc:GetOriginalCode() == 99630004 then
                        assert(tc.material ~= nil and tc.material[70095154] == true and tc.material[99630001] == nil, "fus1 material polluted")
                        found1 = true
                    elseif tc:GetOriginalCode() == 100630005 then
                        assert(tc.material ~= nil and tc.material[99630001] == true and tc.material[70095154] == nil, "fus2 material missing")
                        found2 = true
                    end
                end
                assert(found1 and found2, "Extra deck fusion monsters not found")
                assert(Duel.GetCustomActivityCount(99630004, 0, ACTIVITY_CHAIN) == 0, "Initial custom chain activity should be 0")
                """;
            AssertTrue(luaDuel.LoadLegacyLuaSource("c99630098_check.lua", Encoding.UTF8.GetBytes(verifyMeta)));
            AssertEqual(0, luaErrors.Count);

            // 发动魔法卡，验证 ACTIVITY_CHAIN 过滤器收到 Effect 参数并计数 +1
            luaDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)luaDuel.Step());
            AssertEqual(0, luaErrors.Count);

            string verifyChainCount = """
                assert(Duel.GetCustomActivityCount(99630004, 0, ACTIVITY_CHAIN) == 1, "Spell chain activation was not counted by ACTIVITY_CHAIN filter")
                """;
            AssertTrue(luaDuel.LoadLegacyLuaSource("c99630099_check.lua", Encoding.UTF8.GetBytes(verifyChainCount)));
            AssertEqual(0, luaErrors.Count);
        }

        // 5: 验证开启 PromptZoneSelection 时，通召、盖卡（含右键取消）与手牌发动魔法均挂起 MSG_SELECT_PLACE 并落入指定格位
        using (EgoDuel placeDuel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            PromptZoneSelection = true,
            Team0StartHand = 3,
            Team1StartHand = 0,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null,
            ScriptRegistry = reg
        }))
        {
            placeDuel.AddCard(matCode, 0, 0, CardLocation.Deck);
            placeDuel.AddCard(matCode, 0, 0, CardLocation.Deck);
            placeDuel.AddCard(trapCode, 0, 0, CardLocation.Deck);
            placeDuel.AddCard(actSpellCode, 0, 0, CardLocation.Deck);
            placeDuel.AddCard(matCode, 0, 0, CardLocation.Deck);
            placeDuel.AddCard(matCode, 1, 1, CardLocation.Deck);
            placeDuel.AddCard(matCode, 1, 1, CardLocation.Deck);

            placeDuel.Start();
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());

            // 5a. 通召选择主怪兽区第 3 格（0-based Sequence = 3）
            _ = placeDuel.Messages.DrainFrames();
            placeDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(placeDuel.CurrentPrompt is EgoPlacePrompt { Count: 1 });
            IReadOnlyList<EgoMessageFrame> summonPromptFrames = placeDuel.Messages.DrainFrames();
            AssertTrue(summonPromptFrames.Any(static f => f.MessageType == GameMessage.Hint));
            AssertTrue(summonPromptFrames.Any(static f => f.MessageType == GameMessage.SelectPlace));

            placeDuel.SetResponse(EgoResponseDecoder.EncodePlaceSelection(new EgoSelectedZone(0, CardLocation.MonsterZone, 3)));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(placeDuel.Players[0].MonsterZones[3] is { Code: matCode });

            // 5b. 盖放魔陷：先测试 count == 0 取消回退手牌，再选择魔陷区第 4 格
            int trapSetIdx = ((EgoIdlePrompt)placeDuel.CurrentPrompt!).SpellTrapSetable.ToList().FindIndex(static c => c.Code == trapCode);
            AssertTrue(trapSetIdx >= 0);
            placeDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpellTrapSet, trapSetIdx));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(placeDuel.CurrentPrompt is EgoPlacePrompt { Count: 0 });
            placeDuel.SetResponse([0, 0, 0xFF]);
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(placeDuel.CurrentPrompt is EgoIdlePrompt);
            AssertEqual(0, placeDuel.Players[0].EnumerateSpells().Count());

            placeDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.SpellTrapSet, trapSetIdx));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            placeDuel.SetResponse(EgoResponseDecoder.EncodePlaceSelection(new EgoSelectedZone(0, CardLocation.SpellZone, 4)));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(placeDuel.Players[0].SpellZones[4] is { Code: trapCode });

            // 5c. 从手牌发动通常魔法选择魔陷区第 2 格
            int observedSpellSeq = -1;
            placeDuel.EventEmitted += ev =>
            {
                if (ev is EgoCardMovedEvent mv && mv.Card.Code == actSpellCode && mv.Card.Location == CardLocation.SpellZone)
                    observedSpellSeq = mv.Card.Sequence;
            };
            placeDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(placeDuel.CurrentPrompt is EgoPlacePrompt { Count: 1 });
            placeDuel.SetResponse(EgoResponseDecoder.EncodePlaceSelection(new EgoSelectedZone(0, CardLocation.SpellZone, 2)));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertEqual(2, observedSpellSeq);
            AssertEqual(8300, placeDuel.Players[0].LifePoints);

            // 5d. 验证 SelectUnselectCardAsync 发出标准 MSG_SELECT_UNSELECT_CARD（区分待选组与已选组，避免 Link/SelectSubGroup 乒乓反选）
            EgoCard monOnField = placeDuel.Players[0].MonsterZones[3]!;
            EgoCard trapOnField = placeDuel.Players[0].SpellZones[4]!;
            EgoCard? unselectFirst = null;
            EgoCard? unselectSecond = trapOnField;
            EgoEffect ig = placeDuel.CreateEffect(monOnField);
            ig.Type = EgoEffectType.Ignition;
            ig.Range = CardLocation.MonsterZone;
            ig.AsyncOperation = async (ctx, ct) =>
            {
                unselectFirst = await ctx.Duel.SelectUnselectCardAsync(0, [monOnField], [trapOnField], finishable: false, cancelable: false, min: 1, max: 2, ct);
                unselectSecond = await ctx.Duel.SelectUnselectCardAsync(0, [], [monOnField, trapOnField], finishable: true, cancelable: false, min: 1, max: 2, ct);
            };
            monOnField.RegisterEffect(ig);

            // 重新刷新 Idle 提示以看见新注册的起动效果（通过进到 Main2 或直接切到下回合/发动）
            placeDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step()); // P1 Main1
            placeDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.ToEndPhase, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step()); // P0 Main1

            _ = placeDuel.Messages.DrainFrames();
            placeDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(placeDuel.CurrentPrompt is EgoCardSelectPrompt { Finishable: false, UnselectCandidates.Count: 1 });
            IReadOnlyList<EgoMessageFrame> unselectFrames = placeDuel.Messages.DrainFrames();
            EgoMessageFrame unselectFrame = unselectFrames.First(static f => f.MessageType == GameMessage.SelectUnselect);
            AssertEqual((byte)1, unselectFrame.RawMessage[6]); // count1 = 1 (selectCards)
            AssertEqual((byte)1, unselectFrame.RawMessage[15]); // count2 = 1 (unselectCards)

            // 第 1 步选第 0 张（monOnField），第 2 步 finishable=true 发送 -1 完成选择
            placeDuel.SetResponse(EgoResponseDecoder.EncodeCardSelection(0));
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(placeDuel.CurrentPrompt is EgoCardSelectPrompt { Finishable: true, UnselectCandidates.Count: 2 });
            placeDuel.SetResponse(-1);
            AssertEqual((int)EgoDuelStatus.Awaiting, (int)placeDuel.Step());
            AssertTrue(ReferenceEquals(monOnField, unselectFirst));
            AssertTrue(unselectSecond is null);
        }
    }

    private sealed class InlineCardScript(Action<EgoDuel, EgoCard> init) : IEgoCardScript
    {
        public void InitializeCard(EgoDuel duel, EgoCard card) => init(duel, card);
    }
}
