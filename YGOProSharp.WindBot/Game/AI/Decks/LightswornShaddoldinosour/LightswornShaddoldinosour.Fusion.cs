namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    private bool ShaddollFusioneff()
    {
        if (Bot.GetMonstersInExtraZone().Any(c => c.HasType(CardType.Xyz | CardType.Fusion | CardType.Synchro))) return false;
        if (Enemy.GetMonsters().Any(c => c.IsExtraCard())) return SelectDeckFusion();
        if (Enemy.GetMonsterCount() == 0 && TrySummonWinda()) return true;
        if (!Util.IsOneEnemyBetter() || !Bot.Hand.Concat(Bot.GetMonsters()).Any(c => c.HasAttribute(CardAttribute.Light)))
            return false;
        AI.SelectCard(CardId.ElShaddollConstruct);
        AI.SelectPosition(CardPosition.FaceUpAttack);
        return true;
    }

    private bool TrySummonWinda()
    {
        var dark = Bot.Hand.Concat(Bot.GetMonsters()).Where(c => c.HasAttribute(CardAttribute.Dark)).Take(2).ToList();
        if (dark.Count != 2) return false;
        AI.SelectCard(CardId.ElShaddollWinda);
        AI.SelectMaterials(dark);
        AI.SelectPosition(CardPosition.FaceUpAttack);
        return true;
    }

    private bool SelectDeckFusion()
    {
        AI.SelectCard(CardId.ElShaddollConstruct, CardId.ElShaddollShekhinaga, CardId.ElShaddollGrysra, CardId.ElShaddollWinda);
        int[] materials =
        [
            CardId.ShaddollSquamata, CardId.ShaddollBeast, CardId.ShaddollHedgehog,
            CardId.ShaddollDragon, CardId.ShaddollFalco, CardId.FairyTailSnow
        ];
        // 已用过墓地效果的卡仍可当素材，排在可触发效果的卡之后。
        AI.SelectNextCard(materials.OrderBy(IsSpentShaddoll).ToArray());
        AI.SelectPosition(CardPosition.FaceUpAttack);
        return true;
    }

    private bool IsSpentShaddoll(int id) => id switch
    {
        CardId.ShaddollSquamata => ShaddollSquamata_used,
        CardId.ShaddollBeast => ShaddollBeast_used,
        CardId.ShaddollHedgehog => ShaddollHedgehog_used,
        CardId.ShaddollDragon => ShaddollDragon_used || Enemy.GetSpellCount() == 0,
        CardId.ShaddollFalco => ShaddollFalco_used,
        _ => false
    };

    private bool ElShaddollShekhinagaeff()
    {
        if (Card.Location != CardLocation.MonsterZone)
            return true;
        else
        {
            if (DefaultBreakthroughSkill())
            {
                AI.SelectCard(
                    CardId.ShaddollBeast,
                    CardId.ShaddollSquamata,
                    CardId.ShaddollHedgehog,
                    CardId.ShaddollDragon,
                    CardId.ShaddollFalco
                    );
            }
            else
                return false;
        }
        return true;
    }

    private bool ElShaddollGrysraeff()
    {
        if (Card.Location != CardLocation.MonsterZone)
            return true;
        return true;
    }

    private bool ElShaddollConstructeff()
    {
        if (!ShaddollBeast_used)
            AI.SelectCard(CardId.ShaddollBeast);
        else
            AI.SelectCard(CardId.ShaddollFalco);

        return true;
    }
}
