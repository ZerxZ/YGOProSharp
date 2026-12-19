namespace WindBot.Game.AI.Decks;

public partial class DarkMagicianExecutor
{
    public override void OnNewPhase()
    {
        plan_C = HasProtectedThreat(includeDefense: false);
        ApprenticeLllusionMagician_count = Bot.GetMonsters().Count(c => c.IsCode(CardId.ApprenticeLllusionMagician) && c.IsFaceup());
        PlanNormalSummon();
        base.OnNewPhase();
    }

    private void PlanNormalSummon()
    {
        bool spellbook = Bot.HasInHand(CardId.SpellbookMagicianOfProphecy);
        bool rod = Bot.HasInHand(CardId.MagiciansRod);
        bool bell = Bot.HasInHand(CardId.WindwitchGlassBell);
        if (spellbook && rod)
        {
            if ((!bell && Bot.HasInSpellZone(CardId.EternalSoul) && !Bot.HasInHand(CardId.DarkMagician))
                || Bot.HasInHand(CardId.SpellbookOfKnowledge) || Bot.HasInHand(CardId.WonderWand))
                Rod_summon = true;
            else Spellbook_summon = true;
        }
        else if (bell && (spellbook || rod))
        {
            if (plan_A) Rod_summon = true;
            else GlassBell_summon = true;
        }
        else
        {
            Spellbook_summon = true;
            Rod_summon = true;
            GlassBell_summon = true;
        }
    }

    private bool HasProtectedThreat(bool includeDefense) =>
        Enemy.GetMonsters().Any(c => c.IsShouldNotBeTarget() && (c.Attack > 2500 || (includeDefense && c.Defense > 2500)))
        && !Bot.HasInHandOrHasInMonstersZone(CardId.ApprenticeLllusionMagician);

    public override void OnNewTurn()
    {
        CrystalWingSynchroDragon_used = false;
        Secret_used = false;
        maxxc_used = false;
        lockbird_used = false;
        ghost_used = false;
        WindwitchGlassBelleff_used = false;
        Spellbook_summon = false;
        Rod_summon = false;
        GlassBell_summon = false;
        magician_sp = false;
        big_attack = false;
        big_attack_used = false;
        soul_used = false;
        base.OnNewTurn();
    }

    public override bool OnSelectHand()
    {
        return true;
    }

    public override void OnChaining(int player, ClientCard card)
    {
        base.OnChaining(player, card);
    }

    public override void OnChainEnd()
    {
        if (Util.ChainContainsCard(CardId.MaxxC)) maxxc_used = true;

        int maxxC = Enemy.Graveyard.Count(c => c.IsCode(CardId.MaxxC));
        int lockBird = Enemy.Graveyard.Count(c => c.IsCode(CardId.LockBird));
        int ghost = Enemy.Graveyard.Count(c => c.IsCode(CardId.Ghost));
        // 仅用对方公开墓地的数量变化判断未显示卡号的连锁。
        if ((Duel.CurrentChain.Count >= 1 && Util.GetLastChainCard().Id == 0)
            || (Duel.CurrentChain.Count == 2 && !Util.ChainContainPlayer(0) && Duel.CurrentChain[0].Id == 0))
        {
            maxxc_used |= maxxC != maxxc_done;
            lockbird_used |= lockBird != lockbird_done;
            ghost_used |= ghost != ghost_done;
            if (ghost_used && Util.ChainContainsCard(CardId.WindwitchGlassBell))
                AI.SelectCard(CardId.WindwitchIceBell);
        }
        plan_C |= HasProtectedThreat(includeDefense: true);
        maxxc_done = maxxC;
        lockbird_done = lockBird;
        ghost_done = ghost;
        base.OnChainEnd();
    }
}
