using System.Text;
using Xunit;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Data.Banlists;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Data.Decks;
using YGOProSharp.Data.Scripts;

namespace YGOProSharp.Data.Tests;

public sealed class YdkeBanlistAndScriptProviderTests
{
    [Fact]
    public void YdkeCodec_RoundTripsMainExtraAndSidePasscodes()
    {
        var original = new DeckList(
            "star",
            "Star Trail",
            Main: [91001001u, 91001002u, 91001003u],
            Extra: [91009003u],
            Side: [91009004u, 91009004u]);

        string uri = YdkeCodec.Encode(original);
        Assert.StartsWith("ydke://", uri, StringComparison.Ordinal);

        DeckList parsed = YdkeCodec.Parse(uri, original.Id, original.Name);
        Assert.Equal(original.Main, parsed.Main);
        Assert.Equal(original.Extra, parsed.Extra);
        Assert.Equal(original.Side, parsed.Side);

        Assert.Throws<FormatException>(() => YdkeCodec.Parse("http://invalid"));
        Assert.Throws<FormatException>(() => YdkeCodec.Parse("ydke://onlyone!"));
    }

    [Fact]
    public void LflistParserAndDeckValidator_EnforceAliasLimitsSectionsTokensAndWhitelist()
    {
        var catalog = new CardCatalogSnapshot(
        [
            new CardDefinition { Code = 91001001, Type = 0x21, Name = "Base Monster" },
            new CardDefinition { Code = 91001091, Alias = 91001001, Type = 0x21, Name = "Alt Art / Rule Alias Monster" },
            new CardDefinition { Code = 91002001, Type = 0x2021, Name = "Synchro Extra Monster" }, // TYPE_SYNCHRO
            new CardDefinition { Code = 91003001, Type = 0x4011, Name = "Token" },                 // TYPE_TOKEN
        ]);

        const string lflistText = """
            # Sample lflist
            !2026.12 Test Format
            91001001 2 -- Semi-limited (applies across Alias!)
            91002001 0 -- Forbidden

            !2026.12 Whitelist Event
            $whitelist
            91001001 3
            """;

        IReadOnlyList<BanlistDefinition> lists = LflistParser.Parse(lflistText);
        Assert.Equal(2, lists.Count);

        BanlistDefinition standard = lists[0];
        var illegalDeck = new DeckList(
            "bad",
            "Illegal",
            Main: [91001001u, 91001001u, 91001091u, 91002001u, 91003001u],
            Extra: [],
            Side: []);

        IReadOnlyList<DeckValidationError> errors = standard.ValidateDeck(illegalDeck, catalog, checkStandardSizes: false);
        Assert.Contains(errors, e => e.Code == "banlist_limit_exceeded" && e.CardCode == 91001001u); // 2 base + 1 alias = 3 > 2
        Assert.Contains(errors, e => e.Code == "banlist_limit_exceeded" && e.CardCode == 91002001u); // 1 > 0 forbidden
        Assert.Contains(errors, e => e.Code == "wrong_deck_section" && e.CardCode == 91002001u);     // Synchro in Main
        Assert.Contains(errors, e => e.Code == "token_forbidden" && e.CardCode == 91003001u);        // Token in Deck

        BanlistDefinition whitelist = lists[1];
        Assert.Equal(3, whitelist.GetAllowedCopies(91001001u));
        Assert.Equal(0, whitelist.GetAllowedCopies(99999999u));
    }

    [Fact]
    public void CompositeScriptProvider_PrioritizesMemoryOverridesAndBlocksPathTraversal()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), $"ygoprosharp_scripts_{Guid.NewGuid():N}");
        string subDir = Path.Combine(tempRoot, "scripts");
        Directory.CreateDirectory(subDir);

        try
        {
            File.WriteAllText(Path.Combine(tempRoot, "secret.lua"), "-- outside root");
            File.WriteAllText(Path.Combine(subDir, "c91001001.lua"), "-- disk script");
            File.WriteAllText(Path.Combine(subDir, "c91001002.lua"), "-- disk fallback");

            var provider = new CompositeScriptProvider(
                new Dictionary<string, string> { ["c91001001.lua"] = "-- memory draft override" },
                directoryRoots: [subDir]);

            Assert.Equal("-- memory draft override", Encoding.UTF8.GetString(provider.TryGetScript("script/c91001001.lua")!.Value.Span));
            Assert.Equal("-- disk fallback", Encoding.UTF8.GetString(provider.TryGetScript("c91001002.lua")!.Value.Span));
            Assert.Null(provider.TryGetScript("../secret.lua"));
            Assert.Null(provider.TryGetScript("C:/Windows/win.ini"));
        }
        finally
        {
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
