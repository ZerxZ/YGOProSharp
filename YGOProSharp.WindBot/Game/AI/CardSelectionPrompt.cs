namespace WindBot.Game.AI;

/// <summary>保留本次选卡的原始候选顺序和数量限制，供卡组的多步选卡规则使用。</summary>
internal readonly record struct CardSelectionPrompt(
    IList<ClientCard> Cards, int Min, int Max, int Hint, bool Cancelable)
{
    public bool AllFromOurHand => Cards is { Count: > 0 }
        && Cards.All(c => c != null && c.Controller == 0 && c.Location == CardLocation.Hand);
}
