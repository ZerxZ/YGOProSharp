using Id = WindBot.Game.AI.DefaultExecutor._CardId;

namespace WindBot.Game.AI;

/// <summary>按本次询问判断效果用途。同一张卡的代价、取对象和结算可以是不同用途。</summary>
internal static class EffectIntent
{
    internal static FieldTargets Targets(GameAI ai, int hint, IList<ClientCard> cards)
    {
        if (hint == HintMsg.Destroy)
            return new(cards);

        // 不能把弃牌、从额外卡组送墓或取除素材等无提示询问当成后续的场上目标。
        if (cards.Any(c => !c.IsOnField()) || hint == 0 && ai.Selections.MaterialsFor(hint) != null)
            return default;

        var link = ai.Duel.GetCurrentSolvingChainInfo();
        if (link != null && (link.ActivatePlayer != 0 || ai.Duel.IsCurrentSolvingChainNegated()))
            return default;
        int code = link?.ActivateId ?? ai.PendingEffectCode;
        bool generic = hint is 0 or HintMsg.Select or HintMsg.Target or HintMsg.Faceup or HintMsg.Facedown;
        if ((generic || hint == HintMsg.Disable) && ChainInterruptions.TargetsMonster(code)
            || ai.IsTag && hint == HintMsg.Disable)
            return new(cards, ai.Duel);

        // 回手、除外、回卡组也可能是回收和代价。仅在卡片与提示都吻合时按解场处理。
        bool removal = code switch
        {
            Id.MysticalSpaceTyphoon or Id.TwinTwisters or Id.GalaxyCyclone
                or Id.RaigekiBreak or Id.RingOfDestruction or Id.DogmatikaPunishment => generic,
            Id.CosmicCyclone or Id.PaleozoicDinomischus => generic || hint == HintMsg.Remove,
            Id.CompulsoryEvacuationDevice => generic || hint == HintMsg.ReturnToHand,
            Id.KnightmareUnicorn => generic || hint == HintMsg.ToDeck,
            Id.CastelTheSkyblasterMusketeer => generic || hint is HintMsg.ToDeck or HintMsg.PosChange,
            Id.BookOfMoon => ai.IsTag && generic,
            _ => false
        };
        return removal ? new(cards) : default;
    }
}
