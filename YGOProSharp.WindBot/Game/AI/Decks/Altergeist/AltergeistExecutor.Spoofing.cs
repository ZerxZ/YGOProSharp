namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public void Spoofing_select(IList<int> list)
    {
        // 区域和卡片的先后顺序决定代价，卡号列表只限定范围。
        var cost = Duel.CurrentChain.FirstOrDefault(c => c?.Location == CardLocation.SpellZone && c.Controller == 0
                && c.IsFaceup() && c.IsCode(CardId.Manifestation))
            ?? Bot.Hand.FirstOrDefault(c => list.Any(id => c.IsCode(id) && !(id == CardId.Multifaker && Util.GetLastChainCard() == c)))
            ?? Bot.GetSpells().Concat(Bot.GetMonsters()).FirstOrDefault(c => c.IsFaceup() && list.Any(id => c.IsCode(id)));
        AI.SelectCard(cost);
    }

    public bool Spoofing_eff()
    {
        if (Util.ChainContainsCard(CardId.Spoofing)) return false;
        if (Card.IsDisabled()) return false;
        if (!Util.ChainContainPlayer(0) && !Multifaker_ssfromhand && Multifaker_candeckss() && Bot.HasInHand(CardId.Multifaker) && Card.HasPosition(CardPosition.FaceDown))
        {
            AI.SelectYesNo(false);
            return true;
        }

        bool canSummon = Multifaker_can_ss() || Card.IsFacedown();
        if (Card.IsFacedown() && !HasSpoofingCost()) return false;
        bool canFetchMultifaker = !Multifaker_ssfromhand && Multifaker_candeckss() && canSummon;
        if (Duel.Player == 1)
        {
            if (canFetchMultifaker && !Bot.HasInHand(CardId.Multifaker))
            {
                if (Bot.HasInHand(CardId.Silquitous))
                {
                    if (ExchangeSilquitous(CardId.Multifaker, CardId.Kunquery)) return true;
                }
                else
                {
                    PrepareMultifakerSearch();
                    return true;
                }
            }
        }
        else if (canFetchMultifaker)
        {
            // 我方回合保留预选，仍需检查是否要连锁保护场上卡。
            PrepareMultifakerSearch();
        }
        else if (TryFindNormalSummon()) return true;
        return TryProtectSpoofingTarget();
    }

    private bool HasSpoofingCost() => Bot.Hand.Any(isAltergeist)
        || Bot.GetSpells().Concat(Bot.GetMonsters()).Any(c => isAltergeist(c) && c.IsFaceup());

    private bool ExchangeSilquitous(int first, int second)
    {
        var cost = Bot.Hand.FirstOrDefault(c => c.IsCode(CardId.Silquitous));
        if (cost == null) return false;
        AI.SelectCard(cost);
        AI.SelectNextCard(first, second);
        return true;
    }

    private void PrepareMultifakerSearch()
    {
        Spoofing_select([CardId.Silquitous, CardId.Manifestation, CardId.Kunquery,
            CardId.Marionetter, CardId.Multifaker, CardId.Protocol, CardId.Meluseek]);
        AI.SelectNextCard(CardId.Multifaker, CardId.Marionetter, CardId.Meluseek, CardId.Kunquery, CardId.Silquitous);
    }

    private bool TryFindNormalSummon()
    {
        if (summoned) return false;
        var threat = Util.GetProblematicEnemyCard(Util.GetBestBotMonster()?.Attack ?? 0, true);
        var enemyTarget = GetProblematicEnemyCard_Alter(true, false);
        bool preferMeluseek = !Bot.HasInGraveyard(CardId.Meluseek) && Bot.HasInDeck(CardId.Meluseek)
            && !Bot.HasInHand(CardId.Meluseek) && (threat != null || enemyTarget != null);
        if (!preferMeluseek && (Bot.HasInHand(CardId.Marionetter) || !Bot.HasInDeck(CardId.Marionetter))) return false;

        int first = preferMeluseek ? CardId.Meluseek : CardId.Marionetter;
        int second = preferMeluseek ? CardId.Marionetter : CardId.Meluseek;
        if (Bot.HasInHand(CardId.Silquitous)) return ExchangeSilquitous(first, second);
        Spoofing_select([CardId.Silquitous, CardId.Manifestation, CardId.Kunquery,
            CardId.Multifaker, CardId.Protocol, CardId.Meluseek, CardId.Marionetter]);
        AI.SelectNextCard(first, second, CardId.Multifaker, CardId.Kunquery);
        return true;
    }

    private bool TryProtectSpoofingTarget()
    {
        if (Duel.LastChainPlayer == 0) return false;
        var target = Bot.GetSpells().FirstOrDefault(c => c.IsFaceup() && isAltergeist(c)
                && (Util.ChainContainsCard(_CardId.HarpiesFeatherDuster) || Util.IsChainTarget(c)))
            ?? Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && isAltergeist(c)
                && (Util.IsChainTarget(c) || Util.ChainContainsCard(CardId.DarkHole) || (!Protocol_activing() && c.IsDisabled())));
        if (target == null) return false;
        AI.SelectCard(target);
        AI.SelectNextCard(CardId.Marionetter, CardId.Meluseek, CardId.Multifaker, CardId.Kunquery);
        return true;
    }
}
