using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using YGOProSharp.Contracts.Decks;
using YGOProSharp.Contracts.Engines;
using YGOProSharp.Data.Catalog;
using YGOProSharp.Engines.Managed;
using YGOProSharp.Engines.Native;
using YGOProSharp.RoomServer.Duel;

namespace YGOProSharp.Host.Services;

/// <summary>单个已认证 WebSocket 房间连接的发送序列化器与单调递增序号器。</summary>
internal sealed class WsRoomClient(WebSocket socket, string role, int? seatIndex)
{
    private static readonly JsonSerializerOptions CamelJson = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private int _seq;

    public string Role { get; } = role;
    public int? SeatIndex { get; } = seatIndex;
    public int NextSeq() => Interlocked.Increment(ref _seq);

    public async Task SendJsonAsync(object payload, CancellationToken ct)
    {
        if (socket.State != WebSocketState.Open) return;
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, CamelJson));
        await _sendLock.WaitAsync(ct);
        try
        {
            if (socket.State == WebSocketState.Open)
            {
                await socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, ct);
            }
        }
        catch (Exception ex) when (ex is WebSocketException or IOException or ObjectDisposedException)
        {
        }
        finally
        {
            _sendLock.Release();
        }
    }
}

/// <summary>单个活跃房间的 WebSocket 订阅者集合与当前局生命周期容器。</summary>
internal sealed class RoomRuntimeState
{
    private readonly List<WsRoomClient> _clients = [];

    public Lock SyncRoot { get; } = new();
    public DuelInstance? ActiveDuel { get; set; }
    public int GameSequence { get; set; }

    public void AddClient(WsRoomClient client) { lock (SyncRoot) _clients.Add(client); }
    public void RemoveClient(WsRoomClient client) { lock (SyncRoot) _clients.Remove(client); }
    public bool HasActiveClientForSeat(int seat) { lock (SyncRoot) return _clients.Any(c => c.SeatIndex == seat); }
    public WsRoomClient[] SnapshotClients() { lock (SyncRoot) return [.. _clients]; }
}

/// <summary>房间 WebSocket 协议解析、起手卡组构造与内置 Bot 行动选择辅助器。</summary>
internal static class HostRoomSessionHelpers
{
    public static DeckList BuildStarterDeck(CardCatalogSnapshot catalog, string id, string name)
    {
        uint[] monsters = catalog.EnumerateKnownCards()
            .Where(c => (c.Type & 0x1u) != 0 && c.Level is >= 1 and <= 4)
            .OrderByDescending(c => c.Attack)
            .Select(c => c.Code)
            .ToArray();

        uint fallbackCode = monsters.Length > 0 ? monsters[0] : 91001001u;
        var main = new List<uint>(15);
        for (int i = 0; i < 15; i++)
        {
            main.Add(monsters.Length > 0 ? monsters[i % monsters.Length] : fallbackCode);
        }

        return new DeckList(id, name, main, [], []);
    }

    public static DeckList ParseSubmittedDeckOrStarter(JsonElement root, CardCatalogSnapshot catalog, int seatIndex)
    {
        if (root.TryGetProperty("deck", out JsonElement deckEl) && deckEl.ValueKind == JsonValueKind.Array)
        {
            var codes = new List<uint>();
            foreach (JsonElement item in deckEl.EnumerateArray())
            {
                if (item.TryGetUInt32(out uint code) && code > 0) codes.Add(code);
            }

            if (codes.Count >= 5)
            {
                return new DeckList($"seat-{seatIndex}", $"Seat {seatIndex + 1} Deck", codes, [], []);
            }
        }

        return BuildStarterDeck(catalog, $"starter-{seatIndex}", $"Starter Deck {seatIndex + 1}");
    }

    public static string? TryExtractBindToken(ReadOnlyMemory<byte> payload)
    {
        try
        {
            using var doc = JsonDocument.Parse(payload);
            if (doc.RootElement.TryGetProperty("type", out JsonElement t) && t.GetString() == "bind" &&
                doc.RootElement.TryGetProperty("streamToken", out JsonElement tok))
            {
                return tok.GetString();
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }

    public static IDuelEngineFactory ResolveEngineFactory(DuelCoreKind coreKind) =>
        coreKind == DuelCoreKind.EgoManaged
            ? new ManagedDuelEngineFactory(DuelWireFormat.ModernTlv)
            : NativeDuelEngineCatalog.CreateFactories().First(f => f.CoreKind == coreKind);

    public static string ChooseBotOptionId(ProjectedPromptDto prompt, ProjectedBoardDto board, byte ownTeam, bool isPartnerProtected = false)
    {
        if (prompt.Kind == "idleCmd")
        {
            ProjectedPromptOptionDto? summon = prompt.Options.FirstOrDefault(o => o.Label.StartsWith("通常召唤", StringComparison.Ordinal));
            if (summon is not null) return summon.Id;
            if (board.Sides[ownTeam].Field.Any(f => f.Zone == "monster" && f.FaceUp))
            {
                ProjectedPromptOptionDto? bp = prompt.Options.FirstOrDefault(o => o.Id == "bp");
                if (bp is not null) return bp.Id;
            }

            return prompt.Options.FirstOrDefault(o => o.Id == "ep")?.Id ?? prompt.Options[0].Id;
        }

        if (prompt.Kind == "battleCmd")
        {
            ProjectedPromptOptionDto? atk = prompt.Options.FirstOrDefault(o => o.Label.StartsWith("攻击宣言", StringComparison.Ordinal));
            if (atk is not null) return atk.Id;
            return prompt.Options.FirstOrDefault(o => o.Id == "ep")?.Id ?? prompt.Options[0].Id;
        }

        if (prompt.Kind == "chain")
        {
            return prompt.Options.FirstOrDefault(o => o.Id == "pass")?.Id ?? prompt.Options[0].Id;
        }

        if (isPartnerProtected && prompt.Kind == "effectYesNo")
        {
            return prompt.Options.FirstOrDefault(o => o.Id == "no")?.Id ?? prompt.Options[0].Id;
        }

        return prompt.Options[0].Id;
    }
}
