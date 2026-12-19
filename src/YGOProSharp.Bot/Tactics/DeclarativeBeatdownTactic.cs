using System.Buffers.Binary;
using YGOProSharp.Bot.Client;
using YGOProSharp.Contracts.Cards;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Protocol.FogOfWar;
using YGOProSharp.Protocol.Prompts;
using YGOProSharp.Protocol.Wire;

namespace YGOProSharp.Bot.Tactics;

/// <summary>
/// 纯函数声明式节拍攻防战术（含 2v2 Tag 搭档保护策略）。
/// 完全基于 SeatProtocolClient 接收的合法脱敏询问与 CardCatalogSnapshot 公开属性打分，
/// 绝不读取对手暗牌、绝不依赖主卡组物理下标、绝无过程式 Decks/*.cs 遗产逻辑。
/// </summary>
public sealed class DeclarativeBeatdownTactic : IDeckTactic
{
    public string TacticId => "declarative-beatdown-v2";

    public ReadOnlyMemory<byte> DecideResponse(BotDecisionContext context, ReadOnlySpan<byte> legalPromptPayload)
    {
        DuelMessageId msgId = context.MessageId != default ? context.MessageId : (DuelMessageId)context.Ticket.PromptType;
        CardCatalogSnapshot catalog = context.Catalog ?? CardCatalogSnapshot.Empty;

        if (msgId == DuelMessageId.SelectCard)
        {
            return DecideCardSelection(context, legalPromptPayload, catalog);
        }

        if (msgId == DuelMessageId.SelectTribute)
        {
            return DecideTributeSelection(context, legalPromptPayload, catalog);
        }

        DuelPrompt prompt = DuelPromptDecoder.Decode(msgId, legalPromptPayload, context.WireFormat);
        return prompt switch
        {
            IdleCmdPrompt idle => DecideIdle(context, idle, catalog),
            BattleCmdPrompt battle => DecideBattle(battle, catalog),
            ChainPrompt chain => DecideChain(context, chain, catalog),
            EffectYesNoPrompt => EffectYesNoPrompt.BuildResponse(accept: !context.IsPartnerProtectedTurn || context.OwnTeamLifePoints <= 2000),
            YesNoPrompt => YesNoPrompt.BuildResponse(accept: true),
            OptionPrompt => OptionPrompt.BuildResponse(0),
            PlacePrompt place => DecidePlace(place),
            PositionPrompt pos => DecidePosition(pos),
            RockPaperScissorsPrompt => RockPaperScissorsPrompt.BuildResponse(2),
            _ => BitConverter.GetBytes(-1),
        };
    }

    private static byte[] DecideIdle(BotDecisionContext ctx, IdleCmdPrompt idle, CardCatalogSnapshot catalog)
    {
        if (idle.SpecialSummonable.Count > 0)
        {
            int bestIdx = PickHighestAttackIndex(idle.SpecialSummonable, catalog);
            return IdleCmdPrompt.BuildResponse(actionType: 1, index: bestIdx);
        }

        if (idle.Summonable.Count > 0)
        {
            int bestIdx = PickHighestAttackIndex(idle.Summonable, catalog);
            return IdleCmdPrompt.BuildResponse(actionType: 0, index: bestIdx);
        }

        if (idle.Activatable.Count > 0)
        {
            return IdleCmdPrompt.BuildResponse(actionType: 5, index: 0);
        }

        if (idle.CanEnterBattlePhase && HasAttackReadyMonster(ctx))
        {
            return IdleCmdPrompt.BuildResponse(actionType: 6, index: 0);
        }

        if (idle.SpellSettable.Count > 0 && !ctx.IsPartnerProtectedTurn)
        {
            return IdleCmdPrompt.BuildResponse(actionType: 4, index: 0);
        }

        if (idle.CanEndTurn)
        {
            return IdleCmdPrompt.BuildResponse(actionType: 7, index: 0);
        }

        return IdleCmdPrompt.BuildResponse(actionType: 7, index: 0);
    }

    private static byte[] DecideBattle(BattleCmdPrompt battle, CardCatalogSnapshot catalog)
    {
        if (battle.Attackable.Count > 0)
        {
            int bestIdx = 0;
            int bestScore = int.MinValue;
            for (int i = 0; i < battle.Attackable.Count; i++)
            {
                BattleActionEntry entry = battle.Attackable[i];
                int atk = catalog.TryGetCard(entry.Code)?.Attack ?? 1000;
                int score = (entry.CanDirectAttack ? 100_000 : 0) + atk;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestIdx = i;
                }
            }

            return BattleCmdPrompt.BuildResponse(actionType: 1, index: bestIdx);
        }

        if (battle.Activatable.Count > 0)
        {
            return BattleCmdPrompt.BuildResponse(actionType: 0, index: 0);
        }

        return battle.CanEndTurn
            ? BattleCmdPrompt.BuildResponse(actionType: 3, index: 0)
            : BattleCmdPrompt.BuildResponse(actionType: 2, index: 0);
    }

    private static byte[] DecideChain(BotDecisionContext ctx, ChainPrompt chain, CardCatalogSnapshot catalog)
    {
        if (chain.Options.Count == 0)
        {
            return ChainPrompt.BuildCancelResponse();
        }

        // 2v2 搭档保护回合中，非强制连锁不随意打断或顶掉搭档节拍
        if (ctx.IsPartnerProtectedTurn && !chain.HasForced)
        {
            return ChainPrompt.BuildCancelResponse();
        }

        int bestIdx = 0;
        int bestAtk = int.MinValue;
        for (int i = 0; i < chain.Options.Count; i++)
        {
            int score = catalog.TryGetCard(chain.Options[i].Code)?.Attack ?? 0;
            if (chain.Options[i].IsForced) score += 1_000_000;
            if (score > bestAtk)
            {
                bestAtk = score;
                bestIdx = i;
            }
        }

        return ChainPrompt.BuildSelectResponse(bestIdx);
    }

    private static byte[] DecideCardSelection(BotDecisionContext ctx, ReadOnlySpan<byte> payload, CardCatalogSnapshot catalog)
    {
        EphemeralCardSelectionPrompt sel = EphemeralCardSelectionPrompt.DecodeSelectCard(payload, ctx.WireFormat);
        int needed = Math.Min(sel.MinCount, sel.Candidates.Count);
        if (needed == 0)
        {
            return sel.Cancelable ? sel.BuildCancelResponse() : sel.BuildResponse(ctx.WireFormat, []);
        }

        // 仅依据 EphemeralOptionIndex 与公开卡面属性评分；2v2 搭档保护时避免无故选己方高攻/盖牌卡
        var ranked = sel.Candidates
            .Select(c => (c.EphemeralOptionIndex, Score: ScoreCardCandidate(c, ctx, catalog)))
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.EphemeralOptionIndex)
            .Take(needed)
            .Select(x => x.EphemeralOptionIndex)
            .ToArray();

        return sel.BuildResponse(ctx.WireFormat, ranked);
    }

    private static byte[] DecideTributeSelection(BotDecisionContext ctx, ReadOnlySpan<byte> payload, CardCatalogSnapshot catalog)
    {
        EphemeralCardSelectionPrompt sel = EphemeralCardSelectionPrompt.DecodeSelectCard(payload, ctx.WireFormat);
        int needed = Math.Min(sel.MinCount, sel.Candidates.Count);

        // 解放优先选攻击力最低的己方怪兽，保护高攻主力与 2v2 搭档前场
        int[] engineIndices = sel.Candidates
            .OrderBy(c => (catalog.TryGetCard(c.Code)?.Attack ?? 0) + (ctx.IsPartnerProtectedTurn && c.Controller == ctx.OwnTeamSide ? 500 : 0))
            .ThenBy(c => c.EphemeralOptionIndex)
            .Take(needed)
            .Select(c => sel.ResolveEngineCandidateIndex(c.EphemeralOptionIndex))
            .ToArray();

        if (ctx.WireFormat == DuelWireFormat.ModernTlv)
        {
            byte[] buf = new byte[8 + engineIndices.Length * 4];
            BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(4, 4), (uint)engineIndices.Length);
            for (int i = 0; i < engineIndices.Length; i++)
            {
                BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(8 + i * 4, 4), engineIndices[i]);
            }

            return buf;
        }

        byte[] classic = new byte[1 + engineIndices.Length];
        classic[0] = (byte)engineIndices.Length;
        for (int i = 0; i < engineIndices.Length; i++) classic[1 + i] = (byte)engineIndices[i];
        return classic;
    }

    private static int ScoreCardCandidate(CardSelectionCandidate candidate, BotDecisionContext ctx, CardCatalogSnapshot catalog)
    {
        CardDefinition? def = catalog.TryGetCard(candidate.Code);
        int atk = def?.Attack ?? 1000;
        bool isOwnField = candidate.Controller == ctx.OwnTeamSide &&
            (candidate.Location & (SeatVisibilityContext.LocationMonsterZone | SeatVisibilityContext.LocationSpellZone)) != 0;

        if (ctx.IsPartnerProtectedTurn && isOwnField)
        {
            // 2v2 搭档保护：避免破坏或无谓消耗搭档高攻前场/后场盖牌
            bool isSet = (candidate.Position & SeatVisibilityContext.PositionFaceDownMask) != 0;
            return -(atk + (isSet ? 5000 : 2000));
        }

        bool isEnemyField = candidate.Controller != ctx.OwnTeamSide &&
            (candidate.Location & (SeatVisibilityContext.LocationMonsterZone | SeatVisibilityContext.LocationSpellZone)) != 0;
        return isEnemyField ? 10_000 + atk : atk;
    }

    private static byte[] DecidePlace(PlacePrompt place)
    {
        for (byte slot = 0; slot < 5; slot++)
        {
            if ((place.SelectableFieldMask & (1u << slot)) == 0)
            {
                return PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, SeatVisibilityContext.LocationMonsterZone, slot);
            }
        }

        for (byte slot = 0; slot < 5; slot++)
        {
            if ((place.SelectableFieldMask & (1u << (8 + slot))) == 0)
            {
                return PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, SeatVisibilityContext.LocationSpellZone, slot);
            }
        }

        return PlacePrompt.BuildSinglePlaceResponse(place.WaitingTeamSide, SeatVisibilityContext.LocationMonsterZone, 0);
    }

    private static byte[] DecidePosition(PositionPrompt pos)
    {
        if ((pos.AllowedPositionsMask & 0x01) != 0) return PositionPrompt.BuildResponse(0x01);
        if ((pos.AllowedPositionsMask & 0x04) != 0) return PositionPrompt.BuildResponse(0x04);
        if ((pos.AllowedPositionsMask & 0x08) != 0) return PositionPrompt.BuildResponse(0x08);
        return PositionPrompt.BuildResponse(0x01);
    }

    private static int PickHighestAttackIndex(IReadOnlyList<IdleActionEntry> entries, CardCatalogSnapshot catalog)
    {
        int bestIdx = 0;
        int bestAtk = int.MinValue;
        for (int i = 0; i < entries.Count; i++)
        {
            int atk = catalog.TryGetCard(entries[i].Code)?.Attack ?? 0;
            if (atk > bestAtk)
            {
                bestAtk = atk;
                bestIdx = i;
            }
        }

        return bestIdx;
    }

    private static bool HasAttackReadyMonster(BotDecisionContext ctx)
    {
        if (ctx.Observation is null) return true;
        foreach (VisibleFieldCard card in ctx.Observation.VisibleField)
        {
            if (card.TeamSide == ctx.OwnTeamSide &&
                card.Location == SeatVisibilityContext.LocationMonsterZone &&
                (card.Position & 0x01) != 0)
            {
                return true;
            }
        }

        return false;
    }
}
