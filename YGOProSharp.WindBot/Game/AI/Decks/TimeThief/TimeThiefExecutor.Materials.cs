namespace WindBot.Game.AI.Decks;

public partial class TimeThiefExecutor
{
    private IList<ClientCard> SelectStartupMaterials(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        List<ClientCard> selected = new List<ClientCard>();
        int[] monsterOrder =
        {
            Monsters.TimeThiefBezelShip,
            Monsters.TimeThiefCronocorder,
            Monsters.TimeThiefWinder,
            Monsters.TimeThiefRegulator
        };
        ClientCard monster = monsterOrder
            .Select(id => cards.FirstOrDefault(card => card.IsCode(id)))
            .FirstOrDefault(card => card != null) ??
            cards.FirstOrDefault(card => card.IsMonster());
        ClientCard spell = cards.FirstOrDefault(card => card.IsCode(Spells.TimeThiefHack)) ??
            cards.FirstOrDefault(card => card.IsSpell());
        ClientCard trap = cards.FirstOrDefault(card => card.IsCode(Traps.TimeThiefRetrograte)) ??
            cards.FirstOrDefault(card => card.IsCode(Traps.TimeThiefFlyBack)) ??
            cards.FirstOrDefault(card => card.IsTrap());
        if (monster != null) selected.Add(monster);
        if (spell != null) selected.Add(spell);
        if (trap != null) selected.Add(trap);
        return Util.CheckSelectCount(selected, cards, min, max);
    }

    private IList<ClientCard> SelectAttachTarget(CardSelectionPrompt prompt)
    {
        var (cards, min, max, _, _) = prompt;
        if (cards.Any(card => card.Controller == 1))
        {
            ClientCard target = Bot.HasInMonstersZone(XYZs.TimeThiefRedoer)
                ? cards
                    .OrderByDescending(card => card.IsTrap())
                    .ThenByDescending(card => card.IsSpell())
                    .ThenByDescending(card => card.IsMonster())
                    .ThenByDescending(card => card.GetDefensePower())
                    .FirstOrDefault()
                : cards
                    .OrderByDescending(card => card.IsMonsterDangerous())
                    .ThenByDescending(card => card.IsExtraCard())
                    .ThenByDescending(card => card.IsMonster())
                    .ThenByDescending(card => card.GetDefensePower())
                    .FirstOrDefault();
            return SelectOneCard(target, cards, min, max);
        }

        return SelectMaterialToAttach(cards, min, max);
    }

    private IList<ClientCard> SelectXyzToReceiveMaterial(IList<ClientCard> cards, int min, int max)
    {
        ClientCard target = cards
            .Where(card => card.Controller == 0 && card.IsFaceup() && card.HasType(CardType.Xyz))
            .OrderByDescending(card => card.IsCode(XYZs.TimeThiefRedoer))
            .ThenByDescending(card => card.HasSetcode(0x126))
            .ThenBy(card => card.Overlays.Count)
            .FirstOrDefault();
        return SelectOneCard(target, cards, min, max);
    }

    public override IList<ClientCard> OnSelectXyzMaterial(IList<ClientCard> cards, int min, int max)
    {
        int[] materialOrder =
        {
            Monsters.PerformTrickClown,
            Monsters.TimeThiefBezelShip,
            Monsters.TimeThiefCronocorder,
            Monsters.TimeThiefWinder,
            Monsters.TimeThiefRegulator,
            Monsters.PhotonTrasher,
            Monsters.ThunderKingRaiOh
        };
        List<ClientCard> selected = materialOrder
            .Select(id => cards.FirstOrDefault(card => card.IsCode(id)))
            .Where(card => card != null)
            .Distinct()
            .ToList();
        return Util.CheckSelectCount(selected, cards, min, max);
    }

    private IList<ClientCard> SelectXyzDetachMaterial(IList<ClientCard> cards, int min, int max)
    {
        int[] detachOrder =
        {
            Monsters.TimeThiefBezelShip,
            Monsters.PerformTrickClown,
            Monsters.TimeThiefCronocorder,
            Monsters.TimeThiefRegulator,
            Monsters.TimeThiefWinder
        };
        List<ClientCard> selected = detachOrder
            .Select(id => cards.FirstOrDefault(card => card.IsCode(id)))
            .Where(card => card != null)
            .Distinct()
            .ToList();
        selected.AddRange(cards.Where(card =>
            !selected.Contains(card) && card.Owner == 0 && card.IsMonster()));
        selected.AddRange(cards.Where(card =>
            !selected.Contains(card) && card.IsMonster()));
        selected.AddRange(cards.Where(card =>
            !selected.Contains(card) && card.IsSpell()));
        selected.AddRange(cards.Where(card => !selected.Contains(card)));
        return Util.CheckSelectCount(selected, cards, min, max);
    }

    private IList<ClientCard> SelectMaterialToAttach(IList<ClientCard> cards, int min, int max)
    {
        int[] materialOrder =
        {
            Traps.TimeThiefFlyBack,
            Traps.TimeThiefRetrograte,
            Spells.TimeThiefStartup,
            Spells.TimeThiefHack,
            Monsters.TimeThiefBezelShip,
            Monsters.TimeThiefWinder,
            Monsters.TimeThiefCronocorder,
            Monsters.TimeThiefRegulator
        };
        ClientCard target = materialOrder
            .Select(id => cards.FirstOrDefault(card => card.IsCode(id)))
            .FirstOrDefault(card => card != null) ??
            cards.FirstOrDefault(card => card.IsTrap()) ??
            cards.FirstOrDefault(card => card.IsSpell()) ??
            cards.FirstOrDefault(card => card.IsMonster()) ??
            cards.FirstOrDefault();
        return SelectOneCard(target, cards, min, max);
    }
}
