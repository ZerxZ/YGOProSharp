using YGOProSharp.Core.Cards;

namespace WindBot.Game;

/// <summary>旧卡组的兼容入口。实例调用在所属客户端的同步作用域内查询。</summary>
public static class CardDatabase
{
    private static BotCardCatalog Cards => BotRuntime.Current.Cards;
    public static INamedCardRepository Repository => Cards.Repository;
    public static void Initialize(INamedCardRepository repository) => Cards.Initialize(repository);
    public static void RegisterLocaleRepository(string locale, INamedCardRepository repository) =>
        Cards.RegisterLocaleRepository(locale, repository);
    public static void ClearLocaleRepositories() => Cards.ClearLocaleRepositories();
    public static bool TryGetLocaleRepository(string locale, out INamedCardRepository repository) =>
        Cards.TryGetLocaleRepository(locale, out repository);
    public static NamedCard Get(int id) => Cards.Get(id);
    public static NamedCard Get(int id, string locale) => Cards.Get(id, locale);
    public static string GetLocalizedName(int id, string locale, string fallback = null) =>
        Cards.GetLocalizedName(id, locale, fallback);
    public static IReadOnlyCollection<NamedCard> GetAllCards() => Cards.GetAllCards();
}
