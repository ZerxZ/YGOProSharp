using WindBot.Game.AI.Decks.Yubel;

namespace WindBot.Game.AI.Decks;

public partial class YubelExecutor
{
    private bool SearchThrone()
    {
        if (Bot.HasInHandOrInSpellZone(CardId.NIGHTMARE_THRONE)) return false;
        AI.SelectCard(CardId.NIGHTMARE_THRONE);
        return true;
    }

    private bool ActNightmareThroneSearch() =>
        ActivateDescription != Util.GetStringId(CardId.NIGHTMARE_THRONE, 1)
        && _throne.TryActivate(Bot, Card.Location);

    // 王座在尤贝尔离场后触发的效果不属于发动时的检索流程。
    private bool FollowUpThrone() => ActivateDescription == Util.GetStringId(CardId.NIGHTMARE_THRONE, 1);

    private bool SummonDarkBeckoningBeast() => Duel.Phase == DuelPhase.Main1
        && !(Bot.HasInMonstersZone(CardId.DARK_BECKONING_BEAST) && Bot.HasInHand(CardId.SAMSARA_D_LOTUS));

    private bool ActDarkBeckoningBeast()
    {
        if (Duel.Phase != DuelPhase.Main1) return false;
        if (Bot.HasInDeck(CardId.SPIRIT_GATES) && !Bot.HasInSpellZone(CardId.SPIRIT_GATES))
            AI.SelectCard(CardId.SPIRIT_GATES);
        else if (Bot.HasInDeck(CardId.CHAOS_SUMMONING_BEAST))
            AI.SelectCard(CardId.CHAOS_SUMMONING_BEAST);
        else
            return false;
        return true;
    }

    private bool SearchWithGates()
    {
        if (Card.Location != CardLocation.Hand) return false;
        int target = SpiritGates.SearchTarget(Bot);
        if (target == 0) return false;
        AI.SelectCard(target);
        return true;
    }

    // 同一张表侧解门有两个起动效果。没有具体描述的旧提示仍按注册顺序判断。
    private bool RecycleWithGates() => ActivateDescription != Util.GetStringId(CardId.SPIRIT_GATES, 0)
        && _gates.TryRecycle(Card, Bot);

    private bool ReviveWithGates() => ActivateDescription != Util.GetStringId(CardId.SPIRIT_GATES, 1)
        && _gates.TryRevive(Card, Bot, _requiemSummoned);

    private bool ActNightmarePainHand() => Card.Location == CardLocation.Hand
        && !Bot.HasInSpellZone(CardId.NIGHTMARE_PAIN, notDisabled: true, faceUp: true);

    private bool ActNightmarePainEffect()
    {
        if (Card.Location != CardLocation.SpellZone || !Bot.HasInDeck(CardId.GRUESOME_GRAVE_SQUIRMER)
            || !Bot.HasInHandOrHasInMonstersZone(CardId.SPIRIT_OF_YUBEL)) return false;

        AI.SelectCard(CardId.SPIRIT_OF_YUBEL);
        AI.SelectNextCard(CardId.GRUESOME_GRAVE_SQUIRMER);
        return true;
    }

    private bool SummonLotus() => !Bot.HasInMonstersZone(CardId.SPIRIT_OF_YUBEL);

    private bool ActivateLotus()
    {
        if (Duel.Player == 1)
            return Bot.HasInMonstersZone(CardId.YUBEL) || Bot.HasInMonstersZone(CardId.SPIRIT_OF_YUBEL);
        if (Card.Location != CardLocation.MonsterZone) return false;
        AI.SelectCard(CardId.SPIRIT_OF_YUBEL);
        return true;
    }

    private bool ReviveLotus()
    {
        if (Card.Location != CardLocation.Grave || !Bot.HasInMonstersZone(CardId.YUBEL)) return false;
        AI.SelectOption(1);
        return true;
    }

    private bool SummonGraveSquirmer()
    {
        if (!CanRespondToLastChain() || _throne.IsActive || Duel.Player == 1 || Card.Location != CardLocation.Hand)
            return false;

        bool destroySpirit = Bot.HasInMonstersZone(CardId.SPIRIT_OF_YUBEL);
        AI.SelectYesNo(destroySpirit);
        if (destroySpirit) AI.SelectCard(CardId.SPIRIT_OF_YUBEL);
        return true;
    }

    private bool ReviveWithGraveSquirmer()
    {
        if (Card.Location != CardLocation.Grave || !Bot.HasInGraveyard(CardId.SPIRIT_OF_YUBEL)) return false;
        AI.SelectCard(CardId.SPIRIT_OF_YUBEL);
        return true;
    }
}
