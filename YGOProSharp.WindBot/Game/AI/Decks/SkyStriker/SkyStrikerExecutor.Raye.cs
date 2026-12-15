namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool RayeSummon()
    {
        return Bot.GetMonstersExtraZoneCount() == 0 ||
            (Enemy.GetMonsterCount() == 0 && Duel.Phase == DuelPhase.Main1);
    }

    private bool HasAvailableRayeExtraDeckTarget()
    {
        return (!KagariSummoned && Bot.HasInExtra(CardId.Kagari)) ||
            (!ShizukuSummoned && Bot.HasInExtra(CardId.Shizuku)) ||
            (!HayateSummoned && Bot.HasInExtra(CardId.Hayate));
    }

    private bool RayeEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card))
            return false;
        if (Card.Location == CardLocation.Grave)
        {
            if (RayeGraveEffectUsed)
                return false;
            RayeGraveEffectUsed = true;
            AI.SelectPosition(Duel.Player == 0 ? CardPosition.FaceUpAttack : CardPosition.FaceUpDefence);
            return true;
        }
        bool shouldTag = Util.IsChainTarget(Card) ||
            Card == Bot.BattlingMonster && Duel.Player == 1 ||
            Duel.Player == 0 && Duel.Phase == DuelPhase.Main2;

        if (Duel.Player == 0 && Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2 && Card.Attacked)
        {
            if (Bot.HasInMonstersZone(CardId.BorrelswordDragon, true) &&
                !BorrelswordPositionEffectUsed)
                return false;
            shouldTag = true;
        }

        if (!shouldTag)
            return false;
        RayeSelectTarget();
        return true;
    }

    private void RayeSelectTarget()
    {
        if (Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2 &&
            Bot.HasInMonstersZone(CardId.BorrelswordDragon, true) && !ShizukuSummoned)
        {
            AI.SelectCard(CardId.Shizuku, CardId.Kagari, CardId.Hayate);
            return;
        }

        if (!KagariSummoned && Bot.HasInGraveyard(new[]
        {
            CardId.Engage,
            CardId.HornetDrones,
            CardId.WidowAnchor,
            CardId.Afterburners,
            CardId.JammingWaves
        }))
            AI.SelectCard(CardId.Kagari, CardId.Shizuku, CardId.Hayate);
        else
            AI.SelectCard(CardId.Shizuku, CardId.Kagari, CardId.Hayate);
    }
}
