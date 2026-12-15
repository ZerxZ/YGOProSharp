using WindBot.Game.AI.Decks.Yubel;

namespace WindBot.Game.AI.Decks;

public partial class YubelExecutor
{
    private bool ActivateChamber()
    {
        if (Bot.HasInGraveyard(CardId.UNCHAINED_SOUL_OF_RAGE))
        {
            AI.SelectCard(CardId.UNCHAINED_SOUL_OF_RAGE);
            return true;
        }
        return false;
    }

    private bool ActRageQuickLink()
    {
        if (Card.Location != CardLocation.MonsterZone) return false;

        if (Duel.Player != 1 || !CanRespondToLastChain()) return false;
        if (Duel.Phase < DuelPhase.Main1 || Duel.Phase > DuelPhase.Main2) return false;
        if (!Bot.HasInExtra(CardId.SP_LITTLE_KNIGHT) && !(Bot.HasInExtra(CardId.GORGONOFZIL) && HasFreeEMZ()))
            return false;

        var target = GetBestEnemyMonster(onlyFaceup: true, canBeTarget: true);
        if (target == null) return false;

        AI.SelectCard(target);
        return true;
    }

    private bool ActSharvara()
    {
        if (Duel.Player == 1) return false;
        if (_throne.IsActive) return false;
        if (Card.Location != CardLocation.Hand) return false;
        if (Bot.HasInMonstersZone(CardId.SPIRIT_OF_YUBEL))
        {
            AI.SelectCard(CardId.SPIRIT_OF_YUBEL);
            return true;
        }
        else if (Bot.HasInMonstersZone(CardId.YUBEL))
        {
            AI.SelectCard(CardId.YUBEL);
            return true;
        }

        return false;
    }

    private bool ActSharvaraGY() => Card.Location == CardLocation.Grave;

    private bool ActivateYamaInGrave()
    {
        if (Card.Location != CardLocation.Grave) return false;
        if (Bot.HasInGraveyard(CardId.SPIRIT_OF_YUBEL)) return false;
        AI.SelectCard(CardId.SPIRIT_OF_YUBEL);
        AI.SelectYesNo(false);
        return true;
    }

    private bool ActivateYama()
    {
        if (!Bot.HasInDeck(CardId.SHARVARA)) return false;
        AI.SelectCard(CardId.SHARVARA);
        return true;
    }

    private bool SummonYama() => SelectLinkPair();

    private bool SummonRage() =>
        Bot.HasInMonstersZone(CardId.UNCHAINED_LORD_OF_YAMA, notDisabled: true) && SelectLinkPair(keepYama: true);

    private bool HasFreeEMZ() => Bot.MonsterZone[5] == null || Bot.MonsterZone[6] == null;

    private bool SummonAbomination()
    {
        if (!Bot.HasInExtra(CardId.UNCHAINDEDABOMINATION)) return false;

        var mons = Bot.GetFaceupMonsters();
        var yama = mons.FirstOrDefault(m => m != null && m.Id == CardId.UNCHAINED_LORD_OF_YAMA);
        var rage = mons.FirstOrDefault(m => m != null && m.Id == CardId.UNCHAINED_SOUL_OF_RAGE);
        var yubel = mons.FirstOrDefault(m => m != null && m.Id == CardId.YUBEL);
        var terror = mons.FirstOrDefault(m => m != null && m.Id == CardId.YUBEL_TERROR_INCARNATE);

        if (yama != null && rage != null && IsInEMZ(yama))
        {
            AI.SelectMaterials(new[] { yama, rage });
            return true;
        }

        if (rage != null && yubel != null && terror != null && IsInEMZ(rage))
        {
            AI.SelectMaterials(new[] { rage, yubel, terror });
            return true;
        }

        var firstLink = rage ?? yama ?? mons.Where(m => m.HasType(CardType.Link)).MaxBy(m => m.LinkCount);
        if (firstLink == null) return false;

        var pool = mons.Where(m => m != firstLink && !YubelMaterials.IsReserved(m.Id))
            .OrderBy(YubelMaterials.Cost).ToList();
        pool.Insert(0, firstLink);
        var pick = Util.GetLinkMaterials(pool, 4, 2, 4).FirstOrDefault(group => group.Contains(firstLink));
        if (pick == null) return false;
        AI.SelectMaterials(pick);
        return true;
    }

    private bool IsInEMZ(ClientCard card) => Bot.MonsterZone[5] == card || Bot.MonsterZone[6] == card;

    public bool UnchainedAbominationActivate()
    {
        if (CheckWhetherNegated()) return false;
        var targets = GetNormalEnemyTargetList(true, true, CardType.Monster);
        if (targets.Count == 0) return false;
        AI.SelectCard(targets);
        return true;
    }
}
