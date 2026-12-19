namespace WindBot.Game.AI.Decks;

public partial class SkyStrikerExecutor
{
    private bool SharkCannonEffect()
    {
        if (Util.ChainContainsCard(CardId.SharkCannon))
            return false;

        List<ClientCard> targets = Enemy.GetGraveyardMonsters()
            .OrderByDescending(card => card.Attack)
            .ToList();

        ClientCard chainTarget = FindSharkCannonChainTarget(targets);
        if (chainTarget != null)
            return SelectSharkCannonTarget(chainTarget, banishOnly: true);
        if (Duel.CurrentChain.Count != 0 || Duel.Player != 0 || Duel.Phase != DuelPhase.Main1 ||
            !EmptyMainMonsterZone() || !HaveThreeSpellsInGrave())
            return false;

        if (Bot.HasInMonstersZone(CardId.BorrelswordDragon, true) && !BorrelswordPositionEffectUsed)
        {
            var attackTarget = targets.FirstOrDefault(c => c.IsCanRevive() && IsBorrelswordTargetableMonster(c));
            if (attackTarget != null)
            {
                SelectSharkCannonTarget(attackTarget, banishOnly: false);
                AI.SelectPosition(CardPosition.FaceUpAttack);
                return true;
            }
        }

        if (Bot.HasInMonstersZone(CardId.TopologicBomberDragon, true) && !ShouldTriggerTopologic())
            return false;
        var target = targets.FirstOrDefault(ShouldReviveWithSharkCannon);
        return target != null && SelectSharkCannonTarget(target, banishOnly: false);
    }

    private ClientCard FindSharkCannonChainTarget(List<ClientCard> targets)
    {
        if (Duel.CurrentChainInfo.LastOrDefault() is not { ActivatePlayer: 1 } chain)
            return null;
        return targets.FirstOrDefault(chain.Targets.Contains) ??
            (chain.HasLocation(CardLocation.Grave) && targets.Contains(chain.RelatedCard) ? chain.RelatedCard : null);
    }

    private bool SelectSharkCannonTarget(ClientCard target, bool banishOnly)
    {
        SharkCannonBanishOnly = banishOnly;
        SharkCannonTarget = target;
        AI.SelectCard(target);
        return true;
    }

    private bool ShouldReviveWithSharkCannon(ClientCard target)
    {
        if (target == null || !target.IsCanRevive())
            return false;
        if (Bot.HasInMonstersZone(CardId.BorrelswordDragon, true) &&
            !BorrelswordPositionEffectUsed && IsBorrelswordTargetableMonster(target))
            return true;
        return CanImmediatelyUseControlledMonster(target, false);
    }
}
