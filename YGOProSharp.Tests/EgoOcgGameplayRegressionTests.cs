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

        // 3. 验证 QUERY_ALIAS 写出真实 Alias（非异画为 0，异画为基卡卡密）
        EgoCard altCard = duel.AddCard(altArtCode, 0, 0, CardLocation.Grave);
        AssertEqual((int)CardPosition.FaceUp, (int)altCard.Position);

        Span<byte> qBuf = stackalloc byte[64];
        int writtenAlt = altCard.WriteQueryInfos(qBuf, (uint)Query.Alias);
        AssertEqual(12, writtenAlt);
        AssertEqual(baseArtCode, BinaryPrimitives.ReadUInt32LittleEndian(qBuf.Slice(8, 4)));

        int writtenNonAlias = linkMon.WriteQueryInfos(qBuf, (uint)Query.Alias);
        AssertEqual(12, writtenNonAlias);
        AssertEqual(0U, BinaryPrimitives.ReadUInt32LittleEndian(qBuf.Slice(8, 4)));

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

    private sealed class InlineCardScript(Action<EgoDuel, EgoCard> init) : IEgoCardScript
    {
        public void InitializeCard(EgoDuel duel, EgoCard card) => init(duel, card);
    }
}
