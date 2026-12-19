namespace WindBot.Game.AI.Decks;

[Deck("Rank V", "AI_Rank5")]
public class Rank5Executor : DefaultExecutor
{
    public class CardId
    {
        public const int MistArchfiend = 28601770;
        public const int CyberDragon = 70095154;
        public const int ZWEagleClaw = 29353756;
        public const int SolarWindJammer = 33911264;
        public const int QuickdrawSynchron = 20932152;
        public const int WindUpSoldier = 12299841;
        public const int StarDrawing = 24610207;
        public const int ChronomalyGoldenJet = 88552992;

        public const int InstantFusion = 1845204;
        public const int DoubleSummon = 43422537;
        public const int MysticalSpaceTyphoon = 5318639;
        public const int BookOfMoon = 14087893;
        public const int XyzUnit = 13032689;
        public const int XyzReborn = 26708437;
        public const int MirrorForce = 44095762;
        public const int TorrentialTribute = 53582587;
        public const int XyzVeil = 96457619;

        public const int PanzerDragon = 72959823;
        public const int GaiaDragonTheThunderCharger = 91949988;
        public const int CyberDragonInfinity = 10443957;
        public const int TirasKeeperOfGenesis = 31386180;
        public const int Number61Volcasaurus = 29669359;
        public const int SharkFortress = 50449881;
        public const int CyberDragonNova = 58069384;
    }

    private bool NormalSummoned;
    private bool InstantFusionUsed;
    private bool DoubleSummonUsed;
    private bool CyberDragonInfinitySummoned;
    private bool Number61VolcasaurusUsed;

    public Rank5Executor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        // Quick spells
        AddExecutor(ExecutorType.Activate, CardId.BookOfMoon, DefaultBookOfMoon);
        AddExecutor(ExecutorType.Activate, CardId.MysticalSpaceTyphoon, DefaultMysticalSpaceTyphoon);

        // Cyber Dragon Infinity first
        AddExecutor(ExecutorType.SpSummon, CardId.CyberDragonNova, CyberDragonNovaSummon);
        AddExecutor(ExecutorType.Activate, CardId.CyberDragonNova, CyberDragonNovaEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.CyberDragonInfinity, CyberDragonInfinitySummon);
        AddExecutor(ExecutorType.Activate, CardId.CyberDragonInfinity, CyberDragonInfinityEffect);

        // Level 5 monsters without side effects
        AddExecutor(ExecutorType.SpSummon, CardId.SolarWindJammer, SolarWindJammerSummon);
        AddExecutor(ExecutorType.SpSummon, CardId.CyberDragon);
        AddExecutor(ExecutorType.SpSummon, CardId.ZWEagleClaw);
        AddExecutor(ExecutorType.Summon, CardId.ChronomalyGoldenJet, NormalSummon);
        AddExecutor(ExecutorType.Activate, CardId.ChronomalyGoldenJet, ChronomalyGoldenJetEffect);
        AddExecutor(ExecutorType.Summon, CardId.StarDrawing, NormalSummon);
        AddExecutor(ExecutorType.Summon, CardId.WindUpSoldier, NormalSummon);
        AddExecutor(ExecutorType.Activate, CardId.WindUpSoldier, WindUpSoldierEffect);

        // XYZ Monsters: Summon
        AddExecutor(ExecutorType.SpSummon, CardId.Number61Volcasaurus, Number61VolcasaurusSummon);
        AddExecutor(ExecutorType.Activate, CardId.Number61Volcasaurus, Number61VolcasaurusEffect);
        AddExecutor(ExecutorType.SpSummon, CardId.TirasKeeperOfGenesis);
        AddExecutor(ExecutorType.Activate, CardId.TirasKeeperOfGenesis);
        AddExecutor(ExecutorType.SpSummon, CardId.SharkFortress);
        AddExecutor(ExecutorType.Activate, CardId.SharkFortress);

        AddExecutor(ExecutorType.SpSummon, CardId.GaiaDragonTheThunderCharger, GaiaDragonTheThunderChargerSummon);


        // Level 5 monsters with side effects
        AddExecutor(ExecutorType.SpSummon, CardId.QuickdrawSynchron, QuickdrawSynchronSummon);
        AddExecutor(ExecutorType.Summon, CardId.MistArchfiend, MistArchfiendSummon);
        AddExecutor(ExecutorType.Activate, CardId.InstantFusion, InstantFusionEffect);

        // Useful spells
        AddExecutor(ExecutorType.Activate, CardId.DoubleSummon, DoubleSummonEffect);
        AddExecutor(ExecutorType.Activate, CardId.XyzUnit, XyzUnitEffect);


        AddExecutor(ExecutorType.Activate, CardId.XyzReborn, XyzRebornEffect);

        AddExecutor(ExecutorType.Activate, CardId.PanzerDragon, PanzerDragonEffect);

        // Reposition
        AddExecutor(ExecutorType.Repos, DefaultMonsterRepos);

        // Set and activate traps
        AddExecutor(ExecutorType.SpellSet, DefaultSpellSet);

        AddExecutor(ExecutorType.Activate, CardId.XyzVeil, XyzVeilEffect);
        AddExecutor(ExecutorType.Activate, CardId.TorrentialTribute, DefaultTorrentialTribute);
        AddExecutor(ExecutorType.Activate, CardId.MirrorForce, DefaultTrap);
    }

    public override bool OnSelectHand()
    {
        return false;
    }

    public override IList<ClientCard> OnSelectCard(
        IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (hint == HintMsg.Destroy && Duel.GetCurrentChainCard() is { Controller: 0 } source
            && source.IsCode(CardId.TirasKeeperOfGenesis))
        {
            var target = Util.GetProblematicEnemyCard();
            if (target == null || !cards.Contains(target)) target = Util.GetBestEnemyCard();
            if (target == null || !cards.Contains(target))
                target = cards.FirstOrDefault(c => c.Controller == 1 && c.IsOnField());
            if (target != null) return Util.CheckSelectCount(new List<ClientCard> { target }, cards, min, max);
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    public override void OnNewTurn()
    {
        NormalSummoned = false;
        InstantFusionUsed = false;
        DoubleSummonUsed = false;
        CyberDragonInfinitySummoned = false;
        Number61VolcasaurusUsed = false;
        base.OnNewTurn();
    }

    public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
    {
        IList<ClientCard> result = Util.SelectPreferredCards(new[] {
            CardId.MistArchfiend,
            CardId.PanzerDragon,
            CardId.SolarWindJammer,
            CardId.StarDrawing
        }, cards, min, max);
        return Util.CheckSelectCount(result, cards, min, max);
    }

    private bool NormalSummon()
    {
        NormalSummoned = true;
        return true;
    }

    private bool SolarWindJammerSummon()
    {
        if (!NeedLV5(Card))
            return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool QuickdrawSynchronSummon()
    {
        if (!NeedLV5(Card))
            return false;
        AI.SelectCard(
            CardId.QuickdrawSynchron,
            CardId.ZWEagleClaw,
            CardId.SolarWindJammer,
            CardId.CyberDragon,
            CardId.MistArchfiend,
            CardId.WindUpSoldier,
            CardId.StarDrawing,
            CardId.ChronomalyGoldenJet
            );
        return true;
    }

    private bool MistArchfiendSummon()
    {
        if (!NeedLV5(Card))
            return false;
        AI.SelectOption(1);
        NormalSummoned = true;
        return true;
    }

    private bool InstantFusionEffect()
    {
        if (Bot.LifePoints <= 1000) return false;
        if (!NeedLV5(null))
            return false;
        InstantFusionUsed = true;
        return true;
    }

    private bool NeedLV5(ClientCard currentCard)
    {
        if (HaveOtherLV5OnField(currentCard)) return true;
        if (Util.GetBotAvailZonesFromExtraDeck() == 0) return false;
        return Bot.Hand.Where(card => CanSupplyLevelFive(card, currentCard)).Take(2).Count() == 2;
    }

    private bool CanSupplyLevelFive(ClientCard card, ClientCard currentCard)
    {
        if (card.IsCode(CardId.SolarWindJammer)) return Bot.GetMonsterCount() == 0;
        if (card.IsCode(CardId.ZWEagleClaw))
            return Enemy.LifePoints - Bot.LifePoints >= 2000 && !Bot.HasInMonstersZone(CardId.ZWEagleClaw);
        if (card.IsCode(CardId.InstantFusion)) return !InstantFusionUsed && Bot.LifePoints > 1000;
        if (card.IsCode(CardId.QuickdrawSynchron))
            return Bot.Hand.Count(c => c != currentCard && c.Level == 4) >= 2;
        if (card.IsCode(CardId.DoubleSummon)) return UseDoubleSummon();
        return !NormalSummoned && card.IsCode(NormalSummonCandidates);
    }

    private static readonly int[] NormalSummonCandidates =
    [
        CardId.WindUpSoldier, CardId.StarDrawing, CardId.ChronomalyGoldenJet, CardId.MistArchfiend
    ];

    private bool WindUpSoldierEffect()
    {
        return HaveOtherLV5OnField(Card);
    }

    private bool ChronomalyGoldenJetEffect()
    {
        return Card.Level == 4;
    }

    private bool UseDoubleSummon() =>
        NormalSummoned && !DoubleSummonUsed && Bot.HasInHand(NormalSummonCandidates);

    private bool DoubleSummonEffect()
    {
        if (!UseDoubleSummon())
            return false;
        NormalSummoned = false;
        DoubleSummonUsed = true;
        return true;
    }

    private bool CyberDragonNovaSummon()
    {
        return !CyberDragonInfinitySummoned;
    }

    private bool CyberDragonNovaEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.CyberDragonNova, 0)) return true;
        if (Card.Location != CardLocation.Grave) return false;
        AI.SelectPosition(CardPosition.FaceUpDefence);
        return true;
    }

    private bool CyberDragonInfinitySummon()
    {
        CyberDragonInfinitySummoned = true;
        return true;
    }

    private bool CyberDragonInfinityEffect()
    {
        if (Duel.CurrentChain.Count != 0) return Duel.LastChainPlayer == 1;

        var target = Enemy.GetMonsters()
            .Where(c => c.IsFaceup() && c.IsAttack() && !c.IsShouldNotBeTarget() && !c.IsShouldNotBeMonsterTarget())
            .OrderBy(c => c.Attack)
            .LastOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool Number61VolcasaurusSummon()
    {
        return Util.IsOneEnemyBetterThanValue(2000, false);
    }

    private bool Number61VolcasaurusEffect()
    {
        ClientCard target = Util.GetProblematicEnemyMonster(2000);
        if (target != null)
        {
            AI.SelectCard(CardId.CyberDragon);
            AI.SelectNextCard(target);
            Number61VolcasaurusUsed = true;
            return true;
        }
        return false;
    }

    private bool GaiaDragonTheThunderChargerSummon()
    {
        if (Number61VolcasaurusUsed && Bot.HasInMonstersZone(CardId.Number61Volcasaurus))
        {
            AI.SelectCard(CardId.Number61Volcasaurus);
            return true;
        }
        foreach (ClientCard monster in Bot.GetMonsters())
        {
            if (monster.HasType(CardType.Xyz) && !monster.HasXyzMaterial())
            {
                AI.SelectCard(monster);
                return true;
            }
        }
        return false;
    }

    private bool XyzRebornEffect()
    {
        if (!UniqueFaceupSpell())
            return false;
        AI.SelectCard(
            CardId.CyberDragonInfinity,
            CardId.CyberDragonNova,
            CardId.TirasKeeperOfGenesis,
            CardId.SharkFortress,
            CardId.Number61Volcasaurus
            );
        return true;
    }

    private bool XyzUnitEffect()
    {
        var target = Bot.GetMonsters().FirstOrDefault(c => c.HasType(CardType.Xyz));
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool PanzerDragonEffect()
    {
        ClientCard target = Util.GetBestEnemyCard();
        if (target != null)
        {
            AI.SelectCard(target);
            return true;
        }
        return false;
    }

    private bool XyzVeilEffect() =>
        UniqueFaceupSpell() && Bot.GetMonsters().Any(c => c.HasType(CardType.Xyz));

    private bool HaveOtherLV5OnField(ClientCard card) =>
        Bot.GetMonsters().Any(monster => monster != card && monster.HasType(CardType.Monster)
            && !monster.HasType(CardType.Xyz) && Util.GetBotAvailZonesFromExtraDeck(monster) > 0
            && (monster.Level == 5 || monster.IsCode(CardId.StarDrawing, CardId.WindUpSoldier)));
}
