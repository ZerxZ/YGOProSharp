using WindBot.Game.AI;

namespace WindBot.Game;

public partial class ClientField
{
    public IList<ClientCard> Hand { get; private set; }
    public ClientCard[] MonsterZone { get; private set; }
    public ClientCard[] SpellZone { get; private set; }
    public IList<ClientCard> Graveyard { get; private set; }
    public IList<ClientCard> Banished { get; private set; }
    public IList<ClientCard> Deck { get; private set; }
    public IList<ClientCard> ExtraDeck { get; private set; }

    internal IList<ClientCard> CardsAt(CardLocation location) => location switch
    {
        CardLocation.Deck => Deck,
        CardLocation.Hand => Hand,
        CardLocation.MonsterZone => MonsterZone,
        CardLocation.SpellZone => SpellZone,
        CardLocation.Grave => Graveyard,
        CardLocation.Removed => Banished,
        CardLocation.Extra => ExtraDeck,
        _ => null
    };

    public int LifePoints;
    public ClientCard BattlingMonster;
    public bool UnderAttack;

    public HashSet<int> HintDescriptions { get; private set; }

    public ClientField() { }

    public void Init(int deck, int extra, int player)
    {
        Hand = [];
        MonsterZone = new ClientCard[7];
        SpellZone = new ClientCard[8];
        Graveyard = [];
        Banished = [];
        Deck = HiddenPile(deck, CardLocation.Deck, player);
        ExtraDeck = HiddenPile(extra, CardLocation.Extra, player);
        HintDescriptions = [];
        BattlingMonster = null;
        UnderAttack = false;
        DeckTrackingActive = false;
        _tracker = null;
    }

    private static List<ClientCard> HiddenPile(int count, CardLocation location, int player)
    {
        var cards = new List<ClientCard>(Math.Max(0, count));
        for (int i = 0; i < count; i++)
            cards.Add(new ClientCard(0, location, i, (int)CardPosition.FaceDownDefence)
                { Owner = player, Controller = player });
        return cards;
    }

    public int GetMonstersExtraZoneCount() => Occupied(MonsterZone.AsSpan(5));

    public int GetMonsterCount() => Occupied(MonsterZone);

    public int GetSpellCount() => Occupied(SpellZone);

    public int GetHandCount() => Hand.Count(card => card != null);

    public int GetSpellCountWithoutField() => Occupied(SpellZone.AsSpan(0, 5));

    private static int Occupied(ReadOnlySpan<ClientCard> slots)
    {
        int count = 0;
        foreach (var card in slots)
            if (card != null)
                count++;
        return count;
    }

    public int GetColumnCount(int zone, bool IncludeExtraMonsterZone = true)
    {
        if ((uint)zone >= 5)
            return 0;
        int count = SpellZone[zone] != null ? 1 : 0;
        if (MonsterZone[zone] != null)
            count++;
        if (IncludeExtraMonsterZone && zone is 1 or 3 && MonsterZone[zone == 1 ? 5 : 6] != null)
            count++;
        return count;
    }

    public int GetFieldCount() => GetSpellCount() + GetMonsterCount();

    public int GetFieldHandCount() => GetFieldCount() + GetHandCount();

    public bool IsFieldEmpty() => GetFieldCount() == 0;

    public int GetLinkedZones()
    {
        int zones = 0;
        foreach (var card in MonsterZone)
            zones |= card?.GetLinkedZones() ?? 0;
        return zones;
    }

    // 区域列表包含占位的暗牌，不依赖卡库是否识别卡号。格位以数组下标为准。
    public List<ClientCard> GetMonsters() => CardsIn(MonsterZone);

    public List<ClientCard> GetMonstersInExtraZone() => CardsIn(MonsterZone.AsSpan(5));

    public List<ClientCard> GetMonstersInMainZone() => CardsIn(MonsterZone.AsSpan(0, 5));

    public List<ClientCard> GetFaceupMonsters() => MonsterZone.Where(c => c != null && c.IsFaceup()).ToList();

    public List<ClientCard> GetSpells() => CardsIn(SpellZone);

    private static List<ClientCard> CardsIn(ReadOnlySpan<ClientCard> slots)
    {
        List<ClientCard> result = [];
        foreach (var card in slots)
            if (card != null)
                result.Add(card);
        return result;
    }

    public List<ClientCard> GetGraveyardMonsters() => GraveyardOfType(CardType.Monster);

    public List<ClientCard> GetGraveyardSpells() => GraveyardOfType(CardType.Spell);

    public List<ClientCard> GetGraveyardTraps() => GraveyardOfType(CardType.Trap);

    private List<ClientCard> GraveyardOfType(CardType type) =>
        Graveyard.Where(c => c != null && c.HasType(type)).ToList();

    public ClientCard GetFieldSpellCard() => SpellZone[5];

    public bool HasAttackingMonster(bool strict = false) =>
        MonsterZone.Any(c => c != null && (c.IsAttack() || !strict && c.IsMonsterAttackWhileInDefPos()));

    public bool HasDefendingMonster() => MonsterZone.Any(c => c != null && c.IsDefense());
}
