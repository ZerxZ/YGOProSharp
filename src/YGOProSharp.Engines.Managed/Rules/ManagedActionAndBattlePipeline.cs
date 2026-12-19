using System.Buffers.Binary;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Engines.Managed.State;

namespace YGOProSharp.Engines.Managed.Rules;

/// <summary>
/// 托管微内核主要阶段行动与战斗阶段结算管线（Layer 2: Rules）。
/// 负责通常召唤/里侧盖放、表示形式变更、起动效果发动入口、攻击宣言及伤害步骤结算。
/// </summary>
internal sealed class ManagedActionAndBattlePipeline(ManagedDuelRulesEngine rules)
{
    private readonly ManagedBattleResolver _battle = new(rules);
    public void OpenIdlePrompt()
    {
        byte tp = rules.State.TurnPlayer;
        ManagedPlayerState player = rules.State.Players[tp];

        var summonable = new List<ManagedCardInstance>();
        var spsummonable = new List<ManagedCardInstance>();
        var reposable = new List<ManagedCardInstance>();
        var msetable = new List<ManagedCardInstance>();
        var ssetable = new List<ManagedCardInstance>();
        var activatable = new List<ManagedEffectInstance>();

        bool hasFreeMonsterZone = player.FindFirstFreeMainMonsterZone() >= 0;
        bool hasFreeSpellZone = player.FindFirstFreeSpellZone() >= 0;
        int ownMonsterCount = CountOwnMonsters(player);

        foreach (ManagedCardInstance card in player.Hand)
        {
            if (card.IsMonster && player.NormalSummonsRemaining > 0)
            {
                int reqTributes = GetRequiredTributes(card);
                bool canSummon = (reqTributes == 0 && hasFreeMonsterZone)
                    || (reqTributes > 0 && ownMonsterCount >= reqTributes);
                if (canSummon)
                {
                    summonable.Add(card);
                    msetable.Add(card);
                }
            }

            if ((card.IsSpell || card.IsTrap) && hasFreeSpellZone)
            {
                ssetable.Add(card);
            }

            CollectIdleActivatableEffects(card, tp, activatable, hasFreeSpellZone);
        }

        for (int i = 0; i < player.MonsterZones.Length; i++)
        {
            if (player.MonsterZones[i] is not ManagedCardInstance monster)
            {
                continue;
            }

            if (monster.TurnSummoned < rules.State.TurnNumber && !monster.PositionChangedThisTurn && !monster.AttackedThisTurn && (monster.Data.Type & OcgConstants.TypeLink) == 0)
            {
                reposable.Add(monster);
            }

            CollectIdleActivatableEffects(monster, tp, activatable, hasFreeSpellZone);
        }

        for (int i = 0; i < player.SpellZones.Length; i++)
        {
            if (player.SpellZones[i] is ManagedCardInstance st)
            {
                CollectIdleActivatableEffects(st, tp, activatable, hasFreeSpellZone);
            }
        }

        foreach (ManagedCardInstance gy in player.Grave)
        {
            CollectIdleActivatableEffects(gy, tp, activatable, hasFreeSpellZone);
        }

        bool canEnterBp = rules.State.CurrentPhase == OcgConstants.PhaseMain1 && rules.State.TurnNumber > 1;
        bool canEndTurn = true;
        bool canShuffle = player.Hand.Count > 1;

        rules.SetPendingPrompt(
            new PendingIdleCmdPrompt(tp, summonable, spsummonable, reposable, msetable, ssetable, activatable, canEnterBp, canEndTurn),
            new SelectIdleCmdPromptEvent(tp, summonable, spsummonable, reposable, msetable, ssetable, activatable, canEnterBp, canEndTurn, canShuffle));
    }

    public void OpenBattlePrompt()
    {
        byte tp = rules.State.TurnPlayer;
        ManagedPlayerState player = rules.State.Players[tp];
        ManagedPlayerState opponent = rules.State.Players[1 - tp];

        bool oppHasMonster = HasAnyMonsterOnField(opponent);
        var activatable = new List<ManagedEffectInstance>();
        var attackable = new List<(ManagedCardInstance Card, bool CanDirectAttack)>();

        for (int i = 0; i < player.MonsterZones.Length; i++)
        {
            if (player.MonsterZones[i] is not ManagedCardInstance m)
            {
                continue;
            }

            if (m.Position == OcgConstants.PosFaceUpAttack && !m.AttackedThisTurn)
            {
                attackable.Add((m, CanDirectAttack: !oppHasMonster));
            }
        }

        rules.SetPendingPrompt(
            new PendingBattleCmdPrompt(tp, activatable, attackable, CanEnterMain2: true, CanEndTurn: true),
            new SelectBattleCmdPromptEvent(tp, activatable, attackable, CanEnterMain2: true, CanEndTurn: true));
    }

    public bool TryHandleIdleResponse(PendingIdleCmdPrompt prompt, ReadOnlySpan<byte> response)
    {
        if (response.Length < 4)
        {
            return false;
        }

        uint raw = BinaryPrimitives.ReadUInt32LittleEndian(response[..4]);
        int actionType = (int)(raw & 0xFFFFu);
        int index = (int)(raw >> 16);

        switch (actionType)
        {
            case 0: // Normal Summon (supports 0 / 1 / 2 tributes)
                if ((uint)index >= (uint)prompt.Summonable.Count) return false;
                rules.ClearPendingPrompt();
                BeginNormalSummonOrSet(prompt.WaitingPlayer, prompt.Summonable[index], OcgConstants.PosFaceUpAttack);
                return true;

            case 2: // Change Battle Position
                if ((uint)index >= (uint)prompt.Reposable.Count) return false;
                rules.ClearPendingPrompt();
                ManagedCardInstance reposCard = prompt.Reposable[index];
                reposCard.PositionChangedThisTurn = true;
                byte nextPos = reposCard.Position == OcgConstants.PosFaceUpAttack
                    ? OcgConstants.PosFaceUpDefense
                    : OcgConstants.PosFaceUpAttack;
                rules.ChangePosition(reposCard, nextPos);
                return true;

            case 3: // Monster Set (supports 0 / 1 / 2 tributes)
                if ((uint)index >= (uint)prompt.MonsterSetable.Count) return false;
                rules.ClearPendingPrompt();
                BeginNormalSummonOrSet(prompt.WaitingPlayer, prompt.MonsterSetable[index], OcgConstants.PosFaceDownDefense);
                return true;

            case 4: // Spell/Trap Set
                if ((uint)index >= (uint)prompt.SpellSetable.Count) return false;
                rules.ClearPendingPrompt();
                BeginZonePlacement(prompt.WaitingPlayer, prompt.SpellSetable[index], OcgConstants.LocationSpellZone, OcgConstants.PosFaceDownDefense, isNormalSummon: false);
                return true;

            case 5: // Activate Effect
                if ((uint)index >= (uint)prompt.Activatable.Count) return false;
                rules.ClearPendingPrompt();
                rules.Chains.BeginActivation(prompt.Activatable[index], prompt.WaitingPlayer, triggerEvent: null);
                return true;

            case 6: // Enter Battle Phase
                if (!prompt.CanEnterBattlePhase) return false;
                rules.ClearPendingPrompt();
                rules.TransitionPhase(OcgConstants.PhaseBattleStart);
                return true;

            case 7: // End Turn
                if (!prompt.CanEndTurn) return false;
                rules.ClearPendingPrompt();
                rules.EndTurnAndStartNext();
                return true;

            default:
                return false;
        }
    }

    public bool TryHandlePlaceResponse(PendingPlaceSelectionPrompt prompt, ReadOnlySpan<byte> response)
    {
        if (response.Length < 3)
        {
            return false;
        }

        byte targetPlayer = response[0];
        byte targetLocation = response[1];
        byte targetSequence = response[2];

        if (targetPlayer != prompt.WaitingPlayer || targetLocation != prompt.TargetLocation || targetSequence >= 5)
        {
            return false;
        }

        int maskBit = targetLocation == OcgConstants.LocationMonsterZone ? targetSequence : 8 + targetSequence;
        if ((prompt.UnavailableZoneMask & (1u << maskBit)) != 0)
        {
            return false;
        }

        rules.ClearPendingPrompt();
        CompleteZonePlacement(prompt.WaitingPlayer, prompt.Card, targetLocation, targetSequence, prompt.TargetPosition, prompt.IsNormalSummon);
        return true;
    }

    public bool TryHandleTributeResponse(PendingTributeSelectionPrompt prompt, ReadOnlySpan<byte> response, DuelWireFormat wireFormat)
    {
        if (!ManagedScriptPromptCoordinator.TryParseCardSelectionIndices(
                response, wireFormat, cancelable: true, prompt.RequiredTributes, prompt.RequiredTributes, prompt.Candidates.Count, out int[]? chosen))
        {
            return false;
        }

        rules.ClearPendingPrompt();
        if (chosen is null || chosen.Length == 0)
        {
            return true; // 玩家取消上级召唤，回到主要阶段询问
        }

        foreach (int idx in chosen)
        {
            ManagedCardInstance tributed = prompt.Candidates[idx];
            rules.MoveCard(tributed, tributed.Owner, OcgConstants.LocationGrave, 0, OcgConstants.PosFaceUp, OcgConstants.ReasonRelease | OcgConstants.ReasonSummon);
        }

        BeginZonePlacement(prompt.WaitingPlayer, prompt.SummoningCard, OcgConstants.LocationMonsterZone, prompt.TargetPosition, isNormalSummon: true);
        return true;
    }

    public bool TryHandleBattleResponse(PendingBattleCmdPrompt prompt, ReadOnlySpan<byte> response)
    {
        if (response.Length < 4)
        {
            return false;
        }

        uint raw = BinaryPrimitives.ReadUInt32LittleEndian(response[..4]);
        int actionType = (int)(raw & 0xFFFFu);
        int index = (int)(raw >> 16);

        switch (actionType)
        {
            case 0: // Activate Quick Effect in Battle Step
                if ((uint)index >= (uint)prompt.Activatable.Count) return false;
                rules.ClearPendingPrompt();
                rules.Chains.BeginActivation(prompt.Activatable[index], prompt.WaitingPlayer, triggerEvent: null);
                return true;

            case 1: // Declare Attack
                if ((uint)index >= (uint)prompt.Attackable.Count) return false;
                rules.ClearPendingPrompt();
                _battle.BeginAttackDeclaration(prompt.WaitingPlayer, prompt.Attackable[index].Card);
                return true;

            case 2: // Enter Main Phase 2
                if (!prompt.CanEnterMain2) return false;
                rules.ClearPendingPrompt();
                rules.TransitionPhase(OcgConstants.PhaseMain2);
                return true;

            case 3: // End Turn
                if (!prompt.CanEndTurn) return false;
                rules.ClearPendingPrompt();
                rules.EndTurnAndStartNext();
                return true;

            default:
                return false;
        }
    }

    public bool TryHandleAttackTargetResponse(PendingAttackTargetPrompt prompt, ReadOnlySpan<byte> response, DuelWireFormat wireFormat)
    {
        if (!ManagedScriptPromptCoordinator.TryParseCardSelectionIndices(response, wireFormat, cancelable: true, minCount: 1, maxCount: 1, prompt.Candidates.Count, out int[]? chosen))
        {
            return false;
        }

        rules.ClearPendingPrompt();
        if (chosen is null || chosen.Length == 0)
        {
            return true; // 取消本次攻击宣言，回到战斗步骤询问
        }

        _battle.ResolveAttack(prompt.Attacker, prompt.Candidates[chosen[0]]);
        return true;
    }

    private void BeginNormalSummonOrSet(byte player, ManagedCardInstance card, byte targetPosition)
    {
        int reqTributes = GetRequiredTributes(card);
        if (reqTributes <= 0)
        {
            BeginZonePlacement(player, card, OcgConstants.LocationMonsterZone, targetPosition, isNormalSummon: true);
            return;
        }

        ManagedPlayerState ps = rules.State.Players[player];
        var candidates = new List<ManagedCardInstance>();
        for (int i = 0; i < ps.MonsterZones.Length; i++)
        {
            if (ps.MonsterZones[i] is ManagedCardInstance m)
            {
                candidates.Add(m);
            }
        }

        rules.SetPendingPrompt(
            new PendingTributeSelectionPrompt(player, card, targetPosition, reqTributes, candidates),
            new SelectTributePromptEvent(player, Cancelable: true, reqTributes, reqTributes, candidates));
    }

    private static int GetRequiredTributes(ManagedCardInstance card)
    {
        if ((card.Data.Type & (OcgConstants.TypeFusion | OcgConstants.TypeSynchro | OcgConstants.TypeXyz | OcgConstants.TypeLink | OcgConstants.TypeRitual)) != 0)
        {
            return -1;
        }

        return card.Data.Level switch
        {
            >= 1 and <= 4 => 0,
            5 or 6 => 1,
            >= 7 => 2,
            _ => -1,
        };
    }

    private static int CountOwnMonsters(ManagedPlayerState player)
    {
        int count = 0;
        for (int i = 0; i < player.MonsterZones.Length; i++)
        {
            if (player.MonsterZones[i] is not null) count++;
        }

        return count;
    }

    private void BeginZonePlacement(byte player, ManagedCardInstance card, byte location, byte position, bool isNormalSummon)
    {
        ManagedPlayerState ps = rules.State.Players[player];
        uint unavailableMask = location == OcgConstants.LocationMonsterZone
            ? (~0x1Fu) | ps.GetOccupiedMonsterMask()
            : (~0x1F00u) | (ps.GetOccupiedSpellMask() << 8);

        rules.SetPendingPrompt(
            new PendingPlaceSelectionPrompt(player, card, location, position, isNormalSummon, unavailableMask),
            new SelectPlacePromptEvent(player, Count: 1, unavailableMask));
    }

    private void CompleteZonePlacement(byte player, ManagedCardInstance card, byte location, int sequence, byte position, bool isNormalSummon)
    {
        if (isNormalSummon)
        {
            rules.State.Players[player].NormalSummonsRemaining = Math.Max(0, rules.State.Players[player].NormalSummonsRemaining - 1);
            card.TurnSummoned = rules.State.TurnNumber;
        }

        rules.MoveCard(card, player, location, sequence, position, isNormalSummon ? OcgConstants.ReasonSummon : OcgConstants.ReasonRule);

        if (isNormalSummon && position == OcgConstants.PosFaceUpAttack)
        {
            rules.Emit(new CardSummoningDomainEvent(card.PrintedCode, card.SnapshotLocation()));
            rules.Emit(new CardSummonedDomainEvent());
            rules.RaiseEvent(OcgConstants.EventSummonSuccess, [card], player, OcgConstants.ReasonSummon, player);
        }
        else if ((position & OcgConstants.PosFaceDown) != 0)
        {
            rules.Emit(new CardSetDomainEvent(card.PrintedCode, card.SnapshotLocation()));
        }
    }

    private void CollectIdleActivatableEffects(
        ManagedCardInstance card,
        byte player,
        List<ManagedEffectInstance> output,
        bool hasFreeSpellZone)
    {
        foreach (ManagedEffectInstance eff in card.Effects)
        {
            bool isIgnition = (eff.EffectType & OcgConstants.EffectTypeIgnition) != 0;
            bool isSpellActivate = (eff.EffectType & OcgConstants.EffectTypeActivate) != 0
                && card.IsSpell
                && (card.Location == OcgConstants.LocationSpellZone || (card.Location == OcgConstants.LocationHand && hasFreeSpellZone));

            if ((isIgnition || isSpellActivate) && rules.Chains.CheckEffectActivatable(eff, player, triggerEvent: null))
            {
                output.Add(eff);
            }
        }
    }

    private static bool HasAnyMonsterOnField(ManagedPlayerState player)
    {
        for (int i = 0; i < player.MonsterZones.Length; i++)
        {
            if (player.MonsterZones[i] is not null)
            {
                return true;
            }
        }

        return false;
    }
}
