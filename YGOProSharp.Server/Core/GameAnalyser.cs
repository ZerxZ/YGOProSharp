using System;
using System.Buffers;
using Microsoft.Extensions.Logging;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Abstractions.Logging;

namespace YGOProSharp.Server
{
    /// <summary>
    /// 将 OCG core message 转换为 game broadcast、prompt 和 state change。
    /// </summary>
    public class GameAnalyser
    {
        public Game Game { get; private set; }
        private readonly ILogger<GameAnalyser> _logger;

        public GameAnalyser(Game game)
        {
            Game = game;
            _logger = AppLog.CreateLogger<GameAnalyser>();
        }

        public int Analyse(GameMessage msg, ref SequenceReader<byte> reader, ReadOnlyMemory<byte> raw)
        {
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("{GameMessage}", msg);
            if (_logger.IsEnabled(LogLevel.Trace))
                _logger.LogTrace("Received OCG message {GameMessage} with {PayloadLength} bytes.", msg, raw.Length);
            // CoreMessage 负责 protocol-specific read；handler 消费 body 后再推进 SequenceReader。
            CoreMessage cmsg = new CoreMessage(msg, raw);
            int result = AnalyseCore(msg, cmsg);
            reader.Advance(cmsg.Reader.Position);
            return result;
        }

        private int AnalyseCore(GameMessage msg, CoreMessage cmsg)
        {
            switch (msg)
            {
                case GameMessage.Retry:
                    OnRetry();
                    return 1;
                case GameMessage.Hint:
                    OnHint(cmsg);
                    break;
                case GameMessage.Win:
                    OnWin(cmsg);
                    return 2;
                case GameMessage.SelectBattleCmd:
                    OnSelectBattleCmd(cmsg);
                    return 1;
                case GameMessage.SelectIdleCmd:
                    OnSelectIdleCmd(cmsg);
                    return 1;
                case GameMessage.SelectEffectYn:
                    OnSelectEffectYn(cmsg);
                    return 1;
                case GameMessage.SelectYesNo:
                    OnSelectYesNo(cmsg);
                    return 1;
                case GameMessage.SelectOption:
                    OnSelectOption(cmsg);
                    return 1;
                case GameMessage.SelectCard:
                case GameMessage.SelectTribute:
                    OnSelectCard(cmsg);
                    return 1;
                case GameMessage.SelectUnselect:
                    OnSelectUnselect(cmsg);
                    return 1;
                case GameMessage.SelectChain:
                    return OnSelectChain(cmsg);
                case GameMessage.SelectPlace:
                case GameMessage.SelectDisfield:
                case GameMessage.SelectPosition:
                    OnSelectPlace(cmsg);
                    return 1;
                case GameMessage.SelectCounter:
                    OnSelectCounter(cmsg);
                    return 1;
                case GameMessage.SelectSum:
                    OnSelectSum(cmsg);
                    return 1;
                case GameMessage.SortCard:
                case GameMessage.SortChain:
                    OnSortCard(cmsg);
                    return 1;
                case GameMessage.ConfirmDecktop:
                    OnConfirmDecktop(cmsg);
                    break;
                case GameMessage.ConfirmExtratop:
                    OnConfirmExtratop(cmsg);
                    break;
                case GameMessage.ConfirmCards:
                    OnConfirmCards(cmsg);
                    break;
                case GameMessage.ShuffleDeck:
                case GameMessage.RefreshDeck:
                    SendToAll(cmsg, 1);
                    break;
                case GameMessage.ShuffleHand:
                    OnShuffleHand(cmsg);
                    break;
                case GameMessage.ShuffleExtra:
                    OnShuffleExtra(cmsg);
                    break;
                case GameMessage.SwapGraveDeck:
                    OnSwapGraveDeck(cmsg);
                    break;
                case GameMessage.ReverseDeck:
                    SendToAll(cmsg, 0);
                    break;
                case GameMessage.DeckTop:
                    SendToAll(cmsg, 6);
                    break;
                case GameMessage.ShuffleSetCard:
                    OnShuffleSetCard(cmsg);
                    break;
                case GameMessage.NewTurn:
                    if (OnNewTurn(cmsg))
                        return 2;
                    break;
                case GameMessage.NewPhase:
                    OnNewPhase(cmsg);
                    break;
                case GameMessage.Move:
                    OnMove(cmsg);
                    break;
                case GameMessage.PosChange:
                    OnPosChange(cmsg);
                    break;
                case GameMessage.Set:
                    OnSet(cmsg);
                    break;
                case GameMessage.Swap:
                    SendToAll(cmsg, 16);
                    break;
                case GameMessage.FieldDisabled:
                    SendToAll(cmsg, 4);
                    break;
                case GameMessage.Summoned:
                case GameMessage.SpSummoned:
                case GameMessage.FlipSummoned:
                    SendToAll(cmsg, 0);
                    Game.RefreshMonsters(0);
                    Game.RefreshMonsters(1);
                    Game.RefreshSpells(0);
                    Game.RefreshSpells(1);
                    break;
                case GameMessage.Summoning:
                    OnPublicSummoning(cmsg, "duel.summon");
                    break;
                case GameMessage.SpSummoning:
                    OnPublicSummoning(cmsg, "duel.spsummon");
                    break;
                case GameMessage.FlipSummoning:
                    OnFlipSummoning(cmsg);
                    break;
                case GameMessage.Chaining:
                    OnPublicChaining(cmsg);
                    break;
                case GameMessage.Chained:
                    SendToAll(cmsg, 1);
                    Game.RefreshAll();
                    break;
                case GameMessage.ChainSolving:
                    SendToAll(cmsg, 1);
                    break;
                case GameMessage.ChainSolved:
                    SendToAll(cmsg, 1);
                    Game.RefreshAll();
                    break;
                case GameMessage.ChainEnd:
                    SendToAll(cmsg, 0);
                    Game.RefreshAll();
                    break;
                case GameMessage.ChainNegated:
                case GameMessage.ChainDisabled:
                    SendToAll(cmsg, 1);
                    break;
                case GameMessage.CardSelected:
                    OnCardSelected(cmsg);
                    break;
                case GameMessage.RandomSelected:
                    OnRandomSelected(cmsg);
                    break;
                case GameMessage.BecomeTarget:
                    OnBecomeTarget(cmsg);
                    break;
                case GameMessage.Draw:
                    OnDraw(cmsg);
                    break;
                case GameMessage.Damage:
                case GameMessage.Recover:
                case GameMessage.LpUpdate:
                case GameMessage.PayLpCost:
                    OnLpUpdate(cmsg);
                    break;
                case GameMessage.Equip:
                    SendToAll(cmsg, 8);
                    break;
                case GameMessage.Unequip:
                    SendToAll(cmsg, 4);
                    break;
                case GameMessage.CardTarget:
                case GameMessage.CancelTarget:
                    SendToAll(cmsg, 8);
                    break;
                case GameMessage.AddCounter:
                case GameMessage.RemoveCounter:
                    SendToAll(cmsg, 7);
                    break;
                case GameMessage.Attack:
                    OnPublicAttack(cmsg);
                    break;
                case GameMessage.Battle:
                    SendToAll(cmsg, 26);
                    break;
                case GameMessage.AttackDisabled:
                    SendToAll(cmsg, 0);
                    break;
                case GameMessage.DamageStepStart:
                case GameMessage.DamageStepEnd:
                    SendToAll(cmsg, 0);
                    Game.RefreshMonsters(0);
                    Game.RefreshMonsters(1);
                    break;
                case GameMessage.MissedEffect:
                    OnMissedEffect(cmsg);
                    break;
                case GameMessage.TossCoin:
                case GameMessage.TossDice:
                    OnTossCoin(cmsg);
                    break;
                case GameMessage.RockPaperScissors:
                    OnRockPaperScissors(cmsg);
                    return 1;
                case GameMessage.HandResult:
                    SendToAll(cmsg, 1);
                    break;
                case GameMessage.AnnounceRace:
                    OnAnnounceRace(cmsg);
                    return 1;
                case GameMessage.AnnounceAttrib:
                    OnAnnounceAttrib(cmsg);
                    return 1;
                case GameMessage.AnnounceCard:
                    OnAnnounceCard(cmsg);
                    return 1;
                case GameMessage.AnnounceNumber:
                    OnAnnounceNumber(cmsg);
                    return 1;
                case GameMessage.AnnounceCardFilter:
                    OnAnnounceCardFilter(cmsg);
                    return 1;
                case GameMessage.CardHint:
                    SendToAll(cmsg, 9);
                    break;
                case GameMessage.PlayerHint:
                    SendToAll(cmsg, 6);
                    break;
                case GameMessage.MatchKill:
                    OnMatchKill(cmsg);
                    break;
                case GameMessage.TagSwap:
                    OnTagSwap(cmsg);
                    break;
                case GameMessage.ReloadField:
                    OnReloadField(cmsg);
                    break;
                case GameMessage.AiName:
                case GameMessage.ShowHint:
                    OnDebugStringMessage(cmsg);
                    break;
                default:
                    _logger.LogWarning("[GameAnalyser] Unhandled packet id {GameMessage}; draining remaining {RemainingBytes} bytes.", msg, cmsg.Reader.Remaining);
                    cmsg.Reader.Skip(cmsg.Reader.Remaining);
                    break;
            }
            return 0;
        }

        private void OnReloadField(CoreMessage msg)
        {
            msg.Reader.Skip(1); // duel_rule
            for (int p = 0; p < 2; p++)
            {
                msg.Reader.Skip(4); // lp
                for (int m = 0; m < 7; m++)
                {
                    if (msg.Reader.ReadByte() != 0)
                        msg.Reader.Skip(2);
                }
                for (int s = 0; s < 8; s++)
                {
                    if (msg.Reader.ReadByte() != 0)
                        msg.Reader.Skip(1);
                }
                msg.Reader.Skip(6); // main, hand, grave, remove, extra, extra_p
            }
            int chainCount = msg.Reader.ReadByte();
            msg.Reader.Skip(chainCount * 15);
            SendToAll(msg);
            Game.RefreshAll();
        }

        private void OnDebugStringMessage(CoreMessage msg)
        {
            int len = msg.Reader.ReadUInt16();
            msg.Reader.Skip(len + 1);
            SendToAll(msg);
        }

        private void OnRetry()
        {
            Game.RewindLastReplayResponse();
            int player = Game.WaitForResponse();
            _logger.LogWarning("OCG core requested MSG_RETRY from duel side {Player} ({PlayerName}).", player, (uint)player < (uint)Game.CurPlayers.Length ? Game.CurPlayers[player]?.Name : null);
            if ((uint)player < (uint)Game.CurPlayers.Length)
                Game.CurPlayers[player]?.Send(GamePacketFactory.Create(GameMessage.Retry));
        }

        private void OnHint(CoreMessage msg)
        {
            int type = msg.Reader.ReadByte();
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(sizeof(int));

            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            packet.Write(msg.CreateBufferSpan());

            switch (type)
            {
                case 1:
                case 2:
                case 3:
                case 4:
                case 5:
                case 11:
                    if ((uint)player < (uint)Game.CurPlayers.Length)
                        Game.CurPlayers[player]?.Send(packet);
                    break;
                case 6:
                case 7:
                case 8:
                case 9:
                    Game.SendToAllBut(packet, player);
                    break;
                case 10:
                    Game.SendToAll(packet);
                    break;
            }
        }

        private void OnWin(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int reason = msg.Reader.ReadByte();
            Game.MatchSaveResult(Game.GetLobbyTeamFromDuelSide(player), reason);
            SendToAll(msg);
        }

        private void OnSelectBattleCmd(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 11);
            count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 8 + 2);
            Game.RefreshAll();
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnSelectIdleCmd(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 7);
            count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 7);
            count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 7);
            count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 7);
            count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 7);
            count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 11 + 3);

            Game.RefreshAll();
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnSelectEffectYn(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(12);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnSelectYesNo(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(4);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnSelectOption(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 4);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private static bool ShouldMaskSelectCardCode(int viewerSide, int controler, int location, int pos)
        {
            if (controler == viewerSide)
                return false;
            if ((location & (int)CardLocation.Overlay) != 0 || location == (int)CardLocation.Grave)
                return false;
            if (location == (int)CardLocation.Deck)
                return true;
            if (location == (int)CardLocation.Hand)
                return (pos & (int)CardPosition.FaceUp) == 0;
            return (pos & (int)CardPosition.FaceDown) != 0;
        }

        private void OnSelectCard(CoreMessage msg)
        {
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            bool isTribute = msg.Message == GameMessage.SelectTribute;

            int player = msg.Reader.ReadByte();
            packet.Write((byte)player);
            packet.Write(msg.Reader.ReadSpan(3));

            int count = msg.Reader.ReadByte();
            packet.Write((byte)count);

            for (int i = 0; i < count; i++)
            {
                int code = msg.Reader.ReadInt32();
                int pl = msg.Reader.ReadByte();
                int loc = msg.Reader.ReadByte();
                int seq = msg.Reader.ReadByte();
                int posOrParam = msg.Reader.ReadByte();
                bool mask = isTribute
                    ? Game.IsCardHiddenFromPlayer(player, pl, loc, seq)
                    : ShouldMaskSelectCardCode(player, pl, loc, posOrParam);
                packet.Write(mask ? 0 : code);
                packet.Write((byte)pl);
                packet.Write((byte)loc);
                packet.Write((byte)seq);
                packet.Write((byte)posOrParam);
            }

            Game.WaitForResponse(player);
            if ((uint)player < (uint)Game.CurPlayers.Length)
                Game.CurPlayers[player]?.Send(packet);
        }

        private void OnSelectUnselect(CoreMessage msg)
        {
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);

            int player = msg.Reader.ReadByte();
            packet.Write((byte)player);
            packet.Write(msg.Reader.ReadSpan(4));

            int count = msg.Reader.ReadByte();
            packet.Write((byte)count);

            for (int i = 0; i < count; i++)
            {
                int code = msg.Reader.ReadInt32();
                int pl = msg.Reader.ReadByte();
                int loc = msg.Reader.ReadByte();
                int seq = msg.Reader.ReadByte();
                int pos = msg.Reader.ReadByte();
                packet.Write(ShouldMaskSelectCardCode(player, pl, loc, pos) ? 0 : code);
                packet.Write((byte)pl);
                packet.Write((byte)loc);
                packet.Write((byte)seq);
                packet.Write((byte)pos);
            }

            count = msg.Reader.ReadByte();
            packet.Write((byte)count);

            for (int i = 0; i < count; i++)
            {
                int code = msg.Reader.ReadInt32();
                int pl = msg.Reader.ReadByte();
                int loc = msg.Reader.ReadByte();
                int seq = msg.Reader.ReadByte();
                int pos = msg.Reader.ReadByte();
                packet.Write(ShouldMaskSelectCardCode(player, pl, loc, pos) ? 0 : code);
                packet.Write((byte)pl);
                packet.Write((byte)loc);
                packet.Write((byte)seq);
                packet.Write((byte)pos);
            }

            Game.WaitForResponse(player);
            if ((uint)player < (uint)Game.CurPlayers.Length)
                Game.CurPlayers[player]?.Send(packet);
        }

        private int OnSelectChain(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            // spe_count (1) + hint1 (4) + hint2 (4) = 9 字节；每条连锁项为 14 字节。
            msg.Reader.Skip(9 + count * 14);

            if (count > 0)
            {
                Game.WaitForResponse(player);
                SendToPlayer(msg, player);
                return 1;
            }

            Game.SetResponse(-1);
            return 0;
        }

        private void OnSelectPlace(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(5);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnSelectCounter(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(4);
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 9);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnSelectSum(CoreMessage msg)
        {
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            byte mode = msg.Reader.ReadByte();
            int player = msg.Reader.ReadByte();
            packet.Write(mode);
            packet.Write((byte)player);
            packet.Write(msg.Reader.ReadSpan(6));

            int mustCount = msg.Reader.ReadByte();
            packet.Write((byte)mustCount);
            for (int i = 0; i < mustCount; i++)
            {
                int code = msg.Reader.ReadInt32();
                int pl = msg.Reader.ReadByte();
                int loc = msg.Reader.ReadByte();
                int seq = msg.Reader.ReadByte();
                int sumParam = msg.Reader.ReadInt32();
                packet.Write(Game.IsCardHiddenFromPlayer(player, pl, loc, seq) ? 0 : code);
                packet.Write((byte)pl);
                packet.Write((byte)loc);
                packet.Write((byte)seq);
                packet.Write(sumParam);
            }

            int selectCount = msg.Reader.ReadByte();
            packet.Write((byte)selectCount);
            for (int i = 0; i < selectCount; i++)
            {
                int code = msg.Reader.ReadInt32();
                int pl = msg.Reader.ReadByte();
                int loc = msg.Reader.ReadByte();
                int seq = msg.Reader.ReadByte();
                int sumParam = msg.Reader.ReadInt32();
                packet.Write(Game.IsCardHiddenFromPlayer(player, pl, loc, seq) ? 0 : code);
                packet.Write((byte)pl);
                packet.Write((byte)loc);
                packet.Write((byte)seq);
                packet.Write(sumParam);
            }

            Game.WaitForResponse(player);
            if ((uint)player < (uint)Game.CurPlayers.Length)
                Game.CurPlayers[player]?.Send(packet);
        }

        private void OnSortCard(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 7);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnConfirmDecktop(CoreMessage msg)
        {
            msg.Reader.Skip(1);
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 7);
            SendToAll(msg);
        }

        private void OnConfirmExtratop(CoreMessage msg)
        {
            msg.Reader.Skip(1);
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 7);
            SendToAll(msg);
        }

        private void OnConfirmCards(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(1); // skip_panel
            int count = msg.Reader.ReadByte();
            bool hasHandCard = false;
            for (int i = 0; i < count; i++)
            {
                msg.Reader.Skip(5); // code(4) + controller(1)
                CardLocation loc = (CardLocation)msg.Reader.ReadByte();
                if (loc == CardLocation.Hand)
                    hasHandCard = true;
                msg.Reader.Skip(1); // sequence(1)
            }

            ReadOnlySpan<byte> buffer = msg.CreateBufferSpan();
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            packet.Write(buffer);
            if (hasHandCard)
            {
                // 严禁将手牌确认广播给观战者或 2v2 非当前执子队友，仅发给当前交战双方执子玩家。
                Game.CurPlayers[0]?.Send(packet);
                Game.CurPlayers[1]?.Send(packet);
            }
            else if ((uint)player < (uint)Game.CurPlayers.Length)
            {
                Game.CurPlayers[player]?.Send(packet);
            }
        }

        private void OnShuffleHand(CoreMessage msg)
        {
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            packet.Write((byte)player);
            packet.Write((byte)count);

            msg.Reader.Skip(count * 4);
            for (int i = 0; i < count; i++)
                packet.Write(0);

            SendToPlayer(msg, player);
            Game.SendToAllBut(packet, player);
            Game.RefreshHand(player);
        }

        private void OnShuffleExtra(CoreMessage msg)
        {
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            packet.Write((byte)player);
            packet.Write((byte)count);

            msg.Reader.Skip(count * 4);
            for (int i = 0; i < count; i++)
                packet.Write(0);

            SendToPlayer(msg, player);
            Game.SendToAllBut(packet, player);
            Game.RefreshExtra(player);
        }

        private void OnSwapGraveDeck(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            SendToAll(msg);
            Game.RefreshGrave(player);
        }

        private void OnShuffleSetCard(CoreMessage msg)
        {
            int location = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 8);
            SendToAll(msg);
            if (location == (int)CardLocation.MonsterZone)
            {
                Game.RefreshMonsters(0);
                Game.RefreshMonsters(1);
            }
            else
            {
                Game.RefreshSpells(0);
                Game.RefreshSpells(1);
            }
        }

        private bool OnNewTurn(CoreMessage msg)
        {
            Game.TimeReset();
            Game.ClearPendingTagSurrender();
            if (!Game.IsTag)
                Game.RefreshAll();
            Game.CurrentPlayer = msg.Reader.ReadByte();
            SendToAll(msg);

            Game.TurnCount++;
            Game.RaisePublicDuelEvent("duel.turn", Game.CurrentPlayer);
            return Game.TrySettleSuddenDeathOnNewTurn();
        }

        private void OnNewPhase(CoreMessage msg)
        {
            short phase = msg.Reader.ReadInt16();
            SendToAll(msg);
            Game.RefreshAll();
            Game.RaisePublicDuelEvent("duel.phase", Game.CurrentPlayer, value: phase);
        }

        private void OnMove(CoreMessage msg)
        {
            ReadOnlySpan<byte> raw = msg.Reader.ReadSpan(16);
            int pc = raw[4];
            int pl = raw[5];
            int cc = raw[8];
            int cl = raw[9];
            int cs = raw[10];
            int cp = raw[11];

            using BinaryWriter maskedPacket = GamePacketFactory.Create(msg.Message);
            maskedPacket.Write(raw);
            bool hideFromOthers = (!Convert.ToBoolean((cl & ((int)CardLocation.Grave + (int)CardLocation.Overlay))) && Convert.ToBoolean((cl & ((int)CardLocation.Deck + (int)CardLocation.Hand))))
                || Convert.ToBoolean((cp & (int)CardPosition.FaceDown));
            if (hideFromOthers)
            {
                maskedPacket.BaseStream.Position = 2;
                maskedPacket.Write(0);
            }

            // 若对手未公开卡洗入己方牌堆，己方也不可透视该卡号。
            if (cl == (int)CardLocation.Deck && pc != cc && (cp & (int)CardPosition.FaceUp) == 0)
            {
                if ((uint)cc < (uint)Game.CurPlayers.Length)
                    Game.CurPlayers[cc]?.Send(maskedPacket);
            }
            else
            {
                SendToPlayer(msg, cc);
            }
            Game.SendToAllBut(maskedPacket, cc);

            if (cl != 0 && cl != (int)CardLocation.Deck && (cl & 0x80) == 0 && (cl != pl || pc != cc))
                Game.RefreshSingle(cc, cl, cs);
        }

        private void OnPosChange(CoreMessage msg)
        {
            ReadOnlySpan<byte> raw = msg.Reader.ReadSpan(9);
            SendToAll(msg);

            int cc = raw[4];
            int cl = raw[5];
            int cs = raw[6];
            int pp = raw[7];
            int cp = raw[8];
            if ((pp & (int)CardPosition.FaceDown) != 0 && (cp & (int)CardPosition.FaceUp) != 0)
                Game.RefreshSingle(cc, cl, cs);
        }

        private void OnSet(CoreMessage msg)
        {
            msg.Reader.Skip(4);
            ReadOnlySpan<byte> raw = msg.Reader.ReadSpan(4);
            using BinaryWriter packet = GamePacketFactory.Create(GameMessage.Set);
            packet.Write(0);
            packet.Write(raw);
            Game.SendToAll(packet);
        }

        private void OnPublicSummoning(CoreMessage msg, string kind)
        {
            ReadOnlySpan<byte> raw = msg.Reader.ReadSpan(8);
            SendToAll(msg);
            int code = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(raw[..4]);
            Game.RaisePublicDuelEvent(kind, raw[4], cardCode: code, location: raw[5], sequence: raw[6]);
        }

        private void OnPublicChaining(CoreMessage msg)
        {
            ReadOnlySpan<byte> raw = msg.Reader.ReadSpan(16);
            SendToAll(msg);
            int code = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(raw[..4]);
            int desc = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(raw.Slice(11, 4));
            Game.RaisePublicDuelEvent("duel.chain", raw[8], cardCode: code, location: raw[5], value: desc);
        }

        private void OnPublicAttack(CoreMessage msg)
        {
            ReadOnlySpan<byte> raw = msg.Reader.ReadSpan(8);
            SendToAll(msg);
            Game.RaisePublicDuelEvent("duel.attack", raw[0], location: raw[5], sequence: raw[2]);
        }

        private void OnFlipSummoning(CoreMessage msg)
        {
            ReadOnlySpan<byte> raw = msg.Reader.ReadSpan(8);
            Game.RefreshSingle(raw[4], raw[5], raw[6]);
            SendToAll(msg);
            int code = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(raw[..4]);
            Game.RaisePublicDuelEvent("duel.flipsummon", raw[4], cardCode: code, location: raw[5], sequence: raw[6]);
        }

        private void OnCardSelected(CoreMessage msg)
        {
            msg.Reader.Skip(1);
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 4);
        }

        private void OnRandomSelected(CoreMessage msg)
        {
            msg.Reader.Skip(1);
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 4);
            SendToAll(msg);
        }

        private void OnBecomeTarget(CoreMessage msg)
        {
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 4);
            SendToAll(msg);
        }

        private void OnDraw(CoreMessage msg)
        {
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            packet.Write((byte)player);
            packet.Write((byte)count);

            for (int i = 0; i < count; i++)
            {
                uint code = msg.Reader.ReadUInt32();
                if ((code & 0x80000000) != 0)
                    packet.Write(code);
                else
                    packet.Write(0);
            }

            // 对齐 tag_duel.cpp：2v2 双打中抽卡仅对当前执子玩家公开，队友与对手及观战者同样收到遮蔽包。
            SendToPlayer(msg, player);
            Game.SendToAllBut(packet, player);
        }

        private void OnLpUpdate(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int value = msg.Reader.ReadInt32();

            switch (msg.Message)
            {
                case GameMessage.LpUpdate:
                    Game.LifePoints[player] = value;
                    break;
                case GameMessage.PayLpCost:
                case GameMessage.Damage:
                    Game.LifePoints[player] -= value;
                    if (Game.LifePoints[player] < 0)
                        Game.LifePoints[player] = 0;
                    break;
                case GameMessage.Recover:
                    Game.LifePoints[player] += value;
                    break;
            }

            SendToAll(msg);

            string lpKind = msg.Message switch
            {
                GameMessage.Damage => "duel.damage",
                GameMessage.PayLpCost => "duel.pay_lp",
                GameMessage.Recover => "duel.recover",
                _ => "duel.lp_set"
            };
            Game.RaisePublicDuelEvent(lpKind, player, value: value);
        }

        private void OnMissedEffect(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(7);
            SendToPlayer(msg, player);
        }

        private void OnTossCoin(CoreMessage msg)
        {
            msg.Reader.Skip(1);
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count);
            SendToAll(msg);
        }

        private void OnRockPaperScissors(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnAnnounceRace(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(5);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnAnnounceAttrib(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            msg.Reader.Skip(5);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnAnnounceCard(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 4);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnAnnounceNumber(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 4);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnAnnounceCardFilter(CoreMessage msg)
        {
            int player = msg.Reader.ReadByte();
            int count = msg.Reader.ReadByte();
            msg.Reader.Skip(count * 4);
            Game.WaitForResponse(player);
            SendToPlayer(msg, player);
        }

        private void OnMatchKill(CoreMessage msg)
        {
            msg.Reader.Skip(sizeof(int));
            if (Game.IsMatch)
            {
                Game.MatchKill();
                SendToAll(msg);
            }
        }

        private void OnTagSwap(CoreMessage msg)
        {
            using BinaryWriter packet = GamePacketFactory.Create(GameMessage.TagSwap);

            int player = msg.Reader.ReadByte();
            packet.Write((byte)player);

            packet.Write(msg.Reader.ReadByte()); // mcount
            int ecount = msg.Reader.ReadByte();
            packet.Write((byte)ecount);
            packet.Write(msg.Reader.ReadByte()); // pcount
            int hcount = msg.Reader.ReadByte();
            packet.Write((byte)hcount);

            packet.Write(msg.Reader.ReadSpan(4)); // topcode

            for (int i = 0; i < hcount + ecount; i++)
            {
                uint code = msg.Reader.ReadUInt32();
                if ((code & 0x80000000) != 0)
                    packet.Write(code);
                else
                    packet.Write(0);
            }

            Game.ToggleTagPlayer(player);
            Game.RaisePublicDuelEvent("duel.tag_swap", player);

            SendToPlayer(msg, player);
            Game.SendToAllBut(packet, player);

            Game.RefreshExtra(player);
            Game.RefreshMonsters(0);
            Game.RefreshMonsters(1);
            Game.RefreshSpells(0);
            Game.RefreshSpells(1);
            Game.RefreshHand(0);
            Game.RefreshHand(1);
        }

        private void SendToAll(CoreMessage msg)
        {
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            packet.Write(msg.CreateBufferSpan());
            Game.SendToAll(packet);
        }

        private void SendToAll(CoreMessage msg, int length)
        {
            if (length == 0)
            {
                using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
                Game.SendToAll(packet);
                return;
            }
            msg.Reader.Skip(length);
            SendToAll(msg);
        }

        private void SendToPlayer(CoreMessage msg, int player)
        {
            if (player != 0 && player != 1)
                return;
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            packet.Write(msg.CreateBufferSpan());
            Game.CurPlayers[player]?.Send(packet);
        }

        private void SendToTeam(CoreMessage msg, int player)
        {
            if (player != 0 && player != 1)
                return;
            using BinaryWriter packet = GamePacketFactory.Create(msg.Message);
            packet.Write(msg.CreateBufferSpan());
            Game.SendToTeam(packet, player);
        }

        private void SendToOpponentTeam(BinaryWriter packet, int player)
        {
            if (player != 0 && player != 1)
                return;
            Game.SendToTeam(packet, 1 - player);
        }
    }
}
