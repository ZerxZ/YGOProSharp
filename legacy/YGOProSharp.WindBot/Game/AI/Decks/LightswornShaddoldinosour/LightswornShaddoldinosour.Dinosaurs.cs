namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool UltimateConductorTytannoeff()
    {
        if (Duel.Phase == DuelPhase.BattleStart)
        {
            AI.SelectYesNo(true);
            return true;
        }
        if (Duel.Phase != DuelPhase.Main1) return false;
        if (Duel.Player == 0 && !Enemy.GetMonsters().Any(c => c.Attack > 2500 || c == Enemy.MonsterZone.GetDangerousMonster()))
            return false;

        IList<int> targets = new[] {
            CardId.OvertexCoatls,
            CardId.ShaddollBeast,
            CardId.ShaddollSquamata,
            CardId.ShaddollHedgehog,
            CardId.ShaddollDragon,
            CardId.ShaddollFalco,
            CardId.GlowUpBulb,
            CardId.PlaguespreaderZombie,
            CardId.FairyTailSnow,
            CardId.KeeperOfDragonicMagic,
            CardId.DogorantheMadFlameKaiju,
            CardId.GamecieltheSeaTurtleKaiju,
            CardId.RadiantheMultidimensionalKaiju,
            CardId.GiantRex,
            CardId.ShaddollCore,
            CardId.SouleatingOviraptor,
            CardId.Raiden,
            CardId.Lumina,
            CardId.AshBlossom,
            CardId.GhostOgre,
            CardId.MaxxC,
        };

        if (!Bot.HasInHand(targets) && !Bot.HasInMonstersZone(targets)) return false;
        AI.SelectCard(targets);
        return true;
    }

    private bool UltimateConductorTytannosp()
    {
        Pillused = true;
        foreach (ClientCard card in Bot.GetMonsters())
        {
            if (card.IsCode(CardId.UltimateConductorTytanno) && card.IsFaceup())
                return false;
        }
        Ultimate_ss++;
        return true;
    }

    private bool KeeperOfDragonicMagiceff()
    {
        if (ActivateDescription == -1)
        {
            AI.SelectCard(Useless_List());
            return true;
        }
        return true;
    }

    private bool OvertexCoatlseff()
    {
        if (Card.Location == CardLocation.MonsterZone) return false;
        OvertexCoatlseff_used = true;
        return true;
    }

    private bool DoubleEvolutionPilleff()
    {
        if (Pillused || Enemy.GetMonsterCount() == 0) return false;
        if (Bot.GetMonsters().Any(c => c.IsCode(CardId.UltimateConductorTytanno) && c.IsFaceup())) return false;

        Pillused = true;
        // 依次除外两张素材，再选择特召怪兽。放弃发动时不占用后续的选卡队列。
        int[] costs =
        [
            CardId.GiantRex, CardId.DogorantheMadFlameKaiju, CardId.GamecieltheSeaTurtleKaiju,
            CardId.RadiantheMultidimensionalKaiju, CardId.OvertexCoatls, CardId.SouleatingOviraptor, CardId.UltimateConductorTytanno
        ];
        if (Bot.HasInGraveyard(costs))
            AI.SelectCard(CardId.GiantRex, CardId.DogorantheMadFlameKaiju, CardId.OvertexCoatls,
                CardId.GamecieltheSeaTurtleKaiju, CardId.RadiantheMultidimensionalKaiju, CardId.SouleatingOviraptor, CardId.UltimateConductorTytanno);
        else AI.SelectCard(costs);
        AI.SelectNextCard(CardId.ShaddollBeast, CardId.ShaddollDragon, CardId.KeeperOfDragonicMagic,
            CardId.ShaddollSquamata, CardId.SouleatingOviraptor, CardId.Raiden, CardId.Lumina, CardId.ShaddollHedgehog,
            CardId.AshBlossom, CardId.GhostOgre, CardId.ShaddollFalco, CardId.MaxxC,
            CardId.PlaguespreaderZombie, CardId.GlowUpBulb, CardId.FairyTailSnow);
        AI.SelectThirdCard(CardId.UltimateConductorTytanno);
        return true;
    }

    private bool SouleatingOviraptoreff()
    {
        if (!OvertexCoatlseff_used && Bot.HasInDeck(CardId.OvertexCoatls))
        {
            AI.SelectCard(CardId.OvertexCoatls);
            AI.SelectOption(0);
        }
        else
        {
            AI.SelectCard(CardId.UltimateConductorTytanno);
            AI.SelectOption(1);
        }
        return true;
    }
}
