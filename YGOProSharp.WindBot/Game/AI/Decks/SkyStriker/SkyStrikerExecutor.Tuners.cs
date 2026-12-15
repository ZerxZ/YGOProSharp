namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool LinkuribohSummon()
    {
        ClientCard token = Bot.GetMonsters().FirstOrDefault(card => card.IsCode(CardId.Token));
        if (token == null || !BorrelswordComboStarted ||
            !Bot.HasInExtra(CardId.BorrelswordDragon))
            return false;
        AI.SelectMaterials(token);
        return true;
    }

    private bool TunerSummon()
    {
        if (!Bot.HasInExtra(CardId.CrystronHalqifibrax)) return false;
        if (Bot.GetMonsterCount() == 0) return false;

        bool borrelswordCombo = BorrelswordComboStarted &&
            Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 &&
            Bot.HasInMonstersZone(CardId.Linkuriboh) &&
            Bot.HasInExtra(CardId.BorrelswordDragon);
        if (borrelswordCombo)
            return true;

        if (Card.IsCode(CardId.GlowUpBulb) &&
            !Bot.HasInDeck(new[] { CardId.EffectVeiler, CardId.GhostOgre, CardId.AshBlossom }) &&
            !Bot.HasInHand(new[] { CardId.EffectVeiler, CardId.GhostOgre, CardId.AshBlossom }))
            return false;

        bool topologicCombo = ShouldStartTopologicCombo();
        if (topologicCombo)
        {
            TopologicComboStarted = true;
            return true;
        }

        borrelswordCombo = ShouldStartBorrelswordCombo(false);
        if (borrelswordCombo)
        {
            BorrelswordComboStarted = true;
            return true;
        }

        return Bot.GetMonsterCount() > 0 && !Bot.ExtraDeck.Any(card => card.HasSetcode(0x115));
    }

    private bool CrystronHalqifibraxSummon()
    {
        if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1)
            return false;

        if (BorrelswordComboStarted && Bot.HasInMonstersZone(CardId.Linkuriboh))
        {
            ClientCard tuner = Bot.GetMonsters().FirstOrDefault(card =>
                card.IsTuner() && card.IsFaceup() && !card.IsCode(CardId.Hayate));
            ClientCard linkuriboh = Bot.GetMonsters().FirstOrDefault(card => card.IsCode(CardId.Linkuriboh));
            if (tuner == null || linkuriboh == null)
                return false;
            AI.SelectMaterials(new[] { tuner, linkuriboh });
            return true;
        }

        if (BorrelswordComboStarted ||
            (TopologicComboStarted && HasTopologicComboPayoff()))
        {
            ClientCard tuner = Bot.GetMonsters().FirstOrDefault(card => card.IsTuner() && card.IsFaceup());
            ClientCard material = Bot.GetMonsters()
                .Where(card => card != tuner && card.IsFaceup())
                .OrderBy(GetLinkMaterialValue)
                .FirstOrDefault();
            if (tuner == null || material == null)
                return false;
            AI.SelectMaterials(new[] { tuner, material });
            return true;
        }

        List<ClientCard> comboMaterials = Bot.GetMonsters()
            .Where(card => card.IsFaceup())
            .OrderBy(card => card.Attack)
            .ToList();
        AI.SelectMaterials(comboMaterials);
        return true;
    }

    private bool CrystronHalqifibraxEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        AI.SelectCard(CardId.GlowUpBulb, CardId.EffectVeiler, CardId.GhostOgre, CardId.AshBlossom);
        return true;
    }

    private bool LinkuribohEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        if (Card.Location != CardLocation.Grave)
            return Duel.Player == 1 && Bot.BattlingMonster != null;
        if (IsTopologicComboLinkSummonReady())
            return false;
        if (Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 ||
            !Bot.HasInMonstersZone(CardId.CrystronHalqifibrax))
            return false;

        ClientCard tribute = Bot.GetMonsters().FirstOrDefault(card =>
            card.Level == 1 && card.IsTuner() && card.IsFaceup() && !card.IsCode(CardId.Linkuriboh));
        if (tribute == null)
            return false;
        AI.SelectCard(tribute);
        return true;
    }

    private bool GlowUpBulbEffect()
    {
        bool summonForBorrelsword = Duel.Player == 0 && Duel.Phase == DuelPhase.Main1 &&
            !BorrelswordPositionEffectUsed &&
            Bot.MonsterZone.Concat(Enemy.MonsterZone).Count(
                card => card != null && card.IsAttack() && !card.HasType(CardType.Link)) == 0 &&
            Bot.HasInMonstersZone(CardId.BorrelswordDragon, true);
        bool summon = summonForBorrelsword ||
            Bot.HasInMonstersZone(CardId.KnightmareUnicorn) ||
            (Bot.HasInMonstersZone(CardId.CrystronHalqifibrax) &&
                Bot.HasInMonstersZone(CardId.Linkuriboh));
        if (summon)
        {
            GlowUpBulbEffectUsed = true;
            AI.SelectPosition(summonForBorrelsword ?
                CardPosition.FaceUpAttack : CardPosition.FaceUpDefence);
            return true;
        }
        return false;
    }
}
