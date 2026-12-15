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
