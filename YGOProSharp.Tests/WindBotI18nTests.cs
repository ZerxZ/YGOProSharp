using WindBot;
using WindBot.Game;
using WindBot.Game.AI;
using YGOProSharp.Core.Cards;

namespace YGOProSharp.Tests;

public sealed class WindBotI18nTests
{
    [Fact]
    public void MultiLocaleBotsResolveIndependentCardNamesDialogsAndHintsConcurrently()
    {
        INamedCardRepository defaultEn = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "Blue-Eyes White Dragon", "Legendary dragon.")]);
        INamedCardRepository zhCn = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "青眼白龙", "传说之龙。")]);
        INamedCardRepository zhTw = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "青眼白龍", "傳說之龍。")]);
        INamedCardRepository jaJp = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "青眼の白龍", "伝説のドラゴン。")]);
        INamedCardRepository koKr = new InMemoryNamedCardRepository(
            [new NamedCard(89631139, 3, 0, 0xdd, 0x11, 8, 0, 0, 1, 1, 3000, 2500, 0, "푸른 눈의 백룡", "전설의 드래곤.")]);

        CardDatabase.ClearLocaleRepositories();
        CardDatabase.Initialize(defaultEn);
        CardDatabase.RegisterLocaleRepository("zh-CN", zhCn);
        CardDatabase.RegisterLocaleRepository("zh-TW", zhTw);
        CardDatabase.RegisterLocaleRepository("ja-JP", jaJp);
        CardDatabase.RegisterLocaleRepository("ko-KR", koKr);

        try
        {
            (string InputLocale, string ExpectedCanonical, string ExpectedCardName, string ExpectedFacedown)[] cases =
            [
                ("chs", "zh-CN", "青眼白龙", "怪兽"),
                ("zh_TW", "zh-TW", "青眼白龍", "裏側表示怪獸"),
                ("jp", "ja-JP", "青眼の白龍", "裏側表示モンスター"),
                ("kr", "ko-KR", "푸른 눈의 백룡", "뒷면 표시 몬스터"),
                ("en", "en-US", "Blue-Eyes White Dragon", "face-down monster")
            ];

            foreach (var item in cases)
            {
                GameClient client = new(new WindBotInfo
                {
                    Name = $"Bot_{item.ExpectedCanonical}",
                    Dialog = "default",
                    Locale = item.InputLocale,
                    Chat = true
                }, defaultEn);

                Duel duel = new();
                using Dialogs dialogs = new(client, duel);

                AssertEqual(item.ExpectedCanonical, dialogs.Locale);
                AssertEqual(item.ExpectedCardName, client.ResolveCardName(89631139));
                AssertTrue(dialogs.GetLines("newturn").Count > 0);
                AssertTrue(dialogs.GetLines("summon").Count > 0);
                AssertEqual(item.ExpectedFacedown, dialogs.FacedownMonsterName);

                LuaI18nHelper luaHelper = new(client);
                AssertEqual(item.ExpectedCanonical, luaHelper.Locale);
                AssertEqual(item.ExpectedCardName, luaHelper.CardName(89631139));
                AssertTrue(!string.IsNullOrWhiteSpace(luaHelper.Phase((int)DuelPhase.Main1)));
                AssertTrue(!string.IsNullOrWhiteSpace(luaHelper.Hint(HintMsg.Destroy)));
            }
        }
        finally
        {
            CardDatabase.ClearLocaleRepositories();
        }
    }
}
