namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool SP_Firewall_Darkfluid_Neo()
    {
        if (CanUseShifterBanish())
            return false;
        List<ClientCard> faceupMonsters = Bot.GetFaceupMonsters();
        List<ClientCard> materials = faceupMonsters.Where(i => i.IsCode(CardId.Maliss_White_Binder)).ToList();
        materials.AddRange(faceupMonsters.Where(i => i.Sequence > 4 && i.HasType(CardType.Link) && i.LinkCount <= 3));
        materials.AddRange(faceupMonsters.Where(i => i.HasSetcode(SetCode.Maliss) && !i.HasType(CardType.Link)));
        materials.AddRange(faceupMonsters.Where(i => i.HasSetcode(SetCode.Maliss) && i.HasType(CardType.Link)));
        materials.AddRange(faceupMonsters.Where(i => i.Sequence < 5 && i.HasType(CardType.Link) && i.LinkCount <= 3));
        materials.AddRange(faceupMonsters.Where(i => !i.HasType(CardType.Link)));
        List<List<ClientCard>> materialGroups = Util.GetLinkMaterials(materials, 5, 3, 5,
            card => card.HasRace(CardRace.Cyberse));
        List<ClientCard> selectedMaterials = materialGroups.OrderBy(group => group.Count).FirstOrDefault();
        if (selectedMaterials == null) return false;
        AI.SelectMaterials(selectedMaterials);
        return true;
    }

    private bool SP_Allied_Code_Talker_Ignister()
    {
        if (CanUseShifterBanish())
            return false;
        List<ClientCard> faceupMonsters = Bot.GetFaceupMonsters();
        if (faceupMonsters.Count(i => i.LinkCount <= 3) < 3) return false;
        List<ClientCard> materials = faceupMonsters.Where(i => i.IsCode(CardId.Maliss_White_Binder)).ToList();
        materials.AddRange(faceupMonsters.Where(i => i.Sequence > 4 && i.HasType(CardType.Link) && i.LinkCount <= 3));
        materials.AddRange(faceupMonsters.Where(i => i.HasSetcode(SetCode.Maliss) && !i.HasType(CardType.Link)));
        materials.AddRange(faceupMonsters.Where(i => i.HasSetcode(SetCode.Maliss) && i.HasType(CardType.Link)));
        materials.AddRange(faceupMonsters.Where(i => i.Sequence < 5 && i.HasType(CardType.Link) && i.LinkCount <= 3));
        materials.AddRange(faceupMonsters.Where(i => !i.HasType(CardType.Link)));
        List<List<ClientCard>> materialGroups = Util.GetLinkMaterials(materials, 5, 3, 5,
            card => card.HasType(CardType.Effect));
        List<ClientCard> selectedMaterials = materialGroups.OrderBy(group => group.Count).FirstOrDefault();
        if (selectedMaterials == null) return false;
        AI.SelectMaterials(selectedMaterials);
        return true;
    }

    private bool Effect_Allied_Code_Talker_Ignister()
    {
        if (ActivateDescription == Util.GetStringId(CardId.Allied_Code_Talker_Ignister, 1) && Duel.LastChainPlayer == 1)
        {
            if (Card.Sequence > 4)
            {
                return Bot.GetMonsters().Any(i => i.Sequence < 3 && (!i.HasType(CardType.Link) || (i.LinkCount <= 3 && Count.CheckCard(i.Id))));
            }
            else
            {
                return Bot.GetMonsters().Any(i => i.Sequence < 5 && (i.Sequence - Card.Sequence == 1 || Card.Sequence - i.Sequence == 1) && (!i.HasType(CardType.Link) || (i.LinkCount <= 3 && Count.CheckCard(i.Id))));
            }
        }
        return true;
    }

    private bool Effect_Mereologic_Aggregator()
    {
        if (Enemy.GetMonsters().Count(i => !i.IsShouldNotBeTarget()) + Enemy.GetSpells().Count(i => !i.IsShouldNotBeTarget() && (i.HasType(CardType.Field | CardType.Continuous | CardType.Equip) || i.IsFacedown())) > 0)
        {
            ClientCard LastChainCard = Util.GetLastChainCard();
            if (LastChainCard != null && LastChainCard.Controller == 1 && (LastChainCard.Location == CardLocation.MonsterZone || LastChainCard.Location == CardLocation.SpellZone))
                AI.SelectCard(LastChainCard);
            Count.AddCard(Card.Id);
            return true;
        }
        return false;
    }

    private bool Effect_Firewall_Darkfluid_Neo()
    {
        if (CanUseShifterBanish())
            return false;
        return Duel.Player == 0 || (
            HasDarkfluidTarget()
            && Duel.LastChainPlayer != 0
        );
    }
}
