namespace WindBot.Game.AI.Decks;

[Deck("MathMech", "AI_Mathmech")]
public class MathmechExecutor : DefaultExecutor
{
    public class CardId
    {
        public const int MathmechNebla = 53577438;
        public const int MathmechSigma = 27182739;
        public const int MathmechDivision = 89743495;
        public const int MathmechAddition = 80965043;
        public const int MathmechSubtra = 16360142;
        public const int Mathmechdouble = 52354896;
        public const int MathmechFinalSigma = 42632209;
        public const int Mathmechalem = 85692042;
        public const int MathmechMagma = 15248594;
        public const int BalancerLord = 08567955;
        public const int LightDragon = 61399402;

        // spells
        public const int upstartGoblin = 70368879;
        public const int raigeki = 12580477;
        public const int cynetmining = 57160136;
        public const int PotOfDesires = 35261759;
        public const int lightningStorm = 14532163;
        public const int cosmicCyclone = 08267140;
        public const int foolishBurial = 81439173;
        public const int OneTimePasscode = 93104632;
        public const int mathmechEquation = 14025912;
        //traps
        public const int threanteningRoar = 36361633;
        //tokens
        public const int securitytoken = 93104633;
    }

    public MathmechExecutor(GameAI ai, Duel duel)
        : base(ai, duel)
    {
        AddExecutor(ExecutorType.Activate, CardId.raigeki, when_raigeki);
        AddExecutor(ExecutorType.Activate, CardId.upstartGoblin);
        AddExecutor(ExecutorType.Activate, CardId.OneTimePasscode);
        AddExecutor(ExecutorType.SpellSet, CardId.threanteningRoar);
        AddExecutor(ExecutorType.Activate, CardId.cosmicCyclone, when_cosmic);
        AddExecutor(ExecutorType.Activate, CardId.lightningStorm, lightstorm_target);
        AddExecutor(ExecutorType.Activate, CardId.foolishBurial, foolish_burial_target);
        AddExecutor(ExecutorType.Activate, CardId.mathmechEquation, mathmech_equation_target);
        AddExecutor(ExecutorType.Activate, CardId.PotOfDesires);

        AddExecutor(ExecutorType.Summon, CardId.MathmechNebla);
        AddExecutor(ExecutorType.Summon, CardId.BalancerLord);
        AddExecutor(ExecutorType.Summon, CardId.Mathmechdouble);
        AddExecutor(ExecutorType.Summon, CardId.MathmechSubtra);
        AddExecutor(ExecutorType.Summon, CardId.MathmechAddition);
        AddExecutor(ExecutorType.Summon, CardId.MathmechDivision);
        AddExecutor(ExecutorType.Summon, CardId.MathmechDivision);
        AddExecutor(ExecutorType.Activate, CardId.MathmechSigma);
        AddExecutor(ExecutorType.Activate, CardId.threanteningRoar);

        //xyz summons
        AddExecutor(ExecutorType.SpSummon, CardId.Mathmechalem, when_Mathmechalem);
        //xyz effects
        AddExecutor(ExecutorType.Activate, CardId.Mathmechalem, mathchalenEffect);
        //Synchro
        AddExecutor(ExecutorType.SpSummon, CardId.MathmechFinalSigma, FinalSigmaSummon);

        AddExecutor(ExecutorType.Activate, CardId.Mathmechdouble, doubleEffect);

        //normal effects
        AddExecutor(ExecutorType.Activate, CardId.MathmechNebla, NeblaEffect);
        AddExecutor(ExecutorType.Activate, CardId.MathmechDivision, divisionEffect);
        AddExecutor(ExecutorType.Activate, CardId.BalancerLord, active_balancer);
        AddExecutor(ExecutorType.Activate, CardId.MathmechSubtra, whom_subtra);
        AddExecutor(ExecutorType.Activate, CardId.MathmechAddition, whom_addition);
        //spell effects
        AddExecutor(ExecutorType.Activate, CardId.cynetmining, how_to_cynet_mine);
        AddExecutor(ExecutorType.SpSummon, CardId.MathmechMagma, MagmaSummon);
        AddExecutor(ExecutorType.Activate, CardId.MathmechFinalSigma);
        AddExecutor(ExecutorType.Activate, CardId.MathmechMagma);
    }

    public override bool OnSelectHand() => false;

    private bool when_cosmic()
    {
        if (Bot.LifePoints <= 1000 || Enemy.GetSpellCount() <= 1) return false;
        var target = Util.GetBestEnemySpell();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool divisionEffect()
    {
        if (Card.Location != CardLocation.Grave) return Enemy.GetMonsterCount() > 0;
        return TargetFaceupOpponent();
    }

    private bool TargetFaceupOpponent()
    {
        var target = Util.GetBestEnemyMonster(onlyFaceup: true, canBeTarget: true);
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool when_raigeki() => Enemy.GetMonsterCount() > 3;

    private bool whom_addition()
    {
        var target = Util.GetBestBotMonster(onlyATK: true);
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool whom_subtra() => TargetFaceupOpponent();

    private bool active_balancer()
    {
        if (Bot.HasInHand(CardId.MathmechNebla)) AI.SelectCard(CardId.MathmechNebla);
        return true;
    }

    private bool lightstorm_target()
    {
        int attackers = Enemy.GetMonsters().Count(c => c.IsAttack());
        int backRow = Enemy.GetSpellCount();
        if (attackers == 0 && backRow == 0) return false;

        // 只有一种效果可发动时，唯一选项的下标为 0。
        bool clearBackRow = backRow > 0 && (attackers <= 3 || backRow >= attackers);
        AI.SelectOption(attackers > 0 && clearBackRow ? 1 : 0);
        return true;
    }

    private bool mathmech_equation_target()
    {
        var target = Bot.Graveyard
            .Where(c => c.IsCode(CardId.MathmechNebla, CardId.MathmechSigma, CardId.MathmechDivision,
                CardId.MathmechAddition, CardId.MathmechSubtra, CardId.Mathmechdouble,
                CardId.MathmechFinalSigma, CardId.Mathmechalem, CardId.MathmechMagma))
            .OrderByDescending(c => c.IsCode(CardId.MathmechNebla))
            .ThenByDescending(c => c.Attack)
            .FirstOrDefault();
        if (target == null) return false;
        AI.SelectCard(target);
        return true;
    }

    private bool foolish_burial_target()
    {
        AI.SelectCard(CardId.MathmechNebla);
        return true;
    }

    private bool how_to_cynet_mine()
    {
        var discard = Bot.Hand.Where(c => c != Card)
            .OrderByDescending(c => c.IsCode(CardId.MathmechSigma))
            .ThenBy(c => c.Attack)
            .FirstOrDefault();
        if (discard == null) return false;
        AI.SelectCard(discard);
        if (!Bot.HasInHandOrInMonstersZoneOrInGraveyard(CardId.MathmechSigma))
            AI.SelectNextCard(CardId.MathmechSigma);
        return true;
    }

    private bool when_Mathmechalem() => !ReserveFinalSigmaMaterials() && !Bot.HasInMonstersZone(CardId.Mathmechalem);

    private bool ReserveFinalSigmaMaterials() => Bot.HasInMonstersZone(CardId.MathmechNebla)
        || Bot.HasInMonstersZone(CardId.MathmechSigma) && Bot.HasInMonstersZone(CardId.Mathmechdouble);

    private bool FinalSigmaSummon()
    {
        if (Duel.Turn < 1) return false;
        if (Bot.HasInMonstersZone(CardId.Mathmechdouble)
            && (Bot.HasInMonstersZone(CardId.MathmechSigma) || Bot.HasInMonstersZone(CardId.MathmechNebla)))
        {
            AI.SelectPosition(CardPosition.FaceUpAttack);
            AI.SelectPlace(Zones.ExtraMonsterZones);
        }
        return true;
    }

    private bool NeblaEffect()
    {
        if (Card.Location == CardLocation.Grave) return true;

        var tribute = Bot.GetFaceupMonsters().Where(c => c.IsCode(CardId.securitytoken, CardId.MathmechSigma,
            CardId.MathmechSubtra, CardId.MathmechAddition, CardId.MathmechDivision, CardId.Mathmechalem))
            .OrderByDescending(c => c.IsCode(CardId.securitytoken)).FirstOrDefault();
        if (tribute == null) return false;
        AI.SelectCard(tribute);
        AI.SelectNextCard(CardId.Mathmechdouble);
        return true;
    }

    private bool doubleEffect() => Card.Location == CardLocation.Grave
        || Bot.HasInMonstersZone(CardId.MathmechNebla) || Bot.HasInMonstersZone(CardId.MathmechSigma);

    private bool mathchalenEffect()
    {
        if (Duel.Turn < 1 || Card.Location != CardLocation.MonsterZone) return false;

        if (ActivateDescription == Util.GetStringId(CardId.Mathmechalem, 3))
            return SummonWithAlembertian();

        // 三种检索分别取除 2、3、4 个素材。检索在结算时选卡，避免先被取除素材的询问消耗。
        int cost = ActivateDescription == Util.GetStringId(CardId.Mathmechalem, 2) ? 4
            : ActivateDescription == Util.GetStringId(CardId.Mathmechalem, 1) ? 3 : 2;
        return Card.HasXyzMaterial(cost) && (cost == 4 || MissingSearchTarget() != 0);
    }

    private int MissingSearchTarget()
    {
        if (!Bot.HasInHandOrInGraveyard(CardId.MathmechNebla)) return CardId.MathmechNebla;
        if (!Bot.HasInHandOrInGraveyard(CardId.MathmechSigma)) return CardId.MathmechSigma;
        return 0;
    }

    public override IList<ClientCard> OnSelectCard(IList<ClientCard> cards, int min, int max, int hint, bool cancelable)
    {
        if (hint == HintMsg.AddToHand && min == 1 && max == 1
            && Duel.GetCurrentSolvingChainInfo() is { ActivatePlayer: 0 } chain
            && chain.IsActivateCode(CardId.Mathmechalem))
        {
            int id = MissingSearchTarget();
            if (id != 0 && cards.FirstOrDefault(c => c.IsCode(id)) is { } target)
                return new List<ClientCard> { target };
        }
        return base.OnSelectCard(cards, min, max, hint, cancelable);
    }

    private bool SummonWithAlembertian()
    {
        int target;
        if (Bot.HasInHandOrInGraveyard(CardId.MathmechNebla) && !Bot.HasInMonstersZone(CardId.MathmechNebla))
            target = CardId.MathmechNebla;
        else if (Bot.HasInHandOrInGraveyard(CardId.Mathmechdouble)
            && (Bot.HasInMonstersZone(CardId.MathmechNebla) || Bot.HasInMonstersZone(CardId.MathmechSigma)))
            target = CardId.Mathmechdouble;
        else
            return false;

        AI.SelectCard(CardId.Mathmechalem);
        AI.SelectNextCard(target);
        return true;
    }

    private bool MagmaSummon() => !ReserveFinalSigmaMaterials();

    public override int OnSelectPlace(int cardId, int player, CardLocation location, int available)
    {
        if (cardId == CardId.MathmechFinalSigma && player == 0 && location == CardLocation.MonsterZone)
            return SummonPlacement.FirstAvailable(available, Zones.z5, Zones.z6);
        return base.OnSelectPlace(cardId, player, location, available);
    }
}
