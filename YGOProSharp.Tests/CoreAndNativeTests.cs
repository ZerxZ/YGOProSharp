namespace YGOProSharp.Tests;

public sealed class CoreAndNativeTests
{
    [Fact]
    public void NativeDuelRejectsTooSmallQueryDestinationBuffers()
    {
        byte[] source = [1, 2, 3, 4];
        byte[] destination = new byte[3];

        AssertThrows<ArgumentException>(() => NativeDuelSession.CopyQueryResult(source, source.Length, destination, "test_query"));
    }

    [Fact]
    public void DeckCheckUsesRepositoryAliasesAndBanlist()
    {
        Deck deck = new(TestRepository(
            TestCard(10, alias: 20),
            TestCard(11, alias: 20)));
        Banlist banlist = new();
        banlist.Add(20, 1);

        deck.AddMain(10);
        deck.AddMain(11);

        AssertEqual(20, deck.Check(banlist, ocg: true, tcg: true, new DeckRules(MainDeckMinSize: 1)));
    }

    [Fact]
    public void SqliteCardDatabaseManagerMapsCdbFields()
    {
        string temporaryDirectory = Path.Combine(Path.GetTempPath(), "YGOProSharpCdbTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporaryDirectory);
        string firstDatabase = Path.Combine(temporaryDirectory, "cards1.cdb");
        string secondDatabase = Path.Combine(temporaryDirectory, "cards2.cdb");

        try
        {
            CreateTestCdb(firstDatabase, [
                TestCdbRow(1, (int)CardType.Monster | (int)CardType.Link, levelInfo: 4, defense: (int)CardLinkMarker.Bottom, name: "Link"),
                TestCdbRow(2, (int)CardType.Monster | (int)CardType.Pendulum, levelInfo: 4 | (8 << 16) | (1 << 24), defense: 2000, name: "Pendulum")
            ]);
            CreateTestCdb(secondDatabase, [
                TestCdbRow(3, (int)CardType.Monster, levelInfo: 7, defense: 2500, name: "Second")
            ]);

            SqliteCardDatabaseManager manager = new();
            ICardRepository cards = manager.LoadCards(firstDatabase);
            INamedCardRepository namedCards = manager.LoadNamedCards([firstDatabase, secondDatabase]);

            AssertTrue(cards.TryGetCard(1, out Card linkCard));
            AssertEqual(0, linkCard.Defense);
            AssertEqual((int)CardLinkMarker.Bottom, linkCard.LinkMarker);

            AssertTrue(cards.TryGetCard(2, out Card pendulumCard));
            AssertEqual(4, pendulumCard.Level);
            AssertEqual(1, pendulumCard.LScale);
            AssertEqual(8, pendulumCard.RScale);

            AssertTrue(namedCards.TryGetCard(1, out NamedCard firstNamedCard));
            AssertTrue(namedCards.TryGetCard(3, out NamedCard secondNamedCard));
            AssertEqual("Link", firstNamedCard.Name);
            AssertEqual("Second", secondNamedCard.Name);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(temporaryDirectory, recursive: true);
        }
    }

    [Fact]
    public void CoreYdkPresetPoolAndRandomDeckGeneratorEnforceRulesAndMirrorSymmetry()
    {
        List<Card> poolCards = new();
        // 15 种下级怪兽
        for (int i = 1; i <= 15; i++)
            poolCards.Add(TestCard(1000 + i, (int)CardType.Monster | (i <= 3 ? (int)CardType.Tuner : (int)CardType.Effect), level: 4, attack: 1800, defense: 1000));
        // 5 种上级怪兽
        for (int i = 1; i <= 5; i++)
            poolCards.Add(TestCard(2000 + i, (int)CardType.Monster | (int)CardType.Effect, level: 7, attack: 2600, defense: 2000));
        // 8 种魔法 + 6 种陷阱
        for (int i = 1; i <= 8; i++)
            poolCards.Add(TestCard(3000 + i, (int)CardType.Spell));
        for (int i = 1; i <= 6; i++)
            poolCards.Add(TestCard(4000 + i, (int)CardType.Trap));
        // 额外卡组（融合/同调/超量/连接）
        for (int i = 1; i <= 3; i++)
            poolCards.Add(TestCard(5000 + i, (int)CardType.Monster | (int)CardType.Fusion, level: 8));
        for (int i = 1; i <= 3; i++)
            poolCards.Add(TestCard(5100 + i, (int)CardType.Monster | (int)CardType.Synchro, level: 8));
        for (int i = 1; i <= 3; i++)
            poolCards.Add(TestCard(5200 + i, (int)CardType.Monster | (int)CardType.Xyz, level: 4));
        for (int i = 1; i <= 3; i++)
            poolCards.Add(TestCard(5300 + i, (int)CardType.Monster | (int)CardType.Link, level: 2));

        // 边界特殊卡：衍生物（必须排除）、禁卡（7001）、限一异画同名卡（7002 与 alias=7002 的 7003）、DIY 卡（ot=4）
        poolCards.Add(TestCard(7000, (int)CardType.Monster | (int)CardType.Token));
        poolCards.Add(TestCard(7001, (int)CardType.Spell));
        poolCards.Add(TestCard(7002, (int)CardType.Spell));
        poolCards.Add(TestCard(7003, (int)CardType.Spell, alias: 7002));
        for (int i = 1; i <= 5; i++)
            poolCards.Add(new Card(99000 + i, ot: 4, alias: 0, setcode: 0, type: (int)CardType.Monster | (int)CardType.Effect, level: 4, lScale: 0, rScale: 0, race: 1, attribute: 1, attack: 2100, defense: 1500));

        InMemoryCardRepository repo = new(poolCards);
        Banlist ban = new("ChaosBan");
        ban.Add(7001, 0); // 禁止
        ban.Add(7002, 1); // 限制（含异画 7003 合计最多 1 张）

        // 1. YdkSerializer 往返解析与序列化
        string sampleYdk = "#created by test\n#main\n1001\n3001\n#extra\n5001\n!side\n4001\n";
        YdkDeckData parsedYdk = YdkSerializer.Parse(sampleYdk, "Sample", ["meta"]);
        AssertEqual("Sample", parsedYdk.Name);
        AssertCollectionEqual(new[] { 1001, 3001 }, parsedYdk.Main);
        AssertCollectionEqual(new[] { 5001 }, parsedYdk.Extra);
        AssertCollectionEqual(new[] { 4001 }, parsedYdk.Side);
        Deck convertedDeck = YdkSerializer.ToDeck(parsedYdk, repo);
        YdkDeckData reparsed = YdkSerializer.Parse(YdkSerializer.Serialize(convertedDeck), "Sample2");
        AssertCollectionEqual(new[] { 1001, 3001 }, reparsed.Main);
        AssertCollectionEqual(new[] { 5001 }, reparsed.Extra);
        AssertCollectionEqual(new[] { 4001 }, reparsed.Side);

        // 2. ChaosDraft 40+15 配比、禁限表、异画同名上限、衍生物与 DIY 区域过滤
        PresetDeckPool presetPool = new();
        RandomDeckGenerator generator = new(repo, presetPool);
        GeneratedRandomDeck chaos = generator.GenerateSingle(
            RandomDeckMode.ChaosDraft,
            ban,
            ocg: true,
            tcg: true,
            allowCustom: false,
            DeckRules.Default,
            random: new Random(42));

        AssertEqual(40, chaos.Deck.Main.Count);
        AssertEqual(15, chaos.Deck.Extra.Count);
        AssertFalse(chaos.Deck.Main.Contains(7000)); // 无 Token
        AssertFalse(chaos.Deck.Main.Contains(7001)); // 无禁卡
        AssertTrue(chaos.Deck.Main.Count(id => id == 7002 || id == 7003) <= 1); // 异画同名受限一约束
        AssertFalse(chaos.Deck.Main.Any(id => id >= 99000)); // allowCustom=false 时不混入 DIY 卡
        AssertEqual(0, chaos.Deck.Check(ban, ocg: true, tcg: true, allowCustom: false, DeckRules.Default));
        AssertTrue(chaos.Deck.Main.Any(id => id is > 1000 and < 2000)); // 含下级怪
        AssertTrue(chaos.Deck.Main.Any(id => id is > 3000 and < 4000)); // 含魔法
        AssertTrue(chaos.Deck.Main.Any(id => id is > 4000 and < 5000)); // 含陷阱

        // 3. DiyChaos 优先抽取 ot=4 DIY 卡片
        GeneratedRandomDeck diyChaos = generator.GenerateSingle(
            RandomDeckMode.DiyChaos,
            ban,
            ocg: true,
            tcg: true,
            allowCustom: false,
            DeckRules.Default,
            random: new Random(7));
        AssertTrue(diyChaos.Deck.Main.Count(id => id >= 99000) >= 10);

        // 4. 预设池与 1v1 / 2v2 MirrorRandom 对称镜像分配
        YdkDeckData presetA = new("DeckAlpha", Enumerable.Range(1, 15).SelectMany(i => new[] { 1000 + i, 1000 + i }).Concat(Enumerable.Repeat(3001, 3)).Concat(Enumerable.Repeat(3002, 3)).Concat(Enumerable.Repeat(4001, 4)).ToArray(), [5001, 5101, 5201, 5301], [], ["meta"]);
        YdkDeckData presetB = new("DeckBeta", Enumerable.Range(1, 15).SelectMany(i => new[] { 1000 + i, 1000 + i }).Concat(Enumerable.Repeat(3003, 3)).Concat(Enumerable.Repeat(3004, 3)).Concat(Enumerable.Repeat(4002, 4)).ToArray(), [5002, 5102, 5202, 5302], [], ["fun"]);
        presetPool.AddOrUpdate(new PresetDeckEntry("meta/DeckAlpha", "DeckAlpha", null, presetA, HasDiyCards: false));
        presetPool.AddOrUpdate(new PresetDeckEntry("fun/DeckBeta", "DeckBeta", null, presetB, HasDiyCards: false));

        IReadOnlyList<GeneratedRandomDeck> mirror1v1 = generator.AllocateDecksForDuel(
            2, RandomDeckMode.MirrorRandom, ban, ocg: true, tcg: true, allowCustom: false, DeckRules.Default, random: new Random(100));
        AssertEqual(2, mirror1v1.Count);
        AssertTrue(mirror1v1[0].Deck.Check(mirror1v1[1].Deck));

        IReadOnlyList<GeneratedRandomDeck> mirror2v2 = generator.AllocateDecksForDuel(
            4, RandomDeckMode.MirrorRandom, ban, ocg: true, tcg: true, allowCustom: false, DeckRules.Default, random: new Random(100));
        AssertEqual(4, mirror2v2.Count);
        AssertTrue(mirror2v2[0].Deck.Check(mirror2v2[2].Deck)); // A队#0 与 B队#2 同构筑
        AssertTrue(mirror2v2[1].Deck.Check(mirror2v2[3].Deck)); // A队#1 与 B队#3 同构筑
        AssertFalse(mirror2v2[0].Deck.Check(mirror2v2[1].Deck)); // 同队搭档拿到两套不同卡组
    }

    [Fact]
    public void DeckStaticProfileYdkeOmegaCodecsDeckValidationAndSelectSumSolverWork()
    {
        const int baseBlueEyes = 89631139;
        const int altArtBlueEyes = 89631140;
        const int ruleTreatedAsBlueEyes = 38517737;
        const int skillId = 300101001;
        const int legendMonster1 = 160001001;
        const int legendMonster2 = 160001002;
        const int rushRitualId = 160002001;

        Dictionary<int, Card> cards = new()
        {
            [baseBlueEyes] = new Card(baseBlueEyes, (int)CardScope.OcgTcg, 0, 0x00DD, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)CardRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [altArtBlueEyes] = new Card(altArtBlueEyes, (int)CardScope.OcgTcg, baseBlueEyes, 0x00DD, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)CardRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [ruleTreatedAsBlueEyes] = new Card(ruleTreatedAsBlueEyes, (int)CardScope.OcgTcg, baseBlueEyes, 0x00DD, (int)(CardType.Monster | CardType.Effect), 8, 0, 0, (int)CardRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [skillId] = new Card(skillId, (int)(CardScope.OcgTcg | CardScope.Speed), 0, 0, DeckValidator.CardTypeSkill, 0, 0, 0, 0, 0, 0, 0),
            [legendMonster1] = new Card(legendMonster1, (int)(CardScope.Ocg | CardScope.Rush | CardScope.Legend), 0, 0, (int)(CardType.Monster | CardType.Normal), 8, 0, 0, (int)CardRace.Dragon, (int)CardAttribute.Light, 3000, 2500),
            [legendMonster2] = new Card(legendMonster2, (int)(CardScope.Ocg | CardScope.Rush | CardScope.Legend), 0, 0, (int)(CardType.Monster | CardType.Normal), 7, 0, 0, 0x02, (int)CardAttribute.Dark, 2500, 2100),
            [rushRitualId] = new Card(rushRitualId, (int)(CardScope.Ocg | CardScope.Rush), 0, 0, (int)(CardType.Monster | CardType.Ritual), 8, 0, 0, (int)CardRace.Warrior, (int)CardAttribute.Light, 3000, 2500),
            [23995346] = new Card(23995346, 3, 0, 0x00DD, (int)(CardType.Monster | CardType.Fusion), 12, 0, 0, (int)CardRace.Dragon, (int)CardAttribute.Light, 4500, 3800),
            [5318639] = new Card(5318639, 3, 0, 0, (int)(CardType.Spell | CardType.QuickPlay), 0, 0, 0, 0, 0, 0, 0)
        };
        for (int i = 0; i < 38; i++)
            cards[1000 + i] = new Card(1000 + i, (int)CardScope.OcgTcg, 0, 0, (int)(CardType.Monster | CardType.Normal), 4, 0, 0, 1, 1, 1000, 1000);
        InMemoryCardRepository repo = new(cards.Values);

        // 1. 顺序无关卡组规范 Hash + ydke:// + Omega 编解码 + 先行卡密链式迁移
        YdkDeckData original = new("BlueEyes", [baseBlueEyes, 1000, 1001], [23995346], [5318639], []);
        YdkDeckData reversed = new("Shuffled", [1001, 1000, baseBlueEyes], [23995346], [5318639], []);
        AssertEqual(DeckStaticProfileBuilder.ComputeCanonicalDeckHash(original), DeckStaticProfileBuilder.ComputeCanonicalDeckHash(reversed));

        string ydke = DeckCodecs.EncodeYdke(original);
        AssertTrue(DeckCodecs.TryDecodeYdke(ydke, out YdkDeckData? decYdke, out _));
        AssertCollectionEqual(original.Main, decYdke!.Main);
        AssertFalse(DeckCodecs.TryDecodeYdke("ydke://AA==!!", out _, out _));

        string omega = DeckCodecs.EncodeOmega(original);
        AssertTrue(DeckCodecs.TryDecodeOmega(omega, repo, out YdkDeckData? decOmega, out _));
        AssertCollectionEqual(original.Extra, decOmega!.Extra);

        CardIdMigrationMap migrations = CardIdMigrationMap.FromJson("[[10000001, 89631139], [10000002, 10000001], [9991, 9992], [9992, 9991]]");
        AssertEqual(baseBlueEyes, migrations.Resolve(10000002));

        // 2. $whitelist 真异画继承、Rush Legend 上限与换副卡组校验
        Banlist whitelist = new("WhitelistTest");
        whitelist.EnableWhitelistMode();
        whitelist.Add(baseBlueEyes, 3);
        AssertEqual(3, whitelist.GetQuantity(altArtBlueEyes, baseBlueEyes));
        AssertEqual(0, whitelist.GetQuantity(ruleTreatedAsBlueEyes, baseBlueEyes));

        DeckValidationResult rushFail = DeckValidator.Validate(
            new YdkDeckData("RushBad", [legendMonster1, legendMonster2, .. Enumerable.Range(1000, 38)], [rushRitualId], [], []),
            repo,
            options: new DeckValidationOptions { Sizes = DeckSizeLimits.Rush, AllowedScope = DeckAllowedScope.Any, ExtraDeckRituals = true, EnforceRushLegends = true });
        AssertFalse(rushFail.IsValid);
        AssertTrue(rushFail.Errors.Any(static e => e.Kind == DeckErrorKind.TooManyLegends));

        YdkDeckData origDeck = new("Orig", [.. Enumerable.Range(1000, 20)], [], [baseBlueEyes], []);
        YdkDeckData illegalSided = new("Cheat", [baseBlueEyes, .. Enumerable.Range(1001, 19)], [], [altArtBlueEyes], []);
        AssertEqual((int)DeckErrorKind.SideMismatch, (int)DeckValidator.ValidateSideChange(origDeck, illegalSided, repo, new DeckValidationOptions { Sizes = DeckSizeLimits.Speed }).FirstError!.Kind);

        // 3. 64 位 RPN 宣言卡虚拟机与 SelectSumSolver 双值精确剪枝
        ulong[] rpn = [0x00DDUL, (ulong)CardDeclareOpcode.IsSetCard, (ulong)CardRace.Dragon, (ulong)CardDeclareOpcode.IsRace, (ulong)CardDeclareOpcode.And];
        AssertTrue(CardDeclarableEvaluator.IsCardDeclarable(cards[baseBlueEyes], rpn));
        AssertFalse(CardDeclarableEvaluator.IsCardDeclarable(cards[altArtBlueEyes], rpn));
        AssertFalse(CardDeclarableEvaluator.IsCardDeclarable(cards[baseBlueEyes], [10UL, 0UL, (ulong)CardDeclareOpcode.Div]));

        SelectSumAnalysis exact = SelectSumSolver.Analyze(
            targetSum: 8, minCount: 1, maxCount: 3, SelectSumMode.Exact,
            mustSelect: [new(1, 2)], selected: [],
            remaining: [SelectSumCandidate.FromPackedOpParam(2, 3U | (6U << 16)), new(3, 5), new(4, 7)]);
        AssertCollectionEqual(new[] { 2 }, exact.SelectableCandidateIds);
    }
}
