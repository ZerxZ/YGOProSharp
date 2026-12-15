namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    private bool MagiciansRodeff()
    {
        if (Card.Location != CardLocation.MonsterZone) return TryRecoverRod();
        int target = ChooseRodSearch();
        if (target != 0) AI.SelectCard(target);
        else AI.SelectCard(CardId.LllusionMagic, CardId.EternalSoul, CardId.DarkMagicalCircle, CardId.MagicianNavigation);
        return true;
    }

    private int ChooseRodSearch()
    {
        bool soul = Bot.HasInHandOrInSpellZone(CardId.EternalSoul);
        bool circle = Bot.HasInHandOrInSpellZone(CardId.DarkMagicalCircle);
        bool navigation = Bot.HasInHandOrInSpellZone(CardId.MagicianNavigation);
        if (soul && circle && Bot.GetCardCountInDeck(CardId.DarkMagician) >= 2 && Bot.HasInDeck(CardId.LllusionMagic))
            return CardId.LllusionMagic;
        if (Bot.HasInHand(CardId.ApprenticeLllusionMagician) && !navigation && Bot.HasInDeck(CardId.MagicianNavigation))
            return CardId.MagicianNavigation;
        if (((soul && !Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.DarkMagician))
            || (navigation && !soul && !Bot.HasInHand(CardId.DarkMagician))) && Bot.HasInDeck(CardId.LllusionMagic))
            return CardId.LllusionMagic;
        if (!soul && circle && navigation && Bot.HasInDeck(CardId.EternalSoul)) return CardId.EternalSoul;
        if ((soul || navigation) && !circle && Bot.HasInDeck(CardId.DarkMagicalCircle)) return CardId.DarkMagicalCircle;
        if (!soul && !navigation)
        {
            if (Bot.HasInHand(CardId.DarkMagician) && !Bot.HasInGraveyard(CardId.MagicianNavigation)
                && Bot.HasInDeck(CardId.MagicianNavigation)) return CardId.MagicianNavigation;
            return circle ? CardId.EternalSoul : CardId.DarkMagicalCircle;
        }

        if (!Bot.HasInHand(CardId.MagicianNavigation)) return CardId.MagicianNavigation;
        if (!Bot.HasInHand(CardId.DarkMagicalCircle)) return CardId.DarkMagicalCircle;
        if (!Bot.HasInHand(CardId.EternalSoul)) return CardId.EternalSoul;
        return 0;
    }

    private bool TryRecoverRod()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Bot.HasInMonstersZone(CardId.VentriloauistsClaraAndLucika))
        {
            AI.SelectCard(CardId.VentriloauistsClaraAndLucika);
            return true;
        }

        // 比较解放后我方剩余攻击力，避免回收魔杖后受到致命伤害。
        int enemyAttack = GetTotalATK(Enemy.GetMonsters().Where(c => c.IsAttack()).ToList());
        var weakest = Util.GetWorstBotMonster(true);
        int remainingAttack = weakest == null ? 0
            : GetTotalATK(Bot.GetMonsters().Where(c => c.IsAttack() && c.Id != weakest.Id).ToList());

        if (Bot.HasInHand(CardId.MagiciansRod)) return false;
        if (Bot.HasInMonstersZone(CardId.ApprenticeWitchling) && Bot.GetMonsterCount() == 1 && Bot.HasInSpellZone(CardId.EternalSoul))
            return false;
        if (Bot.LifePoints <= (enemyAttack - remainingAttack) &&
            Bot.GetMonsterCount() > 1) return false;
        if ((Bot.LifePoints - enemyAttack <= 1000) &&
            Bot.GetMonsterCount() == 1) return false;
        AI.SelectCard(CardId.VentriloauistsClaraAndLucika, CardId.SpellbookMagicianOfProphecy, CardId.WindwitchGlassBell, CardId.WindwitchIceBell, CardId.MagiciansRod, CardId.DarkMagician, CardId.MagicianOfLllusion);
        return true;
    }
}
