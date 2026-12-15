namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool CanImmediatelyUseControlledMonster(ClientCard target, bool canAttack)
    {
        if (target == null || target.Controller != 1 || !HaveThreeSpellsInGrave() || Duel.Phase == DuelPhase.End)
            return false;
        if (Duel.Player == 1)
            return true;

        if (CanUseForSkyStrikerLink(target))
            return true;
        var monsters = Bot.GetMonsters().Where(c => c.IsFaceup() && !c.IsCode(CardId.BorrelswordDragon)).ToList();
        return CanUseForKnightmare(target, monsters) || canAttack && target.Attack >= 2000 ||
            CanUseForBorrelsword(target, monsters);
    }

    private bool CanUseForSkyStrikerLink(ClientCard target)
    {
        if (!target.IsCode(CardId.Raye, CardId.Kagari, CardId.Shizuku, CardId.Hayate))
            return false;
        return !target.IsCode(CardId.Kagari) && !KagariSummoned && Bot.HasInExtra(CardId.Kagari) ||
               !target.IsCode(CardId.Hayate) && !HayateSummoned && Bot.HasInExtra(CardId.Hayate);
    }

    private bool CanUseForKnightmare(ClientCard target, List<ClientCard> monsters)
    {
        var partners = monsters.Where(c => c.Id != target.Id).ToList();
        if (partners.Count == 0)
            return false;
        if (Bot.HasInExtra(CardId.KnightmarePhoenix) && Util.GetProblematicEnemySpell() != null)
            return true;
        if (Bot.HasInExtra(CardId.KnightmareCerberus) &&
            GetProblematicKnightmareCerberusTarget() is { } cerberusTarget && cerberusTarget != target)
            return true;
        if (Bot.HasInHandOrInSpellZone(new[] { CardId.Engage, CardId.HornetDrones, CardId.Afterburners,
                CardId.JammingWaves, CardId.SharkCannon }) &&
            Bot.HasInExtra(new[] { CardId.KnightmarePhoenix, CardId.KnightmareCerberus }))
            return true;

        static bool IsLinkTwo(ClientCard card) => card.HasType(CardType.Link) && card.LinkCount == 2;
        return Bot.HasInExtra(CardId.KnightmareUnicorn) && Util.GetProblematicEnemyCard(0, true) != null &&
            (IsLinkTwo(target) || partners.Any(IsLinkTwo) || partners.Select(c => c.Id).Distinct().Count() >= 2);
    }

    private bool CanUseForBorrelsword(ClientCard target, List<ClientCard> monsters)
    {
        if (!Bot.HasInExtra(CardId.BorrelswordDragon) || !target.HasType(CardType.Effect))
            return false;
        var candidates = monsters.Where(c => c.HasType(CardType.Effect)).Append(target).ToList();
        return Util.GetLinkMaterials(candidates, 4, 3).Any(group => group.Contains(target));
    }
}
