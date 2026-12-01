using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using WindBot.Game.AI;
using YGOProSharp.Core.Cards;

namespace WindBot.Game;

public static class CardDatabase
{
    private static INamedCardRepository _repository = EmptyNamedCardRepository.Instance;
    private static readonly ConcurrentDictionary<string, INamedCardRepository> _localeRepositories =
        new ConcurrentDictionary<string, INamedCardRepository>(StringComparer.OrdinalIgnoreCase);

    public static INamedCardRepository Repository => _repository;

    public static void Initialize(INamedCardRepository repository)
    {
        _repository = repository ?? EmptyNamedCardRepository.Instance;
    }

    /// <summary>
    /// 为指定语言区域（如 <c>zh-CN</c>、<c>zh-TW</c>、<c>ja-JP</c>、<c>en-US</c>、<c>ko-KR</c>）注册专属本地化卡片库，支持同一进程内不同语种 Bot 并发按各自语言报卡名。
    /// </summary>
    public static void RegisterLocaleRepository(string locale, INamedCardRepository repository)
    {
        string normalized = WindBotLocalization.NormalizeLocale(locale);
        if (string.IsNullOrEmpty(normalized) || repository == null)
            return;

        _localeRepositories[normalized] = repository;
        string primary = WindBotLocalization.GetPrimaryLanguage(normalized);
        if (!string.IsNullOrEmpty(primary))
            _localeRepositories.TryAdd(primary, repository);
    }

    public static void ClearLocaleRepositories()
    {
        _localeRepositories.Clear();
    }

    public static bool TryGetLocaleRepository(string locale, out INamedCardRepository repository)
    {
        IReadOnlyList<string> keys = WindBotLocalization.ExpandLocaleFallbackKeys(locale);
        for (int i = 0; i < keys.Count; i++)
        {
            if (_localeRepositories.TryGetValue(keys[i], out repository) && repository != null)
                return true;
        }

        repository = null;
        return false;
    }

    public static NamedCard Get(int id)
    {
        return _repository.TryGetCard(id, out NamedCard card) ? card : null;
    }

    public static NamedCard Get(int id, string locale)
    {
        if (id <= 0)
            return null;

        if (!string.IsNullOrWhiteSpace(locale) &&
            TryGetLocaleRepository(locale, out INamedCardRepository localizedRepo) &&
            localizedRepo.TryGetCard(id, out NamedCard localizedCard))
        {
            return localizedCard;
        }

        return Get(id);
    }

    public static string GetLocalizedName(int id, string locale, string fallback = null)
    {
        if (id <= 0)
            return fallback ?? WindBotLocalization.GetFacedownMonsterName(locale);

        NamedCard card = Get(id, locale);
        if (card != null && !string.IsNullOrEmpty(card.Name))
            return card.Name;

        return !string.IsNullOrEmpty(fallback) ? fallback : $"#{id}";
    }

    public static IReadOnlyCollection<NamedCard> GetAllCards()
    {
        return _repository.GetAllCards();
    }
}
