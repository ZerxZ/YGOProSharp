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

    public static WindBotPlayer Create(params BotSkill[] skills) =>
        new WindBotPlayer(skills).WithSearchPlans(Terraforming, SpiritGates);
}
