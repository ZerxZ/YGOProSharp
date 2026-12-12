using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Core;
using YGOProSharp.EgoOcg.Engine;

namespace YGOProSharp.EgoOcg.Protocol;

/// <summary>
/// 边缘线协议投影器：将核心引擎发射的强类型 <see cref="EgoDuelEvent"/> 无损投影为
/// YGOPro 原始字节流与 EDOPro 分帧流（消费 Roslyn 生成的 <see cref="IEgoWireMessage"/> 结构体）。
/// </summary>
public sealed class EgoWireEventProjector(EgoMessageBuffer buffer)
{
    public void Project(EgoDuelEvent duelEvent)
    {
        switch (duelEvent)
        {
            case EgoTurnStartedEvent e:
                buffer.WriteNewTurn(e.TurnPlayer);
                break;

            // 战斗步骤及战斗阶段结束仍是内部阶段，用于触发和重置效果。
            case EgoPhaseChangedEvent e when e.Phase is not (DuelPhase.BattleStep or DuelPhase.Battle):
                buffer.WriteNewPhase(e.Phase);
                break;

            case EgoDeckShuffledEvent e:
                buffer.WriteShuffleDeck(e.Player);
                break;

            case EgoHandShuffledEvent e:
                buffer.WriteShuffleHand(e.Player, e.HandCards);
                break;

            case EgoExtraShuffledEvent e:
                buffer.WriteShuffleExtra(e.Player, e.ExtraCards);
                break;

            case EgoCardsDrawnEvent e:
                buffer.WriteDraw(e.Player, e.Cards);
                break;

            case EgoCardMovedEvent e:
                buffer.WriteMove(e.Card, e.PreviousInfoLocation, e.CurrentInfoLocation, e.Reason, e.FirstInBatch);
                break;

            case EgoDeckReorderedEvent e:
                buffer.WriteDeckReorder(e);
                break;

            case EgoPositionChangedEvent e:
                buffer.WritePosChange(e.Card, e.PreviousPosition, e.CurrentPosition);
                break;

            case EgoCardSetEvent e:
                buffer.WriteSet(e.Card);
                break;

            case EgoSummonAnnouncedEvent e:
                buffer.WriteSummoning(e.SummonMessage, e.Card);
                break;

            case EgoCardSummonedEvent e:
                if (!e.AlreadyAnnounced)
                    buffer.WriteSummoning(e.SummonMessage, e.Card);
                buffer.WriteEmpty(e.SummonMessage switch
                {
                    GameMessage.SpSummoning => GameMessage.SpSummoned,
                    GameMessage.FlipSummoning => GameMessage.FlipSummoned,
                    _ => GameMessage.Summoned
                });
                break;

            case EgoLifePointsChangedEvent e:
                switch (e.Kind)
                {
                    case EgoLpChangeKind.Damage:
                        buffer.WriteDamage(e.Player, e.Amount, e.Reason);
                        break;
                    case EgoLpChangeKind.Recover:
                        buffer.WriteRecover(e.Player, e.Amount);
                        break;
                    case EgoLpChangeKind.PayCost:
                        buffer.WritePayLpCost(e.Player, e.Amount);
                        break;
                    case EgoLpChangeKind.Set:
                        buffer.WriteLpUpdate(e.Player, e.CurrentLifePoints);
                        break;
                }
                break;

            case EgoChainLinkAddedEvent e:
                buffer.WriteChaining(e.Link);
                break;

            case EgoChainStepEvent e:
                buffer.WriteChainByte(e.StepMessage, (byte)e.ChainNumber);
                break;

            case EgoChainEndedEvent:
                buffer.WriteEmpty(GameMessage.ChainEnd);
                break;

            case EgoAttackAnnouncedEvent e:
                buffer.WriteAttack(e.Attacker, e.Target);
                break;

            case EgoAttackDisabledEvent:
                buffer.WriteEmpty(GameMessage.AttackDisabled);
                break;

            case EgoBattleCalculatedEvent e:
                buffer.WriteBattle(
                    e.Attacker, e.AttackerAttack, e.AttackerDefense, e.AttackerDestroyed,
                    e.Defender, e.DefenderAttack, e.DefenderDefense, e.DefenderDestroyed);
                break;

            case EgoDamageStepEvent e:
                buffer.WriteEmpty(e.IsStart ? GameMessage.DamageStepStart : GameMessage.DamageStepEnd);
                break;

            case EgoHintEvent e:
                buffer.WriteHint(e.HintType, e.Player, e.Data);
                break;

            case EgoConfirmCardsEvent e:
                buffer.WriteConfirmCards(e.Player, e.Cards, e.SkipPanel);
                break;

            case EgoEquipEvent e:
                buffer.WriteEquip(e.EquipCard, e.TargetCard);
                break;

            case EgoBecomeTargetEvent e:
                buffer.WriteBecomeTarget(e.Targets);
                break;

            case EgoTossCoinEvent e:
                buffer.WriteTossCoin(e.Player, e.Results, e.IsDice);
                break;

            case EgoTagSwappedEvent e:
                buffer.WriteTagSwap(e.Player, e.MainDeckCount, e.ExtraCards, e.PendulumCount, e.HandCards, e.TopDeckCode);
                break;

            case EgoPromptIssuedEvent e:
                ProjectPrompt(e.Prompt);
                break;

            case EgoRetryEvent:
                buffer.WriteRetry();
                break;

            case EgoDuelEndedEvent e:
                buffer.WriteWin(e.Winner, e.Reason);
                break;

            case EgoSkillActivatedEvent e:
                // 200 = HINT_SKILL（向旧客户端平滑降级为技能发动提示，不破坏标准线协议帧）
                buffer.WriteHint(200, e.Player, e.WireHintCode);
                break;
        }
    }

    private void ProjectPrompt(EgoPendingPrompt prompt)
    {
        switch (prompt)
        {
            case EgoIdlePrompt idle:
                buffer.WriteSelectIdleCmd(idle);
                break;

            case EgoBattlePrompt battle:
                buffer.WriteSelectBattleCmd(battle);
                break;

            case EgoChainPrompt chain:
                buffer.WriteSelectChain(chain);
                break;

            case EgoTributePrompt tribute:
                buffer.WriteSelectTribute(
                    tribute.Player,
                    cancelable: tribute.Cancelable,
                    min: tribute.RequiredCount,
                    max: tribute.MaximumCount,
                    tribute.Candidates);
                break;

            case EgoAttackTargetPrompt attackTarget:
                buffer.WriteSelectCard(
                    attackTarget.Player,
                    cancelable: true,
                    min: 1,
                    max: 1,
                    attackTarget.Candidates,
                    GameMessage.SelectCard);
                break;

            case EgoCardSelectPrompt { UnselectCandidates: { } unselect } selectUnselect:
            {
                int selCount = Math.Max(0, selectUnselect.Candidates.Count - unselect.Count);
                List<EgoCard> selectPart = new(selCount);
                for (int i = 0; i < selCount; i++)
                    selectPart.Add(selectUnselect.Candidates[i]);
                buffer.WriteSelectUnselectCard(
                    selectUnselect.Player,
                    selectUnselect.Finishable,
                    selectUnselect.Cancelable,
                    selectUnselect.DisplayMin,
                    selectUnselect.DisplayMax,
                    selectPart,
                    unselect);
                break;
            }

            case EgoAnnounceCardPrompt declaration:
                buffer.WriteAnnounceCard(declaration.Player, declaration.Opcodes);
                break;

            case EgoSortCardPrompt sort:
                buffer.WriteSortCard(sort.Player, sort.Candidates);
                break;

            case EgoCardSelectPrompt selectCard:
                buffer.WriteSelectCard(
                    selectCard.Player,
                    selectCard.Cancelable,
                    selectCard.MinCount,
                    selectCard.MaxCount,
                    selectCard.Candidates,
                    GameMessage.SelectCard);
                break;

            case EgoYesNoPrompt { EffectCard: { } card } effect:
                buffer.WriteSelectEffectYesNo(effect.Player, card, effect.Description);
                break;

            case EgoYesNoPrompt yesNo:
                buffer.WriteSelectYesNo(yesNo.Player, yesNo.Description);
                break;

            case EgoOptionPrompt option:
                ulong[] descs = new ulong[option.Options.Count];
                for (int i = 0; i < descs.Length; i++)
                {
                    descs[i] = ulong.TryParse(option.Options[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out ulong rawDesc)
                        ? rawDesc
                        : (uint)(i + 1);
                }
                buffer.WriteSelectOption64(option.Player, descs);
                break;

            case EgoPositionPrompt pos:
                buffer.WriteSelectPosition(pos.Player, pos.Card, pos.AllowedPositions);
                break;

            case EgoPlacePrompt place:
                buffer.WriteSelectPlace(place.Player, place.Count, place.DisabledZoneMask, place.IsDisableField);
                break;
        }
    }
}
