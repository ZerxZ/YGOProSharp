namespace WindBot.Game.AI.Decks;

public partial class LightswornShaddoldinosour
{
    // all Shaddoll
    private bool SinisterShadowGameseff()
    {
        if (Bot.HasInGraveyard(CardId.ShaddollFusion))
            AI.SelectCard(CardId.ShaddollCore);
        else
            AI.SelectCard(new[]
            {
                CardId.ShaddollBeast,
            });
        return true;
    }

    private bool ShaddollCoreeff()
    {
        if (Card.Location == CardLocation.SpellZone)
        {
            if (Duel.Player == 1 && Bot.BattlingMonster == null && Duel.Phase == DuelPhase.BattleStart || DefaultOnBecomeTarget())
            {
                Logger.DebugWriteLine("+++++++++++ShaddollCoreeffdododoo++++++++++");
                AI.SelectPosition(CardPosition.FaceUpDefence);
                return true;
            }
            return false;
        }
        return true;
    }

    private bool ShaddollSquamataeff()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            if (Enemy.GetMonsterCount() == 0) return false;
            AI.SelectCard(Util.GetBestEnemyMonster());
        }
        else
        {
            bool followsConstruct = Util.ChainContainsCard(CardId.ElShaddollConstruct);
            void SelectMill(int id)
            {
                if (followsConstruct) AI.SelectNextCard(id);
                else AI.SelectCard(id);
            }

            if (!Bot.HasInHand(CardId.ShaddollFusion) && Bot.HasInGraveyard(CardId.ShaddollFusion)) SelectMill(CardId.ShaddollCore);
            if (!ShaddollBeast_used) SelectMill(CardId.ShaddollBeast);
            else if (!ShaddollFalco_used) SelectMill(CardId.ShaddollFalco);
            else if (!ShaddollHedgehog_used) SelectMill(CardId.ShaddollHedgehog);
        }
        ShaddollSquamata_used = true;
        return true;
    }

    private bool ShaddollBeasteff()
    {
        ShaddollBeast_used = true;
        return true;
    }

    private bool ShaddollFalcoeff()
    {
        ShaddollFalco_used = true;
        if (Card.Location != CardLocation.MonsterZone)
            return true;
        else
        {
            AI.SelectCard(
                CardId.ElShaddollConstruct,
                CardId.ElShaddollShekhinaga,
                CardId.ElShaddollGrysra,
                CardId.ElShaddollWinda,
                CardId.ShaddollSquamata
                );
        }
        return true;
    }

    private bool ShaddollHedgehogeff()
    {
        ShaddollHedgehog_used = true;
        if (Card.Location != CardLocation.MonsterZone)
        {
            if (Util.ChainContainsCard(CardId.ElShaddollConstruct))
            {
                AI.SelectNextCard(
                    CardId.ShaddollFalco,
                    CardId.ShaddollSquamata,
                    CardId.ShaddollDragon
                    );
            }
            else
            {
                AI.SelectCard(
                    CardId.ShaddollSquamata,
                    CardId.ShaddollDragon
                    );
            }
        }
        else
        {
            AI.SelectCard(
                CardId.ShaddollFusion,
                CardId.SinisterShadowGames
                );
        }
        return true;
    }

    private bool ShaddollDragoneff()
    {
        if (Card.Location == CardLocation.MonsterZone)
        {
            ClientCard target = Util.GetBestEnemyCard();
            AI.SelectCard(target);
            ShaddollDragon_used = true;
            return true;
        }
        else
        {
            if (Enemy.GetSpellCount() == 0) return false;
            ClientCard target = Util.GetBestEnemySpell();
            AI.SelectCard(target);
            ShaddollDragon_used = true;
            return true;
        }
    }
}
