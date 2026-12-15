namespace WindBot.Game.AI.Decks;

internal partial class ZoodiacExecutor
{
    private bool ChakanineEffect()
    {
        if (Bot.HasInGraveyard(CardId.Whiptail) || Bot.HasInGraveyard(CardId.Thoroughblade))
        {
            AI.SelectCard(
                CardId.Broadbull,
                CardId.Tigermortar,
                CardId.Chakanine,
                CardId.Thoroughblade,
                CardId.Ratpier,
                CardId.Whiptail
                );
            AI.SelectNextCard(
                CardId.Whiptail,
                CardId.Thoroughblade
                );
            return true;
        }
        return false;
    }

    private bool TigermortarEffect()
    {

        AI.SelectCard(CardId.Chakanine);
        AI.SelectNextCard(CardId.Tigermortar);
        AI.SelectThirdCard(CardId.Ratpier, CardId.Whiptail, CardId.Thoroughblade);
        return true;
    }

    private bool BroadbullEffect()
    {
        AI.SelectCard(
            CardId.Tigermortar,
            CardId.Chakanine,
            CardId.Drident,
            CardId.AleisterTheInvoker,
            CardId.PhotonThrasher
            );
        if (Bot.HasInHand(CardId.Whiptail) && !Bot.HasInHand(CardId.Ratpier))
            AI.SelectNextCard(CardId.Ratpier);
        else
            AI.SelectNextCard(CardId.Whiptail);
        return true;
    }

    private bool RatpierMaterialEffect()
    {
        if (ActivateDescription == Util.GetStringId(CardId.Ratpier, 1))
        {
            AI.SelectPosition(CardPosition.FaceUpDefence);
            return true;
        }
        return false;
    }

    private bool WhiptailEffect()
    {
        if (Duel.Phase is DuelPhase.Main1 or DuelPhase.Main2 || DefaultCheckWhetherCardIsNegated(Card))
            return false;
        var emptyDrident = Bot.GetFaceupMonsters().FirstOrDefault(card =>
            card.IsCode(CardId.Drident) && !card.HasXyzMaterial());
        if (emptyDrident != null)
            AI.SelectCard(emptyDrident);
        else
            AI.SelectCard(CardId.Drident);
        return true;
    }

    private bool RatpierEffect()
    {
        AI.SelectCard(
            CardId.ZoodiacCombo,
            CardId.Thoroughblade,
            CardId.ZoodiacBarrage
            );
        return true;
    }

    private bool DridentEffect()
    {
        if (Duel.LastChainPlayer == 0)
            return false;
        ClientCard target = Util.GetBestEnemyCard(true);
        if (target == null)
            return false;
        AI.SelectCard(
            CardId.Broadbull,
            CardId.Tigermortar,
            CardId.Chakanine,
            CardId.Thoroughblade,
            CardId.Ratpier,
            CardId.Whiptail
            );
        AI.SelectNextCard(target);
        return true;
    }

    private bool DaigustoEmeralEffect()
    {
        AI.SelectCard(
            CardId.Ratpier,
            CardId.AleisterTheInvoker,
            CardId.Whiptail
            );
        AI.SelectNextCard(
            CardId.Ratpier,
            CardId.DaigustoEmeral
            );
        return true;
    }
}
