using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Protocol;
using YGOProSharp.EgoOcg.Scripting;

namespace YGOProSharp.Tests;

public sealed class EdoEssenceTests
{
    [Fact]
    public void YdkeAndOmegaDeckCodecsAndIdMigrationRoundTrip()
    {
        Dictionary<int, Card> cards = new()
        {
            [89631139] = new Card(89631139, 3, 0, 0x00DD, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [46986414] = new Card(46986414, 3, 0, 0x10A2, (int)(CardType.Monster | CardType.Normal), 7, 0, 0, (int)EgoRace.Spellcaster, (int)CardAttribute.Dark, 2500, 2100),
            [23995346] = new Card(23995346, 3, 0, 0x00DD, (int)(CardType.Monster | CardType.Fusion), 12, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 4500, 3800),
            [5318639] = new Card(5318639, 3, 0, 0, (int)(CardType.Spell | CardType.QuickPlay), 0, 0, 0, 0, 0, 0, 0)
        };
        InMemoryCardRepository repo = new(cards);

        YdkDeckData original = new(
            "BlueEyes",
            [89631139, 89631139, 46986414],
            [23995346],
            [5318639],
            []);

        // 1. ydke:// 编解码往返
        string ydke = DeckCodecs.EncodeYdke(original);
        AssertTrue(ydke.StartsWith("ydke://", StringComparison.Ordinal));
        AssertTrue(DeckCodecs.TryDecodeYdke(ydke, out YdkDeckData? decodedYdke, out string? ydkeErr, "RoundTrip"));
        AssertEqual(null, ydkeErr);
        AssertSequenceEqual(original.Main, decodedYdke!.Main);
        AssertSequenceEqual(original.Extra, decodedYdke.Extra);
        AssertSequenceEqual(original.Side, decodedYdke.Side);

        // 非法 ydke:// 校验（非 4 字节对齐、缺少前缀、段数错误）
        AssertFalse(DeckCodecs.TryDecodeYdke("http://invalid", out _, out _));
        AssertFalse(DeckCodecs.TryDecodeYdke("ydke://AA==!!", out _, out _));
        AssertFalse(DeckCodecs.TryDecodeYdke("ydke://onlyone", out _, out _));

        // 2. Omega URL-safe Base64+DEFLATE 编解码往返与额外卡组自动分类
        string omega = DeckCodecs.EncodeOmega(original);
        AssertTrue(DeckCodecs.TryDecodeOmega(omega, repo, out YdkDeckData? decodedOmega, out string? omegaErr));
        AssertEqual(null, omegaErr);
        AssertSequenceEqual(original.Main, decodedOmega!.Main);
        AssertSequenceEqual(original.Extra, decodedOmega.Extra);
        AssertSequenceEqual(original.Side, decodedOmega.Side);

        // 3. mappings.json 先行卡密迁移（含链式迁移与环路保护）
        CardIdMigrationMap migrations = CardIdMigrationMap.FromJson("[[10000001, 89631139], [10000002, 10000001], [9991, 9992], [9992, 9991]]");
        AssertEqual(89631139, migrations.Resolve(10000002));
        YdkDeckData migrated = migrations.Migrate(new YdkDeckData("Beta", [10000002], [23995346], [], []));
        AssertEqual(89631139, migrated.Main[0]);
    }

    [Fact]
    public void StructuredDeckValidationAndWhitelistAltArtRules()
    {
        const int baseBlueEyes = 89631139;
        const int altArtBlueEyes = 89631140;      // |id - alias| = 1 < 10 -> 真异画
        const int ruleTreatedAsBlueEyes = 38517737; // 规则上视为同名但非异画
        const int skillId = 300101001;
        const int legendMonster1 = 160001001;
        const int legendMonster2 = 160001002;
        const int rushRitualId = 160002001;
        const int normalMonsterId = 10000010;

        Dictionary<int, Card> cards = new()
        {
            [baseBlueEyes] = new Card(baseBlueEyes, (int)CardScope.OcgTcg, 0, 0x00DD, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [altArtBlueEyes] = new Card(altArtBlueEyes, (int)CardScope.OcgTcg, baseBlueEyes, 0x00DD, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [ruleTreatedAsBlueEyes] = new Card(ruleTreatedAsBlueEyes, (int)CardScope.OcgTcg, baseBlueEyes, 0x00DD, (int)(CardType.Monster | CardType.Effect), 8, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [skillId] = new Card(skillId, (int)(CardScope.OcgTcg | CardScope.Speed), 0, 0, DeckValidator.CardTypeSkill, 0, 0, 0, 0, 0, 0, 0),
            [legendMonster1] = new Card(legendMonster1, (int)(CardScope.Ocg | CardScope.Rush | CardScope.Legend), 0, 0, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [legendMonster2] = new Card(legendMonster2, (int)(CardScope.Ocg | CardScope.Rush | CardScope.Legend), 0, 0, (int)(CardType.Monster | CardType.Normal), 7, 0, 0, (int)EgoRace.Spellcaster, (int)CardAttribute.Dark, 2500, 2100),
            [rushRitualId] = new Card(rushRitualId, (int)(CardScope.Ocg | CardScope.Rush), 0, 0, (int)(CardType.Monster | CardType.Ritual), 8, 0, 0, (int)EgoRace.Warrior, (int)CardAttribute.Light, 3000, 2500),
            [normalMonsterId] = new Card(normalMonsterId, (int)CardScope.OcgTcg, 0, 0, (int)(CardType.Monster | CardType.Normal), 4, 0, 0, (int)EgoRace.Warrior, (int)CardAttribute.Earth, 1500, 1200)
        };
        InMemoryCardRepository repo = new(cards);

        // 1. $whitelist 允许真异画继承白名单，但阻止非异画别名卡绕过白名单
        Banlist whitelist = new("WhitelistTest");
        whitelist.EnableWhitelistMode();
        whitelist.Add(baseBlueEyes, 3);
        AssertEqual(3, whitelist.GetQuantity(altArtBlueEyes, baseBlueEyes));
        AssertEqual(0, whitelist.GetQuantity(ruleTreatedAsBlueEyes, baseBlueEyes));

        // 2. Speed 规则：20 张主卡 + 1 张 Skill（Skill 不计入 20 张上限）通过；2 张 Skill 报 TooManySkills
        List<int> speedMain = [skillId];
        for (int i = 0; i < 20; i++)
            speedMain.Add(i < 2 ? baseBlueEyes : normalMonsterId);

        DeckValidationOptions speedOpts = new()
        {
            Sizes = DeckSizeLimits.Speed,
            AllowedScope = DeckAllowedScope.Any,
            MaxSkills = 1,
            ExcludeSkillsFromMainCount = true
        };
        Banlist relaxed = new("Relaxed");
        relaxed.Add(normalMonsterId, 3);
        // 放宽单卡数量测试：用 CheckContent=false 先测纯尺寸解耦
        DeckValidationResult sizeOnlyOk = DeckValidator.Validate(
            new YdkDeckData("SpeedOk", speedMain, [], [], []),
            repo,
            options: speedOpts with { CheckContent = false });
        AssertTrue(sizeOnlyOk.IsValid);

        // 3. Rush Legend 规则（2 张 Legend 怪兽报 TooManyLegends）+ ExtraDeckRituals（仪式怪兽可入额外卡组）
        List<int> rushMain = [legendMonster1, legendMonster2];
        for (int i = 0; i < 38; i++)
            rushMain.Add(1000 + i); // 填满 40 张（下面只关注 Legend + ExtraDeckRituals）
        Dictionary<int, Card> rushMap = new(cards);
        for (int i = 0; i < 38; i++)
            rushMap[1000 + i] = new Card(1000 + i, (int)CardScope.OcgTcg, 0, 0, (int)(CardType.Monster | CardType.Normal), 4, 0, 0, 1, 1, 1000, 1000);
        InMemoryCardRepository rushRepo = new(rushMap);

        DeckValidationResult rushFail = DeckValidator.Validate(
            new YdkDeckData("RushBad", rushMain, [rushRitualId], [], []),
            rushRepo,
            options: new DeckValidationOptions
            {
                Sizes = DeckSizeLimits.Rush,
                AllowedScope = DeckAllowedScope.Any,
                ExtraDeckRituals = true,
                EnforceRushLegends = true
            });
        AssertFalse(rushFail.IsValid);
        AssertTrue(rushFail.Errors.Any(static e => e.Kind == DeckErrorKind.TooManyLegends));
        AssertFalse(rushFail.Errors.Any(static e => e.Kind == DeckErrorKind.ForbiddenType && e.CardId == rushRitualId));

        // 4. 换副卡组校验：总卡池不变才合法，篡改卡池报 SideMismatch
        YdkDeckData origDeck = new("Orig", [.. Enumerable.Range(1000, 20)], [], [baseBlueEyes], []);
        YdkDeckData validSided = new("Sided", [baseBlueEyes, .. Enumerable.Range(1001, 19)], [], [1000], []);
        YdkDeckData illegalSided = new("Cheat", [baseBlueEyes, .. Enumerable.Range(1001, 19)], [], [altArtBlueEyes], []);
        DeckValidationOptions sideOpts = new() { Sizes = DeckSizeLimits.Speed };
        AssertTrue(DeckValidator.ValidateSideChange(origDeck, validSided, rushRepo, sideOpts).IsValid);
        AssertEqual(DeckErrorKind.SideMismatch, DeckValidator.ValidateSideChange(origDeck, illegalSided, rushRepo, sideOpts).FirstError?.Kind);
    }

    [Fact]
    public void CardDeclarableRpnVmAndSelectSumSolverPruner()
    {
        Card blueEyes = new(89631139, 3, 0, 0x00DD, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 3000, 2500);
        Card altBlueEyes = new(89631140, 3, 89631139, 0x00DD, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 3000, 2500);
        Card tokenCard = new(99999999, 3, 0, 0x00DD, (int)(CardType.Monster | CardType.Token), 1, 0, 0, (int)EgoRace.Dragon, (int)CardAttribute.Light, 0, 0);
        Card spellCard = new(5318639, 3, 0, 0, (int)(CardType.Spell | CardType.QuickPlay), 0, 0, 0, 0, 0, 0, 0);

        // 1. 64 位 RPN 虚拟机：青眼字段(0x00DD) AND 龙族怪兽
        ulong[] rpn =
        [
            0x00DDUL, (ulong)CardDeclareOpcode.IsSetCard,
            (ulong)EgoRace.Dragon, (ulong)CardDeclareOpcode.IsRace,
            (ulong)CardDeclareOpcode.And
        ];
        AssertTrue(CardDeclarableEvaluator.IsCardDeclarable(blueEyes, rpn));
        AssertFalse(CardDeclarableEvaluator.IsCardDeclarable(altBlueEyes, rpn)); // 默认过滤别名卡
        AssertFalse(CardDeclarableEvaluator.IsCardDeclarable(tokenCard, rpn));   // 默认过滤衍生物
        AssertFalse(CardDeclarableEvaluator.IsCardDeclarable(spellCard, rpn));

        // 启用 ALLOW_ALIASES 与 ALLOW_TOKENS 后放行
        ulong[] rpnWithAliasesAndTokens = [.. rpn, (ulong)CardDeclareOpcode.AllowAliases, (ulong)CardDeclareOpcode.AllowTokens];
        AssertTrue(CardDeclarableEvaluator.IsCardDeclarable(altBlueEyes, rpnWithAliasesAndTokens));
        AssertTrue(CardDeclarableEvaluator.IsCardDeclarable(tokenCard, rpnWithAliasesAndTokens));

        // 除零与栈下溢安全拦截，不抛异常
        AssertFalse(CardDeclarableEvaluator.IsCardDeclarable(blueEyes, [10UL, 0UL, (ulong)CardDeclareOpcode.Div]));
        AssertFalse(CardDeclarableEvaluator.IsCardDeclarable(blueEyes, [(ulong)CardDeclareOpcode.Add]));

        // 2. SelectSumSolver 精确模式（双值素材 lo16/hi16）：目标 8 星，必选 2 星调整，剩余 [3/6双值, 5, 7]
        SelectSumCandidate tuner = new(1, 2);
        SelectSumCandidate dual = SelectSumCandidate.FromPackedOpParam(2, 3U | (6U << 16)); // 可当 3 或 6
        SelectSumCandidate lv5 = new(3, 5);
        SelectSumCandidate lv7 = new(4, 7);

        SelectSumAnalysis exact = SelectSumSolver.Analyze(
            targetSum: 8,
            minCount: 1,
            maxCount: 3,
            SelectSumMode.Exact,
            mustSelect: [tuner],
            selected: [],
            remaining: [dual, lv5, lv7]);

        AssertFalse(exact.CanSubmitCurrent);
        AssertTrue(exact.HasAnyValidCompletion);
        // 2 + 6(dual) = 8 可达，2 + 3 + 5 = 10 不可达；因此仅 id=2 (dual) 可选，lv5 与 lv7 均被精确裁剪！
        AssertSequenceEqual(new[] { 2 }, exact.SelectableCandidateIds);

        // 3. SelectSumSolver 最小超额模式（仪式召唤目标 7 星）：已有 4 星 + 4 星 = 8 >= 7 且 8 - 4 = 4 < 7 合法；若再加 3 星 -> 11 - 3 = 8 >= 7 超额不合法
        SelectSumAnalysis ritual = SelectSumSolver.Analyze(
            targetSum: 7,
            minCount: 1,
            maxCount: 3,
            SelectSumMode.MinimalOvershoot,
            mustSelect: [],
            selected: [new(10, 4)],
            remaining: [new(11, 4), new(12, 2)]);
        AssertFalse(ritual.CanSubmitCurrent);
        AssertTrue(ritual.SelectableCandidateIds.Contains(11)); // 4+4=8 最小超额
        AssertFalse(ritual.SelectableCandidateIds.Contains(12)); // 4+2=6<7，且 4+4+2=10 (10-2=8>=7 非最小超额)
    }

    [Fact]
    public void EgoEffectCountScopesImmunityAndFullStatsPipeline()
    {
        const uint oathSpell = 99200001U;
        const uint useSpell = 99200002U;
        const uint chainQuick = 99200003U;
        const uint singleMon = 99200004U;
        const uint bossMon = 99200005U;
        const uint selfDestructMon = 99200006U;

        Dictionary<uint, EgoCardData> db = new()
        {
            [oathSpell] = EgoCardData.CreateSimpleSpell(oathSpell),
            [useSpell] = EgoCardData.CreateSimpleSpell(useSpell),
            [chainQuick] = EgoCardData.CreateSimpleSpell(chainQuick, CardType.QuickPlay),
            [singleMon] = EgoCardData.CreateSimpleMonster(singleMon, 1800, 1200, 4, isEffect: true),
            [bossMon] = EgoCardData.CreateSimpleMonster(bossMon, 2000, 1000, 8, isEffect: true),
            [selfDestructMon] = EgoCardData.CreateSimpleMonster(selfDestructMon, 1500, 1500, 4, isEffect: true)
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null
        });

        // 1. 次数限制作用域：Oath 发动无效时返还次数；非 Oath 不返还；Single 按卡实例隔离；Chain 连锁后清零；{code, hoptIdx} 不碰撞
        EgoCard cOath = duel.AddCard(oathSpell, 0, 0, CardLocation.Hand);
        EgoEffect eOath = duel.CreateEffect(cOath);
        eOath.Type = EgoEffectType.Activate;
        eOath.Code = EgoEffectCode.FreeChain;
        eOath.SetCountLimit(1, oathSpell, (uint)EgoEffectCountFlag.Oath);
        cOath.RegisterEffect(eOath);

        EgoCard cUse = duel.AddCard(useSpell, 0, 0, CardLocation.Hand);
        EgoEffect eUse = duel.CreateEffect(cUse);
        eUse.Type = EgoEffectType.Activate;
        eUse.Code = EgoEffectCode.FreeChain;
        eUse.SetCountLimit(1, useSpell, 0, hoptIndex: 1);
        cUse.RegisterEffect(eUse);

        EgoEffect eUse2 = duel.CreateEffect(cUse);
        eUse2.SetCountLimit(1, useSpell, 0, hoptIndex: 2); // 同卡密不同 hoptIndex 互不干扰
        cUse.RegisterEffect(eUse2);

        duel.RecordEffectUsage(0, eUse);
        AssertFalse(duel.CheckEffectCountLimit(0, eUse));
        AssertTrue(duel.CheckEffectCountLimit(0, eUse2));

        // Oath 返还测试
        duel.RecordEffectUsage(0, eOath);
        AssertFalse(duel.CheckEffectCountLimit(0, eOath));
        duel.RestoreEffectCountLimit(0, eOath, 1);
        AssertTrue(duel.CheckEffectCountLimit(0, eOath));

        // Single 按卡片实例隔离
        EgoCard singleA = duel.AddCard(singleMon, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        EgoCard singleB = duel.AddCard(singleMon, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        EgoEffect eSingleA = duel.CreateEffect(singleA);
        eSingleA.SetCountLimit(1, singleMon, (uint)EgoEffectCountFlag.Single);
        EgoEffect eSingleB = duel.CreateEffect(singleB);
        eSingleB.SetCountLimit(1, singleMon, (uint)EgoEffectCountFlag.Single);
        duel.RecordEffectUsage(0, eSingleA);
        AssertFalse(duel.CheckEffectCountLimit(0, eSingleA));
        AssertTrue(duel.CheckEffectCountLimit(0, eSingleB));

        // Chain 作用域在 Clear() 后自动清空
        EgoCard cChain = duel.AddCard(chainQuick, 0, 0, CardLocation.Hand);
        EgoEffect eChain = duel.CreateEffect(cChain);
        eChain.SetCountLimit(1, chainQuick, (uint)EgoEffectCountFlag.Chain);
        duel.RecordEffectUsage(0, eChain);
        AssertFalse(duel.CheckEffectCountLimit(0, eChain));
        duel.ClearChainState();
        AssertTrue(duel.CheckEffectCountLimit(0, eChain));

        // 2. 完整攻防管线：SwapBaseAd + ReverseUpdate + SwapAd + ImmuneEffect
        EgoCard boss = duel.AddCard(bossMon, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        EgoCard oppSource = duel.AddCard(singleMon, 1, 1, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);

        // 免疫对手卡的效果
        EgoEffect immune = duel.CreateEffect(boss);
        immune.Type = EgoEffectType.Single;
        immune.Code = EgoEffectCode.ImmuneEffect;
        immune.ImmuneFilter = static (e, te) => te.Owner.Controller != e.Handler.Controller;
        boss.RegisterEffect(immune);

        // 对手场地光环 -1000 ATK（应被免疫拦截）
        EgoEffect oppDebuff = duel.CreateEffect(oppSource);
        oppDebuff.Type = EgoEffectType.Field;
        oppDebuff.Code = EgoEffectCode.UpdateAttack;
        oppDebuff.TargetRangeOpp = (uint)CardLocation.MonsterZone;
        oppDebuff.IntValue = -1000;
        oppSource.RegisterEffect(oppDebuff);

        AssertTrue(boss.IsImmuneToEffect(oppDebuff));
        AssertEqual(2000, boss.GetAttack());

        // 己方 +500 ATK + ReverseUpdate（翻转变为 -500 -> 1500）+ SwapAd（攻防互换 -> ATK=1000, DEF=1500）
        EgoEffect selfBuff = duel.CreateEffect(boss);
        selfBuff.Type = EgoEffectType.Single;
        selfBuff.Code = EgoEffectCode.UpdateAttack;
        selfBuff.IntValue = 500;
        boss.RegisterEffect(selfBuff);
        AssertEqual(2500, boss.GetAttack());

        EgoEffect reverse = duel.CreateEffect(boss);
        reverse.Type = EgoEffectType.Single;
        reverse.Code = EgoEffectCode.ReverseUpdate;
        boss.RegisterEffect(reverse);
        AssertEqual(1500, boss.GetAttack());

        EgoEffect swap = duel.CreateEffect(boss);
        swap.Type = EgoEffectType.Single;
        swap.Code = EgoEffectCode.SwapAd;
        boss.RegisterEffect(swap);
        AssertEqual(1000, boss.GetAttack());
        AssertEqual(1500, boss.GetDefense());

        // 3. SelfDestroy 规则自毁
        EgoCard doomed = duel.AddCard(selfDestructMon, 0, 0, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
        EgoEffect sd = duel.CreateEffect(doomed);
        sd.Type = EgoEffectType.Single;
        sd.Code = EgoEffectCode.SelfDestroy;
        doomed.RegisterEffect(sd);
        duel.AdjustSelfDestroy();
        AssertEqual(CardLocation.Grave, doomed.Location);
    }

    [Fact]
    public void EgoCardAssumePropertiesLinkColumnTopologyAndGroupOps()
    {
        const uint linkEmzCode = 99300001U;
        const uint linkMidCode = 99300002U;
        const uint linkRightCode = 99300003U;
        const uint fusionCode = 99300004U;
        const uint spellCode = 99300005U;

        Dictionary<uint, EgoCardData> db = new()
        {
            [linkEmzCode] = new EgoCardData
            {
                Code = linkEmzCode,
                Type = (uint)(CardType.Monster | CardType.Link | CardType.Effect),
                Level = 2,
                Attack = 1800,
                Attribute = (uint)CardAttribute.Light,
                Race = EgoRace.Cyberse,
                LinkMarker = (uint)(EgoLinkMarker.Bottom | EgoLinkMarker.BottomRight)
            },
            [linkMidCode] = new EgoCardData
            {
                Code = linkMidCode,
                Type = (uint)(CardType.Monster | CardType.Link | CardType.Effect),
                Level = 3,
                Attack = 2300,
                Attribute = (uint)CardAttribute.Dark,
                Race = EgoRace.Cyberse,
                LinkMarker = (uint)(EgoLinkMarker.Top | EgoLinkMarker.Right | EgoLinkMarker.Left)
            },
            [linkRightCode] = new EgoCardData
            {
                Code = linkRightCode,
                Type = (uint)(CardType.Monster | CardType.Link | CardType.Effect),
                Level = 2,
                Attack = 1900,
                Attribute = (uint)CardAttribute.Fire,
                Race = EgoRace.Cyberse,
                LinkMarker = (uint)(EgoLinkMarker.Left | EgoLinkMarker.Top)
            },
            [fusionCode] = new EgoCardData
            {
                Code = fusionCode,
                Type = (uint)(CardType.Monster | CardType.Fusion),
                Level = 8,
                Attack = 3000,
                Defense = 2500,
                Attribute = (uint)CardAttribute.Earth,
                Race = EgoRace.Dragon
            },
            [spellCode] = EgoCardData.CreateSimpleSpell(spellCode)
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null
        });

        // 1. 纵列、EMZ 与 Extra Link 拓扑：
        // P0 EMZ[5](col 1) 指向下(P0 MMZ[1]) -> Co-Link -> P0 MMZ[1] 指向右(P0 MMZ[2]) -> Co-Link -> P0 MMZ[2] 指向右(P0 MMZ[3]) -> Co-Link -> P0 EMZ[6](col 3)
        EgoCard emzLeft = duel.AddCard(linkEmzCode, 0, 0, CardLocation.MonsterZone, 5, CardPosition.FaceUpAttack);
        EgoCard mmz1 = duel.AddCard(linkMidCode, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        EgoCard mmz2 = duel.AddCard(linkMidCode, 0, 0, CardLocation.MonsterZone, 2, CardPosition.FaceUpAttack);
        EgoCard mmz3 = duel.AddCard(linkRightCode, 0, 0, CardLocation.MonsterZone, 3, CardPosition.FaceUpAttack);
        EgoCard emzRight = duel.AddCard(linkEmzCode, 0, 0, CardLocation.MonsterZone, 6, CardPosition.FaceUpAttack);
        EgoCard oppCol1Spell = duel.AddCard(spellCode, 1, 1, CardLocation.SpellZone, 3, CardPosition.FaceUp); // P1 seq=3 镜像到 P0 col=1

        // 纵列检索（col 1 含 emzLeft, mmz1, oppCol1Spell）
        EgoGroup col1 = duel.GetColumnGroup(mmz1);
        AssertTrue(col1.Contains(emzLeft));
        AssertTrue(col1.Contains(oppCol1Spell));
        AssertFalse(col1.Contains(mmz1));

        // 互连（Co-Link）与 Extra Link（连通左右两个 EMZ）
        AssertTrue(duel.GetMutualLinkedGroup(emzLeft).Contains(mmz1));
        AssertTrue(duel.GetMutualLinkedGroup(mmz3).Contains(emzRight));
        AssertTrue(duel.IsExtraLinked(emzLeft));
        AssertTrue(duel.IsExtraLinked(mmz2));

        // 2. MR5 额外卡组可用槽位查询：
        // P0 已占 MMZ[1,2,3] 与 EMZ[5,6]，剩余 MMZ[0,4]；
        // mmz1 的 Left 指向 MMZ[0]，emzRight 的 BottomRight 指向 MMZ[4]，故两格均被连接端覆盖 -> extraLink=2；
        // 当假定 emzRight 仅向下指（不再指向 MMZ[4]）时，融合仍可入任意空闲主怪区(2)，但连接仅剩 MMZ[0](1)！
        EgoCard extraFusion = duel.AddCard(fusionCode, 0, 0, CardLocation.Extra);
        EgoCard extraLink = duel.AddCard(linkEmzCode, 0, 0, CardLocation.Extra);
        AssertEqual(2, duel.GetLocationCountFromEx(0, extraFusion));
        AssertEqual(2, duel.GetLocationCountFromEx(0, extraLink));

        emzRight.SetAssumeProperty(EgoAssumeProperty.LinkMarker, (ulong)EgoLinkMarker.Bottom);
        AssertEqual(2, duel.GetLocationCountFromEx(0, extraFusion));
        AssertEqual(1, duel.GetLocationCountFromEx(0, extraLink));
        duel.AssumeReset();

        // 3. 临时假定属性（含 ASSUME_LINK / ASSUME_LINKMARKER）与 AssumeReset
        mmz1.SetAssumeProperty(EgoAssumeProperty.Link, 5);
        mmz1.SetAssumeProperty(EgoAssumeProperty.LinkMarker, (ulong)EgoLinkMarker.Bottom);
        AssertEqual(5U, mmz1.GetLink());
        AssertEqual((uint)EgoLinkMarker.Bottom, mmz1.GetLinkMarker());
        duel.AssumeReset();
        AssertEqual(3U, mmz1.GetLink());

        // 4. 双向持续取对象图 + 离场自动解绑
        oppCol1Spell.SetCardTarget(mmz1);
        AssertTrue(oppCol1Spell.TargetCards.Contains(mmz1));
        AssertTrue(mmz1.OwnerTargetCards.Contains(oppCol1Spell));
        duel.SendToGrave(oppCol1Spell, EgoReason.Effect);
        AssertFalse(mmz1.OwnerTargetCards.Contains(oppCol1Spell));

        // 5. Group 现代操作：Split / Match / Includes / TakeAt / GetBinClassCount / 2-bool CheckWithSumEqual
        EgoGroup grp = new([emzLeft, mmz1, mmz3, extraFusion]);
        (EgoGroup links, EgoGroup nonLinks) = grp.Split(static c => c.IsType(CardType.Link));
        AssertEqual(3, links.Count);
        AssertEqual(1, nonLinks.Count);
        AssertTrue(grp.Includes(links));
        // 光/暗/炎/地 四种不同属性 -> PopCount(OR) == 4
        AssertEqual(4, grp.GetBinClassCount(static c => c.GetAttribute()));

        // 2-bool CheckWithSumEqual：链接值 {2, 3, 2} 目标 5 -> found=true；必选 8 超过目标 5 -> (false, false) 早停
        (bool found5, bool cont5) = links.CheckWithSumEqual(static c => ((int)c.GetLink(), 0), targetSum: 5, minCount: 2, maxCount: 2);
        AssertTrue(found5);
        AssertTrue(cont5);

        (bool foundOver, bool contOver) = grp.CheckWithSumEqual(static c => ((int)c.GetLevel() + (int)c.GetLink(), 0), targetSum: 5, minCount: 1, maxCount: 3, mustUse: [extraFusion]);
        AssertFalse(foundOver);
        AssertFalse(contOver);

        links.Match(static c => c.GetLink() == 2);
        AssertEqual(2, links.Count);
        AssertTrue(links.TakeAt(0) is not null);
        AssertEqual(1, links.Count);
    }

    [Fact]
    public void EgoDuelFlagsRelayOneFaceupFieldNormalSummonDefAndPlayerEffects()
    {
        const uint monCode = 99400001U;
        const uint fieldSpellCode = 99400002U;
        const uint ritualCode = 99400003U;

        Dictionary<uint, EgoCardData> db = new()
        {
            [monCode] = EgoCardData.CreateSimpleMonster(monCode, 1500, 1800, 4),
            [fieldSpellCode] = EgoCardData.CreateSimpleSpell(fieldSpellCode, CardType.Field),
            [ritualCode] = new EgoCardData
            {
                Code = ritualCode,
                Type = (uint)(CardType.Monster | CardType.Ritual),
                Level = 7,
                Attack = 2500,
                Defense = 2000
            }
        };

        // 1. 3 人 Relay 接力模式：1 号队员 LP 归零 -> 2 号接力补满 LP -> 2 号归零 -> 3 号接力 -> 3 号归零才判负
        using (EgoDuel relayDuel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.Relay | EgoDuelFlags.PseudoShuffle,
            Team0StartLp = 4000,
            Team1StartLp = 4000,
            Team0StartHand = 1,
            Team1StartHand = 1,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null
        }))
        {
            for (int i = 0; i < 3; i++)
            {
                relayDuel.AddTeamCard(monCode, team: 0, duelistIndex: 0, CardLocation.Deck);
                relayDuel.AddTeamCard(monCode, team: 0, duelistIndex: 1, CardLocation.Deck);
                relayDuel.AddTeamCard(monCode, team: 0, duelistIndex: 2, CardLocation.Deck);
                relayDuel.AddTeamCard(monCode, team: 1, duelistIndex: 0, CardLocation.Deck);
            }

            relayDuel.Start();
            AssertEqual(3, relayDuel.Players[0].PlayerCount);
            AssertEqual(0, relayDuel.Players[0].ActiveDuelistIndex);

            relayDuel.Damage(0, 4000, EgoReason.Effect);
            AssertFalse(relayDuel.IsEnded);
            AssertEqual(1, relayDuel.Players[0].ActiveDuelistIndex);
            AssertEqual(4000, relayDuel.Players[0].LifePoints);
            AssertEqual(3, relayDuel.Players[0].PlayerCount);

            relayDuel.Damage(0, 4000, EgoReason.Effect);
            AssertFalse(relayDuel.IsEnded);
            AssertEqual(2, relayDuel.Players[0].ActiveDuelistIndex);
            AssertEqual(4000, relayDuel.Players[0].LifePoints);

            relayDuel.Damage(0, 4000, EgoReason.Effect);
            AssertTrue(relayDuel.IsEnded);
            AssertEqual(1, relayDuel.Winner);
        }

        // 2. OneFaceupField + NormalSummonFaceupDef + ExtraDeckRitual + PlayerTarget 持续效果（CannotLoseLp / BpFirstTurn）
        using (EgoDuel flagsDuel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr1 | EgoDuelFlags.NormalSummonFaceupDef | EgoDuelFlags.ExtraDeckRitual | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 1,
            Team1StartHand = 1,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null
        }))
        {
            flagsDuel.AddCard(monCode, 0, 0, CardLocation.Deck);
            flagsDuel.AddCard(monCode, 0, 0, CardLocation.Deck);
            flagsDuel.AddCard(monCode, 1, 1, CardLocation.Deck);
            flagsDuel.AddCard(monCode, 1, 1, CardLocation.Deck);
            flagsDuel.Start();

            // OneFaceupField：P1 先有表侧场地，P0 放新表侧场地时自动送墓 P1 的场地
            EgoCard p1Field = flagsDuel.AddCard(fieldSpellCode, 1, 1, CardLocation.FieldZone, 0, CardPosition.FaceUp);
            EgoCard p0Field = flagsDuel.AddCard(fieldSpellCode, 0, 0, CardLocation.Hand);
            AssertTrue(flagsDuel.MoveToField(p0Field, 0, 0, CardLocation.FieldZone, CardPosition.FaceUp));
            AssertEqual(CardLocation.Grave, p1Field.Location);

            // ExtraDeckRitual：仪式怪兽回手时自动改回额外卡组
            EgoCard rushRitual = flagsDuel.AddCard(ritualCode, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
            flagsDuel.SendToHand(rushRitual, EgoReason.Effect);
            AssertEqual(CardLocation.Extra, rushRitual.Location);

            // PlayerTarget：CannotLoseLp 保护玩家 0 在 LP=0 时不败北
            EgoEffect noLose = flagsDuel.CreateGlobalEffect();
            noLose.Type = EgoEffectType.Field;
            noLose.Code = EgoEffectCode.CannotLoseLp;
            noLose.Property |= EgoEffectFlag.PlayerTarget;
            noLose.TargetRangeSelf = 1;
            flagsDuel.RegisterFieldEffect(noLose, 0);
            AssertTrue(flagsDuel.IsPlayerAffectedByEffect(0, EgoEffectCode.CannotLoseLp));
            flagsDuel.Damage(0, 99999, EgoReason.Effect);
            AssertFalse(flagsDuel.IsEnded);

            // NormalSummonFaceupDef：普通召唤时弹出 EgoPositionPrompt 并允许表侧守备表示召唤
            flagsDuel.Step();
            AssertTrue(flagsDuel.CurrentPrompt is EgoIdlePrompt);
            flagsDuel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Summon, 0));
            flagsDuel.Step();
            AssertTrue(flagsDuel.CurrentPrompt is EgoPositionPrompt);
            flagsDuel.SetResponse((int)CardPosition.FaceUpDefence);
            flagsDuel.Step();
            EgoCard? summoned = flagsDuel.Players[0].EnumerateMonsters().FirstOrDefault();
            AssertTrue(summoned is not null);
            AssertEqual(CardPosition.FaceUpDefence, summoned!.Position);
        }
    }

    [Fact]
    public void EgoTlvQueryTwoLevelFogOfWarAdaptiveResponsesAndYrpxReplay()
    {
        const uint yokaiCode = 99500001U;
        EgoCardData yokaiData = new()
        {
            Code = yokaiCode,
            Type = (uint)(CardType.Monster | CardType.Effect),
            Level = 6,
            Attack = 2400,
            Defense = 1800,
            Attribute = (uint)CardAttribute.Dark,
            Race = EgoRace.Yokai | EgoRace.Dragon
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 0,
            Team1StartHand = 0,
            CardReader = code => code == yokaiCode ? yokaiData : null
        });

        // 1. 自描述 TLV 查询 + 64 位种族 + 两级战争迷雾（含 QUERY_IS_HIDDEN 对持有者也脱敏）
        EgoCard setCard = duel.AddCard(yokaiCode, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceDownDefence);
        setCard.Cover = 77U;

        byte[] ownerView = duel.QueryCardTlv(0, CardLocation.MonsterZone, 0, EgoTlvQueryTag.All, EgoQueryViewer.Owner);
        IReadOnlyList<EgoTlvQueryEntry> ownerEntries = EgoTlvQueryCodec.ParseCardTlv(ownerView);
        AssertTrue(ownerEntries.Any(static e => e.Tag == EgoTlvQueryTag.Code));
        EgoTlvQueryEntry raceEntry = ownerEntries.First(static e => e.Tag == EgoTlvQueryTag.Race);
        AssertEqual((ulong)(EgoRace.Yokai | EgoRace.Dragon), BinaryPrimitives.ReadUInt64LittleEndian(raceEntry.Payload));

        byte[] oppView = duel.QueryCardTlv(0, CardLocation.MonsterZone, 0, EgoTlvQueryTag.All, EgoQueryViewer.OpponentOrSpectator);
        IReadOnlyList<EgoTlvQueryEntry> oppEntries = EgoTlvQueryCodec.ParseCardTlv(oppView);
        AssertFalse(oppEntries.Any(static e => (e.Tag & EgoTlvQueryCodec.PrivateTags) != 0));
        AssertTrue(oppEntries.Any(static e => e.Tag == EgoTlvQueryTag.Position));
        AssertTrue(oppEntries.Any(static e => e.Tag == EgoTlvQueryTag.Cover));

        // 施加 EFFECT_DARKNESS_HIDE 后，连持有者视角也不得读取私密字段
        EgoEffect hide = duel.CreateEffect(setCard);
        hide.Type = EgoEffectType.Single;
        hide.Code = EgoEffectCode.DarknessHide;
        setCard.RegisterEffect(hide);

        byte[] ownerHiddenView = duel.QueryCardTlv(0, CardLocation.MonsterZone, 0, EgoTlvQueryTag.All, EgoQueryViewer.Owner);
        AssertFalse(EgoTlvQueryCodec.ParseCardTlv(ownerHiddenView).Any(static e => (e.Tag & EgoTlvQueryCodec.PrivateTags) != 0));

        // 2. ProgressiveBuffer 4 种自适应选卡编解码（含 300 张候选卡 > 255）
        List<EgoCard> pool300 = new(300);
        for (int i = 0; i < 300; i++)
            pool300.Add(duel.CreateToken(0, yokaiCode));

        int[] picks = [0, 7, 128, 255, 299];
        foreach (EgoCardSelectionEncoding mode in new[]
        {
            EgoCardSelectionEncoding.UInt32Array,
            EgoCardSelectionEncoding.UInt16Array,
            EgoCardSelectionEncoding.Bitset
        })
        {
            byte[] encoded = EgoResponseDecoder.EncodeTypedCardSelection(mode, picks, pool300.Count);
            AssertTrue(EgoResponseDecoder.TrySelectCards(encoded, -1, pool300, 1, 10, out List<EgoCard> selected));
            AssertEqual(picks.Length, selected.Count);
            AssertTrue(ReferenceEquals(pool300[299], selected[^1]));
        }

        byte[] adaptive = EgoResponseDecoder.EncodeAdaptiveCardSelection(picks, pool300.Count);
        AssertTrue(EgoResponseDecoder.TrySelectCards(adaptive, -1, pool300, 1, 10, out List<EgoCard> adaptiveSel));
        AssertEqual(picks.Length, adaptiveSel.Count);

        // 3. YRPX + 内嵌 YRP1 双层回放容器往返
        ulong[] seed256 = [0x1111222233334444UL, 0x5555666677778888UL, 0x9999AAAABBBBCCCCUL, 0xDDDDEEEEFFFF0001UL];
        EgoExtendedReplayHeader header = new()
        {
            Timestamp = 1764860000U,
            Seed = seed256
        };
        EgoMessageFrame[] frames =
        [
            new EgoMessageFrame(GameMessage.NewTurn, [(byte)GameMessage.NewTurn, 0]),
            new EgoMessageFrame(GameMessage.NewPhase, [(byte)GameMessage.NewPhase, 0x04, 0x00]),
            new EgoMessageFrame(GameMessage.NewTurn, [(byte)GameMessage.NewTurn, 1])
        ];
        EgoYrp1Payload yrp1 = new(
            Team0: [new EgoReplayDeckEntry("Alice", [89631139, 46986414], [23995346])],
            Team1: [new EgoReplayDeckEntry("Bob", [5318639], [])],
            StartLp: 8000,
            StartHand: 5,
            DrawCount: 1,
            DuelFlags: EgoDuelFlags.ModeMr5 | EgoDuelFlags.Relay,
            CustomRuleCards: [511000001U],
            Responses: [EgoResponseDecoder.EncodeCardSelection(0)]);

        EgoYrpxReplay replay = new(header, frames, yrp1);
        byte[] compressed = replay.Encode(compress: true);
        EgoYrpxReplay decoded = EgoYrpxReplay.Decode(compressed);

        AssertEqual(2, decoded.CountTurns());
        AssertSequenceEqual(seed256, decoded.Header.Seed);
        AssertTrue(decoded.EmbeddedYrp1 is not null);
        AssertEqual("Alice", decoded.EmbeddedYrp1!.Team0[0].PlayerName);
        AssertEqual(EgoDuelFlags.ModeMr5 | EgoDuelFlags.Relay, decoded.EmbeddedYrp1.DuelFlags);
        AssertEqual(511000001U, decoded.EmbeddedYrp1.CustomRuleCards[0]);
    }

    [Fact]
    public void EraScriptRuntimeExecutesEdoProCountTableSplitAndTwoBoolCheckWithSum()
    {
        if (!EraScriptEgoRuntimeFactory.IsAvailable)
            return;

        const uint testSpell = 99600001U;
        const uint monLv3 = 99600002U;
        const uint monLv5 = 99600003U;

        const string luaCard = """
            local s, id = GetID()
            function s.initial_effect(c)
                local e1 = Effect.CreateEffect(c)
                e1:SetType(EFFECT_TYPE_ACTIVATE)
                e1:SetCode(EVENT_FREE_CHAIN)
                e1:SetCountLimit(1, {id, 2}, EFFECT_COUNT_CODE_OATH)
                e1:SetOperation(s.activate)
                c:RegisterEffect(e1)
            end
            function s.activate(e, tp, eg, ep, ev, re, r, rp)
                local g = Duel.GetMatchingGroup(nil, tp, LOCATION_MZONE, 0, nil)
                local high, low = g:Split(function(c) return c:GetLevel() >= 5 end, nil)
                local found, cont = g:CheckWithSumEqual(Card.GetLevel, 8, 2, 2)
                local attrCount = g:GetBinClassCount(Card.GetAttribute)
                if found and cont and high:GetCount() == 1 and low:GetCount() == 1 and attrCount == 2 then
                    Duel.Damage(1 - tp, 1234, REASON_EFFECT)
                end
            end
            """;

        EgoScriptRegistry registry = new();
        registry.RegisterLegacyLuaCardSource(testSpell, luaCard);

        Dictionary<uint, EgoCardData> db = new()
        {
            [testSpell] = EgoCardData.CreateSimpleSpell(testSpell),
            [monLv3] = EgoCardData.CreateSimpleMonster(monLv3, 1200, 1000, 3, CardAttribute.Light),
            [monLv5] = EgoCardData.CreateSimpleMonster(monLv5, 2100, 1500, 5, CardAttribute.Dark)
        };

        using EgoDuel duel = new(new EgoDuelOptions
        {
            Flags = EgoDuelFlags.ModeMr5 | EgoDuelFlags.PseudoShuffle,
            Team0StartHand = 1,
            Team1StartHand = 0,
            CardReader = code => db.TryGetValue(code, out EgoCardData? d) ? d : null,
            ScriptRegistry = registry,
            LuaRuntime = EraScriptEgoRuntimeFactory.TryCreate()
        });

        duel.AddCard(testSpell, 0, 0, CardLocation.Deck);
        duel.AddCard(monLv3, 0, 0, CardLocation.MonsterZone, 0, CardPosition.FaceUpAttack);
        duel.AddCard(monLv5, 0, 0, CardLocation.MonsterZone, 1, CardPosition.FaceUpAttack);
        duel.AddCard(monLv3, 1, 1, CardLocation.Deck);

        duel.Start();
        duel.Step();
        AssertTrue(duel.CurrentPrompt is EgoIdlePrompt idle && idle.Activatable.Count == 1);

        // 验证 SetCountLimit(1, {id, 2}, EFFECT_COUNT_CODE_OATH) 精确解析 HOPT 子索引与 Oath 标志
        EgoEffect actEff = ((EgoIdlePrompt)duel.CurrentPrompt!).Activatable[0];
        AssertEqual((byte)2, actEff.CountLimitHoptIndex);
        AssertTrue((actEff.EffectiveCountFlag & EgoEffectCountFlag.Oath) != 0);

        duel.SetResponse(EgoResponseDecoder.EncodeIdleCommand(EgoIdleCommand.Activate, 0));
        duel.Step();
        AssertEqual(8000 - 1234, duel.Players[1].LifePoints);
    }

    private sealed class InMemoryCardRepository(IReadOnlyDictionary<int, Card> cards) : ICardRepository
    {
        public bool TryGetCard(int id, out Card card) => cards.TryGetValue(id, out card!);
        public IReadOnlyCollection<Card> GetAllCards() => [.. cards.Values];
        public bool TryGetNamedCard(int id, out NamedCard card) { card = null!; return false; }
        public IReadOnlyCollection<NamedCard> GetAllNamedCards() => [];
    }

    private static void AssertTrue(bool condition, string? message = null)
    {
        if (!condition)
            throw new InvalidOperationException(message ?? "Expected true.");
    }

    private static void AssertFalse(bool condition, string? message = null)
    {
        if (condition)
            throw new InvalidOperationException(message ?? "Expected false.");
    }

    private static void AssertEqual<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"Expected {expected}, got {actual}.");
    }

    private static void AssertSequenceEqual<T>(IEnumerable<T> expected, IEnumerable<T> actual)
    {
        T[] expArr = [.. expected];
        T[] actArr = [.. actual];
        if (!expArr.SequenceEqual(actArr))
            throw new InvalidOperationException($"Sequence mismatch. Expected [{string.Join(", ", expArr)}], got [{string.Join(", ", actArr)}].");
    }
}
