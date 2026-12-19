namespace WindBot.Game.AI.Decks;

[Deck("Frog", "AI_Frog", "Easy")]
public class FrogExecutor : DefaultExecutor
{
    public class CardId
    {
        public const int CryomancerOfTheIceBarrier = 23950192;
        public const int DewdarkOfTheIceBarrier = 90311614;
        public const int SubmarineFrog = 63948258;
        public const int SwapFrog = 9126351;
        public const int FlipFlopFrog = 81278754;
        public const int Unifrog = 56052205;
        public const int Ronintoadin = 1357146;
        public const int DupeFrog = 46239604;
        public const int Tradetoad = 23408872;
        public const int TreebornFrog = 12538374;
        public const int DarkHole = 53129443;
        public const int Raigeki = 12580477;
        public const int Terraforming = 73628505;
        public const int PotOfDuality = 98645731;
        public const int Solidarity = 86780027;
        public const int Wetlands = 2084239;
        public const int FroggyForcefield = 34351849;
        public const int GravityBind = 85742772;
        public const int TheHugeRevolutionIsOver = 99188141;
    }

    public FrogExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);

        AddExecutor(ExecutorType.Activate, CardId.Solidarity, Solidarity);
        AddExecutor(ExecutorType.Activate, CardId.Terraforming, Terraforming);
        AddExecutor(ExecutorType.Activate, CardId.Wetlands, DefaultField);
        AddExecutor(ExecutorType.Activate, CardId.DarkHole, DefaultDarkHole);
        AddExecutor(ExecutorType.Activate, CardId.Raigeki, DefaultRaigeki);
        AddExecutor(ExecutorType.Activate, CardId.PotOfDuality, PotOfDuality);

        AddExecutor(ExecutorType.SpSummon, CardId.SwapFrog, SwapFrogSummon);
        AddExecutor(ExecutorType.Activate, CardId.SwapFrog, SwapFrogActivate);
        AddExecutor(ExecutorType.Activate, CardId.DupeFrog, DupeFrog);
        AddExecutor(ExecutorType.Activate, CardId.FlipFlopFrog, FlipFlopFrog);
        AddExecutor(ExecutorType.Activate, CardId.Ronintoadin, Ronintoadin);
        AddExecutor(ExecutorType.Activate, CardId.TreebornFrog, TreebornFrog);
        AddExecutor(ExecutorType.Activate, CardId.Unifrog);

        AddExecutor(ExecutorType.Summon, CardId.CryomancerOfTheIceBarrier, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.DewdarkOfTheIceBarrier, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.SubmarineFrog, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.SwapFrog, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.Unifrog, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.Ronintoadin, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.DupeFrog, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.Tradetoad, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.TreebornFrog, SummonFrog);
        AddExecutor(ExecutorType.Summon, CardId.FlipFlopFrog, SummonFrog);

        AddExecutor(ExecutorType.MonsterSet, CardId.FlipFlopFrog);
        AddExecutor(ExecutorType.MonsterSet, CardId.DupeFrog);
        AddExecutor(ExecutorType.MonsterSet, CardId.Tradetoad);
        AddExecutor(ExecutorType.MonsterSet, CardId.Ronintoadin);
        AddExecutor(ExecutorType.MonsterSet, CardId.TreebornFrog);
        AddExecutor(ExecutorType.MonsterSet, CardId.Unifrog);
        AddExecutor(ExecutorType.MonsterSet, CardId.SwapFrog);
        AddExecutor(ExecutorType.MonsterSet, CardId.SubmarineFrog);
        AddExecutor(ExecutorType.MonsterSet, CardId.DewdarkOfTheIceBarrier);
        AddExecutor(ExecutorType.MonsterSet, CardId.CryomancerOfTheIceBarrier);

        AddExecutor(ExecutorType.Repos, FrogMonsterRepos);

        AddExecutor(ExecutorType.Activate, CardId.FroggyForcefield, DefaultTrap);
        AddExecutor(ExecutorType.Activate, CardId.TheHugeRevolutionIsOver, DefaultTrap);
        AddExecutor(ExecutorType.Activate, CardId.GravityBind, GravityBind);
    }

    private int swapFrogSummonTurn = -1;
    private int flipFlopSummonTurn = -1;

    private bool TreebornFrog()
    {
        return true;
    }

    private bool SwapFrogSummon()
    {
        int atk = Card.Attack + GetSpellBonus();
        if (Util.IsAllEnemyBetterThanValue(atk, true))
            return false;

        AI.SelectCard(CardId.Ronintoadin);
        swapFrogSummonTurn = Duel.Turn;
        return true;
    }

    private bool SwapFrogActivate()
    {
        if (swapFrogSummonTurn != Duel.Turn || !Bot.HasInDeck(CardId.Ronintoadin)) return false;
        swapFrogSummonTurn = -1;
        AI.SelectCard(CardId.Ronintoadin);
        return true;
    }

    private bool DupeFrog()
    {
        AI.SelectCard(CardLocation.Deck);
        return true;
    }

    private bool FlipFlopFrog()
    {
        if (!Card.IsDefense() && flipFlopSummonTurn != Duel.Turn && Duel.Phase != DuelPhase.Main2)
            return false;
        flipFlopSummonTurn = -1;
        AI.SelectCard(Enemy.GetMonsters().OrderByDescending(card => card.Attack).ToList());
        return true;
    }

    private bool Ronintoadin()
    {
        if (DefaultCheckWhetherCardIsNegated(Card) || Bot.GetGraveyardMonsters().Count <= 2) return false;
        if (GetSpellBonus() == 0) AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool SummonFrog()
    {
        int atk = Card.Attack + GetSpellBonus();

        if (Util.IsOneEnemyBetterThanValue(atk, true))
            return false;

        if (Card.IsCode(CardId.SwapFrog))
            swapFrogSummonTurn = Duel.Turn;
        return true;
    }

    private bool PotOfDuality()
    {
        var priority = new List<int>();
        if (Util.IsOneEnemyBetter()) priority.Add(CardId.FlipFlopFrog);
        if (Bot.GetFieldSpellCard() == null)
            priority.AddRange([CardId.Terraforming, CardId.Wetlands]);
        priority.AddRange([CardId.DarkHole, CardId.SwapFrog, CardId.GravityBind]);
        AI.SelectCard(priority);
        return true;
    }

    private bool Terraforming() => !Bot.HasInHand(CardId.Wetlands) && Bot.GetFieldSpellCard() == null;

    private bool Solidarity() => Bot.GetGraveyardMonsters().Count != 0;

    private bool GravityBind() =>
        !Bot.GetSpells().Any(spell => spell.IsCode(CardId.GravityBind) && spell.IsFaceup());

    private bool FrogMonsterRepos()
    {
        if (Card.IsCode(CardId.Unifrog, CardId.DewdarkOfTheIceBarrier)) return Card.IsDefense();

        int attack = Card.Attack + (Card.IsFacedown() ? GetSpellBonus() : 0);
        bool preferDefense = Card.Attack < 800 || Util.IsOneEnemyBetterThanValue(attack, true);
        bool change = Card.IsAttack() && preferDefense || Card.IsDefense() && !preferDefense;
        if (Card.IsCode(CardId.FlipFlopFrog) && Card.IsFacedown() && (change || Enemy.GetMonsterCount() > 0))
        {
            flipFlopSummonTurn = Duel.Turn;
            return true;
        }
        return change;
    }

    private int GetSpellBonus()
    {
        var field = Bot.GetFieldSpellCard();
        int bonus = field != null && field.IsCode(CardId.Wetlands) && field.IsFaceup() && !field.IsDisabled() ? 1200 : 0;
        if (Bot.GetGraveyardMonsters().Count > 0)
            bonus += 800 * Bot.GetSpells().Count(card => card.IsCode(CardId.Solidarity) && card.IsFaceup() && !card.IsDisabled());
        return bonus;
    }
}
