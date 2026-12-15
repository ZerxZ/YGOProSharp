namespace WindBot.Game.AI.Decks;

public partial class MalissOCGExecutor
{
    private bool SP_Splash_Mage()
    {
        bool useRedRansom = Bot.HasInMonstersZone(CardId.Maliss_Red_Ransom)
            && Count.CheckCardRemoved(CardId.Maliss_Red_Ransom)
            && Bot.GetMonsterCount() == 2
            && Count.CheckCard(CardId.Maliss_White_Binder);
        List<ClientCard> candidates = Bot.GetFaceupMonsters().Where(card => card.HasRace(CardRace.Cyberse)
            && (!card.HasType(CardType.Link) || card.LinkCount < 3 || (useRedRansom && card.IsCode(CardId.Maliss_Red_Ransom))))
            .OrderBy(card => card.HasType(CardType.Link) ? 1 : 0)
            .ToList();
        List<ClientCard> linkMaterials = Util.GetLinkMaterials(candidates, 2, 2, 2).FirstOrDefault();
        if (linkMaterials == null) return false;

        bool chk = false;
        if (CanUseShifterBanish())
            chk = Bot.Graveyard.Any(i => i.HasType(CardType.Monster) && i.HasRace(CardRace.Cyberse) && !i.HasType(CardType.Link));
        else
            chk = true;

        if (chk)
        {
            AI.SelectMaterials(linkMaterials);
        }
        return chk;
    }

    private bool SP_Cyberse_Wicckid()
    {
        if (!Count.CheckCard(CardId.Artifact_Lancea))
            return false;
        if (!Count.CheckCard(CardId.Dimension_Shifter) && !Bot.Graveyard.Any(i => i.HasRace(CardRace.Cyberse)))
            return false;
        if (Bot.HasInHand(CardId.Backup_Ignister) || !Count.CheckCard(CardId.Backup_Ignister))
            return false;
        List<ClientCard> candidates = Bot.GetMonsters().Where(card => card.IsFaceup() && card.HasRace(CardRace.Cyberse))
            .OrderBy(card => card.Sequence > 4 ? 0 : 1)
            .ThenBy(card => card.HasType(CardType.Link) ? 1 : 0)
            .ThenBy(card => card.Attack)
            .ToList();
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(candidates, 2, 2, 2)
            .FirstOrDefault(materials =>
                (Bot.MonsterZone[5] == null || materials.Contains(Bot.MonsterZone[5]))
                && (Bot.MonsterZone[6] == null || materials.Contains(Bot.MonsterZone[6]))
                && (Enemy.MonsterZone[5] == null || Enemy.MonsterZone[6] == null));
        if (selectedMaterials == null) return false;
        if (Bot.GetMonsters().Any(i => i.IsFaceup() && i.Level <= 4 && i.HasRace(CardRace.Cyberse))
                && Bot.GetMonsterCount() == 3 && Count.CheckCard(CardId.Backup_Ignister) && Bot.Hand.Count > 0
                    && Bot.HasInExtra(CardId.Maliss_Hearts_Crypter) && Bot.HasInExtra(CardId.Link_Decoder))
        {
            AI.SelectMaterials(selectedMaterials);
            return true;
        }
        if (Bot.GetFaceupMonsters().Count(i => !i.HasType(CardType.Link) || i.LinkCount < 2) < 2
            || (Bot.MonsterZone[5] != null && Bot.MonsterZone[5].HasType(CardType.Link) && Bot.MonsterZone[5].LinkCount > 3)
            || (Bot.MonsterZone[6] != null && Bot.MonsterZone[6].HasType(CardType.Link) && Bot.MonsterZone[6].LinkCount > 3))
            return false;
        if ((Bot.HasInHand(CardId.Backup_Ignister) && Count.CheckCard(CardId.Backup_Ignister) && Bot.GetMonstersInMainZone().Count() < 5)
            || (Bot.HasInHand(CardId.Wizard_Ignister) && Count.CheckCard(CardId.Wizard_Ignister)
                && Bot.Graveyard.Any(i => i.HasRace(CardRace.Cyberse) && i.HasAttribute(CardAttribute.Dark))
                    && Bot.Graveyard.Count(i => i.HasRace(CardRace.Cyberse)) > 1
                        && Bot.GetMonstersInMainZone().Count() < 4)
            || (Bot.HasInHand(CardId.Maliss_March_Hare) && Count.CheckCard(CardId.Maliss_March_Hare)
                && Check_Maliss_March_Hare(CardLocation.Hand)
                    && Bot.Graveyard.Count(i => i.HasRace(CardRace.Cyberse)) > 1
                        && Bot.GetMonstersInMainZone().Count() < 4)
        )
        {
            AI.SelectMaterials(selectedMaterials);
            return true;
        }
        return false;
    }

    private bool Effect_Haggard_Lizardose()
    {
        return Bot.Graveyard.Any(i => i.HasType(CardType.Monster) && i.Attack <= 2000);
    }

    private bool SP_Haggard_Lizardose()
    {
        List<ClientCard> cards = Bot.GetFaceupMonsters().Where(i => !i.HasType(CardType.Link) || i.LinkCount < 2)
            .GroupBy(i => i.Id)
            .Select(i => i.First())
            .ToList();
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(cards, 2, 2, 2).FirstOrDefault();
        if (selectedMaterials == null)
            return false;
        if (CanUseShifterBanish() && cards.Any(i => i.HasSetcode(SetCode.Maliss) && Count.CheckCardRemoved(i.Id)))
        {
            List<ClientCard> materials = cards.Where(i => Count.CheckCardRemoved(i.Id) && i.HasSetcode(SetCode.Maliss)).ToList();
            materials.AddRange(cards.Where(i => !Count.CheckCardRemoved(i.Id) && i.HasSetcode(SetCode.Maliss)));
            materials.AddRange(cards.Where(i => !i.HasSetcode(SetCode.Maliss)));
            selectedMaterials = Util.GetLinkMaterials(materials, 2, 2, 2).FirstOrDefault();
            if (selectedMaterials == null) return false;
            AI.SelectMaterials(selectedMaterials);
            return true;
        }
        if (Bot.HasInExtra(CardId.Splash_Mage))
            return false;
        bool chk = false;
        if (CanUseShifterBanish())
            chk = Bot.Graveyard.Any(i => i.HasType(CardType.Monster) && i.BaseAttack <= 2000 && Count.CheckCardRemoved(i.Id) && Count.CheckCard(i.Id) && i.HasSetcode(SetCode.Maliss));
        else
            chk = Bot.GetMonsters().Any(i => i.HasType(CardType.Monster) && Count.CheckCardRemoved(i.Id) && i.BaseAttack <= 2000 && i.HasSetcode(SetCode.Maliss))
                || Bot.Graveyard.Any(i => i.HasType(CardType.Monster) && Count.CheckCardRemoved(i.Id) && i.BaseAttack <= 2000 && i.HasSetcode(SetCode.Maliss));
        if (chk)
        {
            List<ClientCard> materials = cards.Where(i => i.BaseAttack <= 2000 && Count.CheckCardRemoved(i.Id) && i.HasSetcode(SetCode.Maliss)).ToList();
            materials.AddRange(cards.Where(i => !materials.Contains(i)));
            selectedMaterials = Util.GetLinkMaterials(materials, 2, 2, 2).FirstOrDefault();
            if (selectedMaterials == null) return false;
            AI.SelectMaterials(selectedMaterials);
        }
        return chk;
    }

    private bool SP_Link_Decoder()
    {
        List<ClientCard> linkMaterials = Bot.GetMonsters().Where(card => card.IsFaceup() && card.Level > 0
            && card.Level <= 4 && card.HasRace(CardRace.Cyberse)).ToList();
        if (CanUseShifterBanish())
        {
            List<ClientCard> preferred = linkMaterials.Where(card => card.HasSetcode(SetCode.Maliss)
                && Count.CheckCardRemoved(card.Id)).ToList();
            if (preferred.Count > 0)
            {
                AI.SelectMaterials(preferred);
                return true;
            }
            return false;
        }
        if (Bot.HasInHand(CardId.Maliss_March_Hare) && Count.CheckCard(CardId.Maliss_March_Hare)
            && linkMaterials.Any(card => card.HasSetcode(SetCode.Maliss) && Count.CheckCardRemoved(card.Id)))
        {
            AI.SelectMaterials(linkMaterials.Where(card => card.HasSetcode(SetCode.Maliss)
                && Count.CheckCardRemoved(card.Id)).ToList());
            return true;
        }
        if (linkMaterials.Any(card => card.HasSetcode(SetCode.Maliss))
            && Bot.GetFaceupMonsters().Any(card => card.HasSetcode(SetCode.Maliss) && card.LinkCount < 3)
            && Bot.GetFaceupMonsters().Count(card => card.LinkCount < 3) >= 3)
        {
            AI.SelectMaterials(linkMaterials.Where(card => card.HasSetcode(SetCode.Maliss)).ToList());
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.Cyberse_Wicckid) && linkMaterials.Count > 0)
        {
            AI.SelectMaterials(linkMaterials);
            return true;
        }
        if (Bot.HasInMonstersZone(CardId.Backup_Ignister) && Bot.HasInHand(CardId.Wizard_Ignister)
            && linkMaterials.Any(card => card.IsCode(CardId.Backup_Ignister)))
        {
            AI.SelectMaterials(CardId.Backup_Ignister);
            return true;
        }

        return false;
    }

    private bool Summon_Backup_Ignister()
    {
        if (Bot.GetMonsters().Any(i => i.HasType(CardType.Link)))
            return false;
        Count.AddSummon();
        return true;
    }

    private bool SP_Transcode_Talker()
    {
        if (Bot.GetMonsters().Any(i => i.HasSetcode(SetCode.Maliss)))
            return false;
        if (!Bot.GetFaceupMonsters().Any(i => !i.HasType(CardType.Link) || i.LinkCount < 2))
            return false;
        List<ClientCard> faceupEffectMonsters = Bot.GetFaceupMonsters()
            .Where(card => card.HasType(CardType.Effect)
                && (!card.HasType(CardType.Link) || card.LinkCount <= 2))
            .ToList();
        List<ClientCard> link2Materials = faceupEffectMonsters
            .Where(card => card.HasType(CardType.Link) && card.LinkCount == 2)
            .ToList();
        if (link2Materials.Count == 0)
            return false;
        ClientCard preferredLink2 = link2Materials[0];
        int linkedSequence = preferredLink2.Sequence > 4
            ? (preferredLink2.Sequence == 5 ? 1 : 3)
            : preferredLink2.Sequence + 1;
        List<ClientCard> materials = new List<ClientCard> { preferredLink2 };
        materials.AddRange(faceupEffectMonsters.Where(card => card.IsCode(CardId.Link_Decoder)
            && !materials.Contains(card)));
        materials.AddRange(faceupEffectMonsters.Where(card => (!card.HasType(CardType.Link) || card.LinkCount < 2)
            && card.Sequence == linkedSequence && !materials.Contains(card)));
        materials.AddRange(faceupEffectMonsters.Where(card => (!card.HasType(CardType.Link) || card.LinkCount < 2)
            && !materials.Contains(card)));
        materials.AddRange(link2Materials.Where(card => !materials.Contains(card)));
        List<ClientCard> selectedMaterials = Util.GetLinkMaterials(materials, 3, 2, 3,
            card => card.HasType(CardType.Effect)).FirstOrDefault(list =>
                list.Any(card => card.HasType(CardType.Link) && card.LinkCount == 2));
        if (selectedMaterials == null) return false;
        AI.SelectMaterials(selectedMaterials);
        return true;
    }

    private bool Effect_Wizard_Ignister()
    {
        return Card.Location == CardLocation.Hand;
    }
}
