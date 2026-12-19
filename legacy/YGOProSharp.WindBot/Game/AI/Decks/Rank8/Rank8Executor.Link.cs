namespace WindBot.Game.AI.Decks;

internal partial class Rank8Executor
{
    private bool NemesesCorridorEffect()
    {
        ClientCard banished = Bot.Banished
            .Where(c => c.IsFaceup() && !c.IsCode(CardId.NemesesCorridor))
            .OrderBy(c => c.IsCode(CardId.AleisterTheInvoker) ? 2
                : c.IsCode(CardId.MekkKnightPurpleNightfall) ? 1 : 0)
            .FirstOrDefault();
        if (banished != null)
        {
            AI.SelectCard(banished);
            return true;
        }
        return false;
    }

    private bool SPLittleKnightSummon()
    {
        if (Util.GetProblematicEnemyCard(3001, true) == null)
            return false;

        List<ClientCard> materials = Bot.GetMonsters()
            .Where(c => c.IsFaceup() && c.HasType(CardType.Effect))
            .ToList();

        List<ClientCard> extraDeckMaterials = materials
            .Where(c => c.HasType(CardType.Fusion | CardType.Synchro | CardType.Xyz | CardType.Link))
            .OrderBy(c => c.Attack)
            .ToList();
        ClientCard extraDeckMaterial = extraDeckMaterials
            .FirstOrDefault(c => c.IsDisabled()
                || c.IsCode(CardId.ArtemisTheMagistusMoonMaiden)
                || (c.HasType(CardType.Xyz) && !c.HasXyzMaterial()));
        if (extraDeckMaterial == null)
            extraDeckMaterial = extraDeckMaterials.FirstOrDefault();
        if (extraDeckMaterial == null)
            return false;

        ClientCard otherMaterial = materials
            .Where(c => c != extraDeckMaterial)
            .OrderBy(c => c.Attack)
            .FirstOrDefault();
        if (otherMaterial == null)
            return false;

        AI.SelectMaterials(new List<ClientCard> { extraDeckMaterial, otherMaterial });
        return true;
    }

    private bool SPLittleKnightEffect()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (ActivateDescription == -1 || ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 0))
        {
            var target = Util.GetProblematicEnemyCard(3000, true)
                ?? Util.GetBestEnemyMonster(false, true)
                ?? Enemy.Graveyard.Where(c => c.Id != 0).MaxBy(c => c.Attack);
            if (target == null) return false;
            AI.SelectCard(target);
            return true;
        }

        return ActivateDescription == Util.GetStringId(CardId.SPLittleKnight, 1)
            && Duel.LastChainPlayer == 1 && TemporarilyBanishPair();
    }

    private bool TemporarilyBanishPair()
    {
        var self = Bot.GetMonsters().FirstOrDefault(c => c.IsFaceup() && Util.IsChainTarget(c)) ?? Card;
        var enemy = Util.GetProblematicEnemyCard(0, true);
        if (enemy == null || enemy.Location != CardLocation.MonsterZone || !enemy.IsFaceup())
            enemy = Enemy.GetMonsters().Where(c => c.IsFaceup()).MaxBy(c => c.Attack);
        if (enemy == null) return false;
        AI.SelectCard(self);
        AI.SelectNextCard(enemy);
        return true;
    }
}
