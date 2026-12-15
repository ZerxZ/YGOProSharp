namespace WindBot.Game.AI.Decks;

internal partial class ChaosRitualExecutor
{
    private bool FallenOfTheWhiteDragonActivate()
    {
        if (ShouldWaitForGallantThief() ||
            ShouldSuppressWhiteDragonRouteAfterMaxxC())
            return false;

        if (Card.Location == CardLocation.Hand)
        {
            return !DefaultCheckWhetherCardIsNegated(Card) &&
                !ShouldDelayForHigherPriorityHandStarter(CardId.FallenOfTheWhiteDragon) &&
                Bot.HasInExtra(new int[] { CardId.AlbionTheBrandedDragon,
                    CardId.EcclesiaAndTheDarkDragon,
                    CardId.TitanikladTheAshDragon, CardId.AlbaLenatusTheAbyssDragon });
        }

        if (Card.Location == CardLocation.MonsterZone)
            return !DefaultCheckWhetherCardIsNegated(Card);

        return false;
    }

    private bool EcclesiaSpecialSummon()
    {
        return !ShouldWaitForGallantThief() && Card.Location == CardLocation.Hand &&
            !ShouldSuppressWhiteDragonRouteAfterMaxxC() &&
            Enemy.GetMonsterCount() > Bot.GetMonsterCount() &&
            Duel.Phase < DuelPhase.End &&
            !DefaultCheckWhetherCardIsNegated(Card) &&
            !ShouldDelayForHigherPriorityHandStarter(
                CardId.IncredibleEcclesiaTheVirtuous);
    }

    private bool AlbaLenatusSpecialSummon()
    {
        if (ShouldWaitForGallantThief())
            return false;

        ClientCard whiteDragon = Bot.GetMonsters().FirstOrDefault(c =>
            c != null && c.IsCode(CardId.FallenOfTheWhiteDragon));
        if (whiteDragon == null)
            return false;

        List<ClientCard> enemyDragons = Enemy.GetMonsters().Where(c =>
            c != null && c.IsFaceup() && c.HasRace(CardRace.Dragon)).ToList();
        if (enemyDragons.Count == 0)
            return false;

        List<ClientCard> materials = new List<ClientCard> { whiteDragon };
        materials.AddRange(enemyDragons);
        AI.SelectMaterials(materials);
        return true;
    }

    private bool PriorityExtraDeckSpecialSummon()
    {
        return !ShouldWaitForGallantThief();
    }

    private bool StardustDragonSpecialSummon()
    {
        return !ShouldWaitForGallantThief() &&
            (HasChaosRitualStarterInHand() ||
             HasMindShuffleOnField() ||
             !Bot.HasInDeck(CardId.CrimsonCall));
    }

    private bool StardustDragonActivate()
    {
        return !ShouldWaitForGallantThief() &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool TitanikladActivate()
    {
        // The third effect is an End Phase search or Special Summon after
        // this card was sent to the Graveyard. This deck deliberately uses
        // it only to recover White Dragon.
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.Grave &&
            Duel.Phase == DuelPhase.End &&
            !DefaultCheckWhetherCardIsNegated(Card) &&
            Bot.HasInDeck(CardId.FallenOfTheWhiteDragon);
    }

    private bool AlbionActivate()
    {
        // Albion is not summoned by this deck. Only its End Phase recovery
        // effect from the Graveyard is used.
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.Grave && Duel.Phase == DuelPhase.End &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool RedNovaDragonActivate()
    {
        // The on-summon effect recovers a card and grants this monster
        // additional ATK. Its destruction immunity is continuous.
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.MonsterZone &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool PsychicEndPunisherActivate()
    {
        if (ShouldWaitForGallantThief() ||
            Card.Location != CardLocation.MonsterZone ||
            DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // The deck's policy is to use every legal effect immediately;
        // do not add a separate LP threshold here.
        return true;
    }

    private bool PsychicEndPunisherSpecialSummon()
    {
        return !ShouldWaitForGallantThief();
    }

    private bool ChaosAngelActivate()
    {
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.MonsterZone &&
            !DefaultCheckWhetherCardIsNegated(Card) &&
            HasFreshOpponentTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
    }

    private bool CrimsonKingActivate()
    {
        // The search effect and the reactive replacement effect are both
        // accepted whenever the server reports them as legal.
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.MonsterZone &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool EnigmasterPackbitActivate()
    {
        // This deck only uses the Graveyard trigger. The Continuous Trap
        // Special Summon effect is deliberately left unused.
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.Grave &&
            !DefaultCheckWhetherCardIsNegated(Card) &&
            HasFreshOpponentTarget(Enemy.GetMonsters().Where(c =>
                c != null && c.IsFaceup()));
    }

    private bool EcclesiaAndTheDarkDragonActivate()
    {
        // This deck does not summon Dark Ecclesia from the field. Only its
        // Graveyard recycling effect is accepted.
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.Grave &&
            !DefaultCheckWhetherCardIsNegated(Card) &&
            HasFreshOpponentTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
    }

    private bool WindPegasusIgnisterActivate()
    {
        if (ShouldWaitForGallantThief() || DefaultCheckWhetherCardIsNegated(Card))
            return false;

        // This card is not expected to be summoned in this deck; use only
        // its Graveyard reactive effect.
        return Card.Location == CardLocation.Grave &&
            HasFreshOpponentTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
    }

    private bool GoldenCloudBeastMalongActivate()
    {
        // This card is not expected to be summoned in this deck; use only
        // the Graveyard effect that returns an opposing face-up card.
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.Grave &&
            !DefaultCheckWhetherCardIsNegated(Card) &&
            HasFreshOpponentTarget(Enemy.GetMonsters().Concat(Enemy.GetSpells()));
    }

    private bool HeraldOfTheArcLightActivate()
    {
        // This card is not expected to be summoned in this deck; use only
        // its Graveyard Ritual search.
        return !ShouldWaitForGallantThief() &&
            Card.Location == CardLocation.Grave &&
            !DefaultCheckWhetherCardIsNegated(Card);
    }

    private bool CrimsonKingSpecialSummon()
    {
        // Stardust Dragon is the preferred 8-Synchro route when Mind
        // Shuffle is already established, or when Crimson Call is no
        // longer available for Crimson King's follow-up search. Do not
        // accept Crimson King in those cases, even if the server also
        // reports its summon as legal.
        return !ShouldWaitForGallantThief() &&
            !HasMindShuffleOnField() &&
            Bot.HasInDeck(CardId.CrimsonCall) &&
            !HasChaosRitualStarterInHand();
    }
}
