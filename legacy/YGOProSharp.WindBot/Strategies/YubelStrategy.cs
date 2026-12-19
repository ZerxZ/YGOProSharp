using YGOProSharp.Abstractions.Ocg.Enums;
using CardId = WindBot.Game.AI.Decks.YubelExecutor.CardId;

namespace WindBot;

/// <summary>可按需添加到 AI_Yubel，其他展开与选择仍由原执行器负责。</summary>
public static class YubelStrategy
{
    public static BotSearchPlan Terraforming { get; } =
        new(CardId.TERRAFORMING, 4000, CardId.NIGHTMARE_THRONE);

    public static BotSearchPlan SpiritGates { get; } =
        new(CardId.SPIRIT_GATES, 3500, CardId.DARK_BECKONING_BEAST, CardId.CHAOS_SUMMONING_BEAST)
        {
            CanStart = board => !board.SpellsAndTraps.Contains(CardId.SPIRIT_GATES)
        };

    /// <summary>暗黑之招来神通召后优先检索解门，其次混沌之召唤神。按本地卡片脚本传入效果描述。</summary>
    public static BotSummonPlan DarkBeckoningBeast(int description, bool acceptGenericPrompt = false) =>
        new(CardId.DARK_BECKONING_BEAST, 3300,
            new BotEffectPlan(CardId.DARK_BECKONING_BEAST, CardLocation.MonsterZone, description, 3300,
                BotEffectStep.Search(CardId.SPIRIT_GATES, CardId.CHAOS_SUMMONING_BEAST)))
        {
            AcceptGenericPrompt = acceptGenericPrompt,
            CanStart = board => board.Phase == DuelPhase.Main1
                && !board.Monsters.Any(m => m.Code == CardId.DARK_BECKONING_BEAST)
        };

    /// <summary>仅为场上解门的苏生效果启用。由宿主传入所用脚本的效果描述，避免误选回收魔法的效果。</summary>
    public static BotEffectPlan SpiritGatesRevival(int description) =>
        new(CardId.SPIRIT_GATES, CardLocation.SpellZone, description, 3200,
            BotEffectStep.Discard(CardId.SPIRIT_OF_YUBEL, CardId.FIENDSMITHS_PARADISE,
                CardId.CHAOS_SUMMONING_BEAST, CardId.YUBEL_TERROR_INCARNATE),
            BotEffectStep.Revive(CardId.SPIRIT_OF_YUBEL, CardId.DARK_BECKONING_BEAST,
                CardId.CHAOS_SUMMONING_BEAST, CardId.YUBEL));

    public static WindBotPlayer Create(params BotSkill[] skills) =>
        new WindBotPlayer(skills).WithSearchPlans(Terraforming, SpiritGates);
}
