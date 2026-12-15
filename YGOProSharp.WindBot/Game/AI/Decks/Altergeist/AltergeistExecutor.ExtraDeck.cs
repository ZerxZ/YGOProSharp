namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool TripleBurstDragon_eff()
    {
        if (ActivateDescription != Util.GetStringId(CardId.TripleBurstDragon, 0)) return false;
        return (Duel.LastChainPlayer != 0);
    }

    public bool TripleBurstDragon_ss()
    {
        if (!Enemy.HasInGraveyard(CardId.Raye))
        {
            ClientCard self_best = Util.GetBestBotMonster(true);
            int self_power = (self_best != null) ? self_best.Attack : 0;
            ClientCard enemy_best = Util.GetBestEnemyMonster(true);
            int enemy_power = (enemy_best != null) ? enemy_best.GetDefensePower() : 0;
            if (enemy_power <= self_power) return false;
            Logger.DebugWriteLine("Three: enemy: " + enemy_power.ToString() + ", bot: " + self_power.ToString());
            if (enemy_power >= 2401) return false;
        }
        ;
        foreach (ClientCard card in Bot.GetMonstersInExtraZone())
        {
            if (!card.HasType(CardType.Link)) return false;
        }
        if (Enemy.HasInMonstersZone(CardId.Shizuku) && Enemy.GetGraveyardSpells().Count >= 9) return false;
        List<ClientCard> monsters = Bot.GetFaceupMonsters();
        monsters.Sort(CardContainer.CompareCardAttack);
        ClientCard needlefiber = monsters.FirstOrDefault(card => card.IsCode(CardId.Needlefiber));
        if (needlefiber != null)
        {
            monsters.Remove(needlefiber);
            monsters.Insert(0, needlefiber);
        }
        List<ClientCard> materials = Util.GetLinkMaterials(monsters, 3, 2, 3,
            card => !card.HasType(CardType.Token) && (!card.HasType(CardType.Link) || card.LinkCount < 3)).FirstOrDefault();
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        ss_other_monster = true;
        return true;
    }

    public bool Needlefiber_ss()
    {
        if (!Enemy.HasInGraveyard(CardId.Raye))
        {
            ClientCard self_best = Util.GetBestBotMonster(true);
            int self_power = (self_best != null) ? self_best.Attack : 0;
            ClientCard enemy_best = Util.GetBestEnemyMonster(true);
            int enemy_power = (enemy_best != null) ? enemy_best.GetDefensePower() : 0;
            if (enemy_power < self_power) return false;
            if (Bot.GetMonsterCount() <= 2 && enemy_power >= 2401) return false;
        }
        foreach (ClientCard card in Bot.GetMonstersInExtraZone())
        {
            if (!card.HasType(CardType.Link)) return false;
        }
        List<ClientCard> monsters = Bot.GetFaceupMonsters();
        monsters.Sort(CardContainer.CompareCardAttack);
        List<ClientCard> materials = Util.GetLinkMaterials(monsters, 2, 2, 2,
            card => !card.HasType(CardType.Link) || card.LinkCount <= 2)
            .FirstOrDefault(list => list.Any(card => card.IsTuner()));
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        ss_other_monster = true;
        return true;
    }

    public bool Needlefiber_eff()
    {
        AI.SelectCard(
            CardId.GR_WC,
            CardId.GO_SR,
            CardId.AB_JS
            );
        return true;
    }

    public bool Borrelsword_ss()
    {
        if (Duel.Phase != DuelPhase.Main1) return false;

        ClientCard self_best = Util.GetBestBotMonster(true);
        int self_power = (self_best != null) ? self_best.Attack : 0;
        ClientCard enemy_best = Util.GetBestEnemyMonster(true);
        int enemy_power = (enemy_best != null) ? enemy_best.GetDefensePower() : 0;
        if (enemy_power < self_power) return false;

        foreach (ClientCard card in Bot.GetMonstersInExtraZone())
        {
            if (!card.HasType(CardType.Link)) return false;
        }

        List<ClientCard> bot_monster = Bot.GetFaceupMonsters();
        bot_monster.Sort(CardContainer.CompareCardAttack);
        List<ClientCard> materials = Util.GetLinkMaterials(bot_monster, 4, 3, 4,
            card => card.HasType(CardType.Effect) && (!card.HasType(CardType.Link) || card.LinkCount < 3)).FirstOrDefault();
        if (materials == null) return false;
        AI.SelectMaterials(materials);
        ss_other_monster = true;
        return true;
    }

    public bool Borrelsword_eff()
    {
        if (ActivateDescription == -1) return true;
        else if ((Duel.Phase > DuelPhase.Main1 && Duel.Phase < DuelPhase.Main2) || Util.IsChainTarget(Card))
        {
            List<ClientCard> enemy_list = Enemy.GetMonsters();
            enemy_list.Sort(CardContainer.CompareCardAttack);
            enemy_list.Reverse();
            foreach (ClientCard card in enemy_list)
            {
                if (card.HasPosition(CardPosition.Attack) && !card.HasType(CardType.Link))
                {
                    AI.SelectCard(card);
                    return true;
                }
            }
            List<ClientCard> bot_list = Bot.GetMonsters();
            bot_list.Sort(CardContainer.CompareCardAttack);
            //bot_list.Reverse();
            foreach (ClientCard card in bot_list)
            {
                if (card.HasPosition(CardPosition.Attack) && !card.HasType(CardType.Link))
                {
                    AI.SelectCard(card);
                    return true;
                }
            }
        }
        return false;
    }
}
