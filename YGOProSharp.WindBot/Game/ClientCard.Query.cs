namespace WindBot.Game;

public partial class ClientCard
{
    /// <summary>直接调用方提供从 Query 标志开始的内容。协议消息还需由 CardQuery.ReadBlock 读取长度。</summary>
    public void Update(BinaryReader packet, Duel duel)
    {
        if (!CardQuery.TryRead(packet, packet.BaseStream.Length, out var query))
            return;

        ApplyValues(query, duel);
        ApplyRelations(duel, query.EquipAddress, query.Targets);
    }

    internal void ApplyValues(in CardQuery query, Duel duel)
    {
        if (query.Has(Query.Code))
            SetId(query[Query.Code]);
        if (query.Has(Query.Position))
        {
            var address = CardAddress.Decode(duel, query[Query.Position]);
            Controller = address.Player;
            Location = address.Location;
            Sequence = address.Sequence;
            Position = address.Position;
        }
        if (query.Has(Query.Alias)) Alias = query[Query.Alias];
        if (query.Has(Query.Type)) Type = query[Query.Type];
        if (query.Has(Query.Level)) Level = query[Query.Level];
        if (query.Has(Query.Rank)) Rank = query[Query.Rank];
        if (query.Has(Query.Attribute)) Attribute = query[Query.Attribute];
        if (query.Has(Query.Race)) Race = query[Query.Race];
        if (query.Has(Query.Attack))
        {
            Attack = query[Query.Attack];
            HasAttack = true;
        }
        if (query.Has(Query.Defence))
        {
            Defense = query[Query.Defence];
            HasDefense = true;
        }
        if (query.Has(Query.BaseAttack)) BaseAttack = query[Query.BaseAttack];
        if (query.Has(Query.BaseDefence)) BaseDefense = query[Query.BaseDefence];
        if (query.Overlays != null)
            ReplaceMaterials(query.Overlays);
        if (query.Has(Query.Owner)) Owner = duel.GetLocalPlayer(query[Query.Owner]);
        if (query.Has(Query.Status))
        {
            const int disabled = 0x0001, procComplete = 0x0008;
            Disabled = query[Query.Status] & disabled;
            ProcCompleted = query[Query.Status] & procComplete;
        }
        if (query.Has(Query.LScale)) LScale = query[Query.LScale];
        if (query.Has(Query.RScale)) RScale = query[Query.RScale];
        if (query.Has(Query.Link))
        {
            LinkCount = query[Query.Link];
            LinkMarker = query.LinkMarker;
        }
    }

    internal void ApplyRelations(Duel duel, int? equipAddress, int[] targets)
    {
        if (equipAddress.HasValue)
            SetEquipTarget(Resolve(duel, equipAddress.Value));
        if (targets == null)
            return;

        ClearOutgoingCardTargets();
        foreach (int address in targets)
            AddCardTarget(Resolve(duel, address));
    }

    private static ClientCard Resolve(Duel duel, int address) =>
        CardAddress.Decode(duel, address).Resolve(duel);
}
