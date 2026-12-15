namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    int Ultimate_ss = 0;
    int Enemy_atk = 0;
    bool Pillused = false;
    bool CrystronNeedlefibereff_used = false;
    bool OvertexCoatlseff_used = false;
    bool ShaddollBeast_used = false;
    bool ShaddollFalco_used = false;
    bool ShaddollSquamata_used = false;
    bool ShaddollDragon_used = false;
    bool ShaddollHedgehog_used = false;

    public int GetTotalATK(IList<ClientCard> list)
    {
        int atk = 0;
        foreach (ClientCard c in list)
        {
            if (c == null) continue;
            atk += c.Attack;
        }
        return atk;
    }

    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        ClientCard currentChainCard = Duel.GetCurrentChainCard();
        if (currentChainCard != null &&
            currentChainCard.Controller == 0 &&
            currentChainCard.IsCode(
                CardId.TG_WonderMagician,
                CardId.BlackRoseMoonlightDragon) &&
            (currentChainCard.IsCode(CardId.TG_WonderMagician)
                ? hint == HintMsg.Destroy
                : hint == HintMsg.ReturnToHand))
        {
            ClientCard target = currentChainCard.IsCode(CardId.TG_WonderMagician)
                ? Util.GetProblematicEnemySpell()
                : Util.GetBestEnemyMonster();
            if (target != null && cards.Contains(target))
                return Util.CheckSelectCount(
                    new List<ClientCard> { target }, cards, min, max);
        }

        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    public override void OnNewPhase()
    {
        Enemy_atk = GetTotalATK(Enemy.GetMonsters().Where(c => c.IsAttack()).ToList());
        base.OnNewPhase();
    }

    public override void OnNewTurn()
    {
        Pillused = false;
        OvertexCoatlseff_used = false;
        CrystronNeedlefibereff_used = false;
        ShaddollBeast_used = false;
        ShaddollFalco_used = false;
        ShaddollSquamata_used = false;
        ShaddollDragon_used = false;
        ShaddollHedgehog_used = false;
        base.OnNewTurn();
    }
}
