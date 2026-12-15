namespace WindBot.Game.AI.Decks;

internal partial class RadiantTyphoonExecutor
{
    private bool CanActivateAscendanceNow()
    {
        if (!Card.IsCode(CardId.RadiantTyphoonAscendance))
        {
            return true;
        }

        // Ascendance is a late engine action. If the server still offers a
        // direct hand Special Summon for Swen, Dachs, or Meghala, let that
        // summon happen first even when Ascendance is also being offered as
        // the MST starter against opposing backrow.
        if (HasDirectSmallRadiantSpecialSummonNow())
        {
            return false;
        }

        // Other Radiant Quick-Play Spells have priority over Ascendance. Use
        // the visible hand/field cards here because this is the same
        // late-activation policy used by the existing main-phase logic.
        if (Bot.Hand.Concat(Bot.GetSpells()).Any(c => c != Card && IsRadiantQuickPlay(c)))
        {
            return false;
        }

        return true;
    }

    private bool CanActivateAscendanceForMandateChain()
    {
        if (!Card.IsCode(CardId.RadiantTyphoonAscendance))
        {
            return true;
        }

        if (!CanActivateAscendanceInCurrentTurn())
        {
            return false;
        }

        // On the opponent's turn this is an immediate interaction line:
        // Ascendance enters the chain so MST can destroy it and enable
        // Mandate's negation. Do not apply Ascendance's normal late-engine
        // ordering against other Radiant Quick-Plays or direct hand Special
        // Summons here. The server has already offered the activation, and
        // CanActivateAscendanceInCurrentTurn still enforces the opponent-turn
        // revive-only resource, zone, usage and same-chain restrictions.
        if (Duel.Player == 1)
        {
            return true;
        }

        return CanActivateAscendanceNow();
    }

    private bool CanActivateAscendanceInCurrentTurn()
    {
        if (!Card.IsCode(CardId.RadiantTyphoonAscendance))
        {
            return true;
        }

        if (Duel.Player != 0 && (Bot.GetMonsterCount() >= 5 || !HasRadiantReviveTarget()))
        {
            return false;
        }

        if (Duel.Player != 0 && _quickPlay.Used(CardId.RadiantTyphoonAscendance, 2))
        {
            return false;
        }

        return !IsInChainWithOwnRadiantEffect();
    }

    private bool CanActivateVisionInCurrentTurn()
    {
        if (!Card.IsCode(CardId.RadiantTyphoonVision))
        {
            return true;
        }

        return !IsInChainWithOwnRadiantMonsterEffect();
    }

    private bool IsInChainWithOwnRadiantEffect()
    {
        return Duel.CurrentChainInfo.Any(chain => chain.ActivatePlayer == 0 &&
            (IsOwnRadiantMonsterEffectChain(chain) ||
             chain.IsActivateCode(CardId.RadiantTyphoonChant,
                 CardId.RadiantTyphoonVision, CardId.RadiantTyphoonAscendance)));
    }

    private bool IsInChainWithOwnRadiantMonsterEffect()
    {
        return Duel.CurrentChainInfo.Any(IsOwnRadiantMonsterEffectChain);
    }

    private bool IsOwnRadiantMonsterEffectChain(ChainInfo chain)
    {
        if (chain == null || chain.ActivatePlayer != 0)
        {
            return false;
        }

        if (chain.IsActivateCode(CardId.RadiantTyphoonFonixTheGreatFlame,
            CardId.RadiantTyphoonVaruroonTheVibrantVortex,
            CardId.RadiantTyphoonKrosea, CardId.RadiantTyphoonSwen,
            CardId.RadiantTyphoonDachs, CardId.RadiantTyphoonMeghala,
            CardId.RadiantTyphoonVaruroonTheMarineEidolon))
        {
            return true;
        }

        if (!chain.HasType(CardType.Monster))
        {
            return false;
        }

        if (chain.RelatedCard != null && IsRadiantCard(chain.RelatedCard))
        {
            return true;
        }

        return false;
    }
}
