using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Core.Cards;

namespace YGOProSharp.SinglePlayer;

/// <summary>借用宿主已初始化的 Classic 决斗工厂和卡库。宿主负责在对局结束后释放资源。</summary>
public sealed record LocalDuelResources(IDuelFactory DuelFactory, ICardRepository Cards, WindBotRuntimeOptions BotOptions)
{
    public LocalDuelResources(IDuelFactory factory, ICardRepository cards, INamedCardRepository namedCards)
        : this(factory, cards, new WindBotRuntimeOptions { CardRepository = namedCards }) { }
}
