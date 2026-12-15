namespace WindBot.Game.AI.Decks;

// NOT FINISHED YET
[Deck("Nekroz", "AI_Nekroz", "NotFinished")]
public class NekrozExecutor : DefaultExecutor
{
    public class CardId
    {
        public const int DancePrincess = 52738610;
        public const int ThousandHands = 23401839;
        public const int TenThousandHands = 95492061;
        public const int Shurit = 90307777;
        public const int MaxxC = 23434538;
        public const int DecisiveArmor = 88240999;
        public const int Trishula = 52068432;
        public const int Valkyrus = 25857246;
        public const int Gungnir = 74122412;
        public const int Brionac = 26674724;
        public const int Unicore = 89463537;
        public const int Clausolas = 99185129;
        public const int PhantomOfChaos = 30312361;

        public const int DarkHole = 53129443;
        public const int ReinforcementOfTheArmy = 32807846;
        public const int TradeIn = 38120068;
        public const int PreparationOfRites = 96729612;
        public const int Mirror = 14735698;
        public const int Kaleidoscope = 51124303;
        public const int Cycle = 97211663;
        public const int MysticalSpaceTyphoon = 5318639;
        public const int RoyalDecree = 51452091;
        public const int EvilswarmExcitonKnight = 46772449;
        public const int HeraldOfTheArcLight = 79606837;
    }

    private readonly List<int> NekrozRituelCard = [];
    private readonly List<int> NekrozSpellCard = [];

    public NekrozExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        NekrozRituelCard.Add(CardId.Clausolas);
        NekrozRituelCard.Add(CardId.Unicore);
        NekrozRituelCard.Add(CardId.DecisiveArmor);
        NekrozRituelCard.Add(CardId.Brionac);
        NekrozRituelCard.Add(CardId.Trishula);
        NekrozRituelCard.Add(CardId.Gungnir);
        NekrozRituelCard.Add(CardId.Valkyrus);

        NekrozSpellCard.Add(CardId.Mirror);
        NekrozSpellCard.Add(CardId.Kaleidoscope);
        NekrozSpellCard.Add(CardId.Cycle);

        AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);

        AddExecutor(ExecutorType.Activate, CardId.DarkHole, DefaultDarkHole);
        AddExecutor(ExecutorType.Activate, CardId.ReinforcementOfTheArmy, ReinforcementOfTheArmyEffect);
        AddExecutor(ExecutorType.Activate, CardId.TradeIn);
        AddExecutor(ExecutorType.Activate, CardId.PreparationOfRites);
        AddExecutor(ExecutorType.Activate, CardId.Mirror);
        AddExecutor(ExecutorType.Activate, CardId.Kaleidoscope);
        AddExecutor(ExecutorType.Activate, CardId.Cycle);
        AddExecutor(ExecutorType.Activate, CardId.MysticalSpaceTyphoon, DefaultMysticalSpaceTyphoon);
        AddExecutor(ExecutorType.Activate, CardId.RoyalDecree, DefaultUniqueTrap);

        AddExecutor(ExecutorType.SummonOrSet, CardId.DancePrincess, DancePrincessSummon);
        AddExecutor(ExecutorType.MonsterSet, CardId.Shurit, ShuritSet);
        AddExecutor(ExecutorType.Summon, CardId.ThousandHands, ThousandHandsSummon);
        AddExecutor(ExecutorType.Summon, CardId.TenThousandHands, TenThousandHandsSummon);
        AddExecutor(ExecutorType.Summon, CardId.PhantomOfChaos, PhantomOfChaosSummon);

        AddExecutor(ExecutorType.Activate, CardId.Unicore, UnicoreEffect);
        AddExecutor(ExecutorType.Activate, CardId.DecisiveArmor, DecisiveArmorEffect);
        AddExecutor(ExecutorType.Activate, CardId.Valkyrus, ValkyrusEffect);
        AddExecutor(ExecutorType.Activate, CardId.Gungnir, GungnirEffect);
        AddExecutor(ExecutorType.Activate, CardId.Brionac, BrionacEffect);
        AddExecutor(ExecutorType.Activate, CardId.Clausolas, ClausolasEffect);
        AddExecutor(ExecutorType.Activate, CardId.Trishula);
        AddExecutor(ExecutorType.Activate, CardId.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightEffect);
        AddExecutor(ExecutorType.Activate, CardId.PhantomOfChaos, PhantomOfChaosEffect);
        AddExecutor(ExecutorType.Activate, CardId.MaxxC);
        AddExecutor(ExecutorType.Activate, CardId.ThousandHands, ThousandHandsEffect);
        AddExecutor(ExecutorType.Activate, CardId.TenThousandHands, BrionacEffect);
        AddExecutor(ExecutorType.Activate, CardId.HeraldOfTheArcLight, () => SelectRitualSearch(includeSpells: true));
        AddExecutor(ExecutorType.Activate, CardId.Shurit);

        AddExecutor(ExecutorType.SpSummon, CardId.Trishula);
        AddExecutor(ExecutorType.SpSummon, CardId.DecisiveArmor);
        AddExecutor(ExecutorType.SpSummon, CardId.Valkyrus);
        AddExecutor(ExecutorType.SpSummon, CardId.Gungnir);
        AddExecutor(ExecutorType.SpSummon, CardId.Brionac);
        AddExecutor(ExecutorType.SpSummon, CardId.Unicore);
        AddExecutor(ExecutorType.SpSummon, CardId.Clausolas);
        AddExecutor(ExecutorType.SpSummon, CardId.EvilswarmExcitonKnight, DefaultEvilswarmExcitonKnightSummon);
    }

    // 只要能通常召唤就可用千手神补齐仪式怪兽。
    private bool ThousandHandsSummon() => true;

    private bool ReinforcementOfTheArmyEffect()
    {
        if (Bot.HasInHandOrInGraveyard(CardId.Shurit))
            return false;
        AI.SelectCard(CardId.Shurit);
        return true;
    }

    private bool TenThousandHandsSummon() =>
        !Bot.HasInHand(CardId.ThousandHands) || !Bot.HasInHand(CardId.Shurit);

    private bool DancePrincessSummon() =>
        !Bot.HasInHand(CardId.ThousandHands) && !Bot.HasInHand(CardId.TenThousandHands);

    private bool PhantomOfChaosSummon() =>
        Bot.HasInGraveyard(CardId.Shurit) && Bot.HasInHand(NekrozSpellCard) && Bot.HasInHand(NekrozRituelCard);

    private bool PhantomOfChaosEffect()
    {
        AI.SelectCard(CardId.Shurit);
        return true;
    }

    private bool ShuritSet() => DancePrincessSummon() && !Bot.HasInHand(CardId.DancePrincess);

    private bool DecisiveArmorEffect()
    {
        if (!Util.IsAllEnemyBetterThanValue(3300, true))
            return false;
        AI.SelectCard(CardId.DecisiveArmor);
        return true;
    }

    private bool ValkyrusEffect() => Duel.Phase == DuelPhase.Battle;

    private bool GungnirEffect()
    {
        if (Duel.Phase != DuelPhase.Main1 || !Util.IsOneEnemyBetter(true))
            return false;
        var target = Enemy.GetMonsters().GetHighestAttackMonster();
        if (target == null)
            return false;
        AI.SelectCard(target);
        return true;
    }

    private bool BrionacEffect()
    {
        // 万手神只能检索仪式怪兽或仪式魔法，冰结界之龙的手牌效果只能检索影灵衣怪兽。
        if (Card.IsCode(CardId.TenThousandHands))
            return SelectRitualSearch(includeSpells: true);
        if (Card.Location == CardLocation.MonsterZone)
            return ReturnExtraDeckMonsters();
        if (!Bot.HasInHand(CardId.Shurit))
            AI.SelectCard(CardId.Shurit);
        else if (!Bot.HasInHand(NekrozSpellCard) && !Bot.HasInHand(CardId.Clausolas))
            AI.SelectCard(CardId.Clausolas);
        else
            return SelectRitualSearch(includeSpells: false);
        return true;
    }

    private bool ReturnExtraDeckMonsters()
    {
        var targets = Enemy.GetMonsters()
            .Where(c => c.IsFaceup() && c.IsExtraCard() && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
            .OrderByDescending(c => c.GetDefensePower())
            .Take(2)
            .ToList();
        if (targets.Count == 0)
            return false;
        AI.SelectCard(targets);
        return true;
    }

    private bool ThousandHandsEffect() => SelectRitualSearch(includeSpells: false);

    private bool SelectRitualSearch(bool includeSpells)
    {
        if (includeSpells && Bot.HasInHand(CardId.Unicore) && !Bot.HasInHand(CardId.Kaleidoscope))
            AI.SelectCard(CardId.Kaleidoscope, CardId.Mirror, CardId.Cycle);
        else if (includeSpells && !Bot.HasInHand(NekrozSpellCard))
            AI.SelectCard(CardId.Mirror, CardId.Kaleidoscope, CardId.Cycle);
        else if (Util.IsOneEnemyBetterThanValue(3300, true) && !Bot.HasInHand(CardId.Trishula))
            AI.SelectCard(CardId.Trishula);
        else if (Util.IsAllEnemyBetterThanValue(2700, true) && !Bot.HasInHand(CardId.DecisiveArmor))
            AI.SelectCard(CardId.DecisiveArmor);
        else if (!Bot.HasInHand(CardId.Unicore) && Bot.HasInHand(CardId.Kaleidoscope))
            AI.SelectCard(CardId.Unicore);
        return true;
    }

    private bool UnicoreEffect()
    {
        if (!Bot.HasInGraveyard(CardId.Shurit))
            return false;
        AI.SelectCard(CardId.Shurit);
        return true;
    }

    private bool ClausolasEffect()
    {
        if (Bot.HasInHand(NekrozSpellCard))
            return false;
        return SelectRitualSearch(includeSpells: true);
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        // 万华镜先选素材，墓地检索效果也会询问选卡。只干预本方结算中的单张素材选择。
        if (hint == HintMsg.Release && min == 1 && max == 1 && Bot.HasInHand(CardId.Unicore)
            && Duel.GetCurrentSolvingChainInfo() is { ActivatePlayer: 0 } chain && chain.IsActivateCode(CardId.Kaleidoscope))
        {
            var herald = cards.FirstOrDefault(c => c.Location == CardLocation.Extra && c.IsCode(CardId.HeraldOfTheArcLight));
            if (herald != null) return [herald];
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }
}
