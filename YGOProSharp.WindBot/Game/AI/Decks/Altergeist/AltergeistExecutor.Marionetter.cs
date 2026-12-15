namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool Marionetter_eff()
    {
        if (ActivateDescription == -1)
        {
            if (!Bot.HasInHandOrInSpellZone(CardId.Protocol) && Bot.HasInDeck(CardId.Protocol))
                AI.SelectCard(CardId.Protocol, CardId.Manifestation);
            else
                AI.SelectCard(CardId.Manifestation, CardId.Protocol);
            AI.SelectPlace(SelectSetPlace());
            return true;
        }

        if (Card.IsDisabled() && !Protocol_activing()) return false;
        var (target, keepMarionetter) = ChooseMarionetterRevival();
        if (target == 0 || !SelectMarionetterCost(keepMarionetter)) return false;
        AI.SelectNextCard(target);
        if (target == CardId.Meluseek && Util.IsTurn1OrMain2()) AI.SelectPosition(CardPosition.FaceUpDefence);
        Marionetter_reborn = true;
        return true;
    }

    private (int Target, bool KeepMarionetter) ChooseMarionetterRevival()
    {
        if (!Util.IsTurn1OrMain2())
        {
            var threat = Util.GetProblematicEnemyCard(Util.GetBestBotMonster().Attack, true);
            var target = GetProblematicEnemyCard_Alter(true, false);
            if (Bot.HasInGraveyard(CardId.Meluseek) && (threat != null || target != null
                || (Enemy.GetMonsterCount() <= 1 && Enemy.GetFieldCount() > 0)))
                return (CardId.Meluseek, false);
            if (Bot.HasInGraveyard(CardId.Hexstia) && Util.GetProblematicEnemySpell() == null
                && Util.GetOneEnemyBetterThanValue(3100, true) == null
                && Bot.GetSpells().Concat(Bot.GetMonsters()).Any(c => c != Card && c.IsFaceup() && isAltergeist(c)))
                return (CardId.Hexstia, Util.GetOneEnemyBetterThanMyBest(true) != null);
            return default;
        }

        bool multifaker = Multifaker_candeckss() && Bot.HasInGraveyard(CardId.Multifaker);
        if (!Meluseek_searched && !Bot.HasInMonstersZone(CardId.Meluseek) && Bot.HasInGraveyard(CardId.Meluseek))
            return (multifaker && Bot.HasInDeck(CardId.Meluseek) ? CardId.Multifaker : CardId.Meluseek, false);
        if (multifaker && has_altergeist_left()) return (CardId.Multifaker, false);
        if (Bot.HasInGraveyard(CardId.Hexstia)) return (CardId.Hexstia, Bot.GetMonsterCount() <= 1 && !Bot.HasInHand(CardId.Multifaker));
        if (Bot.HasInGraveyard(CardId.Silquitous)
            && (Bot.Hand.Any(c => isAltergeist(c) && (c.IsTrap() || (!summoned && c.IsMonster())))
                || Bot.GetSpells().Any(isAltergeist) || Bot.GetMonsters().Any(c => c != Card && isAltergeist(c))))
            return (CardId.Silquitous, false);
        return default;
    }

    private bool SelectMarionetterCost(bool keepMarionetter)
    {
        // 有已翻开的协议且还有另一张时，优先把协议送墓。
        var protocols = Bot.GetSpells().Where(c => c.IsCode(CardId.Protocol)).ToList();
        if (protocols.Any(c => c.IsFaceup()) && (protocols.Count > 1 || Bot.HasInHand(CardId.Protocol)))
        {
            AI.SelectCard(CardId.Protocol);
            return true;
        }

        var monsters = Bot.GetMonsters();
        monsters.Sort(CardContainer.CompareCardAttack);
        var cost = monsters.FirstOrDefault(c => isAltergeist(c) && (!keepMarionetter || c != Card));
        if (cost == null) return false;
        AI.SelectCard(cost);
        return true;
    }
}
