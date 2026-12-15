namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool Luminasummon()
    {
        if (Bot.Deck.Count >= 20) return true;
        IList<ClientCard> extra = Bot.GetMonstersInExtraZone();
        if (extra != null)
            foreach (ClientCard monster in extra)
                if (!monster.HasType(CardType.Link))
                    return false;
        if (Bot.LifePoints <= 3000) return true;
        if (Bot.HasInGraveyard(CardId.Raiden)) return true;
        return false;
    }

    private bool Luminaeff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Bot.HasInGraveyard(CardId.Raiden))
        {
            AI.SelectCard(Useless_List());
            AI.SelectNextCard(CardId.Raiden);
            return true;
        }
        return false;
    }

    private bool ChargeOfTheLightBrigadeEffect()
    {
        if (Bot.HasInGraveyard(CardId.Raiden) || Bot.HasInHand(CardId.Raiden))
            AI.SelectCard(CardId.Lumina);
        else
            AI.SelectCard(CardId.Raiden);
        return true;
    }

    //other extra
    private bool Michaelsp()
    {
        IList<int> targets = new[] {
               CardId.Raiden,
               CardId.Lumina
            };
        if (!Bot.HasInMonstersZone(targets))
            return false;
        AI.SelectCard(targets);
        return true;
    }

    private bool Michaeleff()
    {
        if (Card.Location == CardLocation.Grave)
            return true;
        if (Bot.LifePoints <= 1000) return false;
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        ClientCard select = Util.GetBestEnemyCard();
        if (select == null) return false;
        if (select != null)
        {
            AI.SelectCard(select);
            return true;
        }
        return false;
    }

    private bool MinervaTheExaltedEffect()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Bot.Deck.Count <= 10) return false;
            return true;
        }
        else
        {
            IList<ClientCard> targets = new List<ClientCard>();

            ClientCard target1 = Util.GetBestEnemyMonster();
            if (target1 != null)
                targets.Add(target1);
            ClientCard target2 = Util.GetBestEnemySpell();
            if (target2 != null)
                targets.Add(target2);

            foreach (ClientCard target in Enemy.GetMonsters())
            {
                if (targets.Count >= 3)
                    break;
                if (!targets.Contains(target))
                    targets.Add(target);
            }
            foreach (ClientCard target in Enemy.GetSpells())
            {
                if (targets.Count >= 3)
                    break;
                if (!targets.Contains(target))
                    targets.Add(target);
            }
            if (targets.Count == 0)
                return false;

            AI.SelectCard(0);
            AI.SelectNextCard(targets);
            return true;
        }
    }
}
