namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{
    public bool G_activate()
    {
        return (Duel.Player == 1) && !DefaultCheckWhetherCardIsNegated(Card);
    }

    public bool NaturalExterio_eff()
    {
        if (Duel.LastChainPlayer != 0)
        {
            AI.SelectCard(
                _CardId.HarpiesFeatherDuster,
                CardId.PotofDesires,
                CardId.OneForOne,
                CardId.GO_SR,
                CardId.AB_JS,
                CardId.GR_WC,
                CardId.MaxxC,
                CardId.Spoofing,
                CardId.SolemnJudgment,
                CardId.SolemnStrike,
                CardId.ImperialOrder,
                CardId.Spoofing,
                CardId.Storm,
                CardId.EvenlyMatched,
                CardId.WakingtheDragon,
                CardId.Impermanence,
                CardId.Marionetter
                );
            return true;
        }
        return false;
    }

    public bool SolemnStrike_activate()
    {
        if (!Should_counter()) return false;
        return (DefaultSolemnStrike() && spell_trap_activate(true));
    }

    public bool SolemnJudgment_activate()
    {
        if (Util.IsChainTargetOnly(Card) && (Bot.HasInHand(CardId.Multifaker) || Multifaker_candeckss())) return false;
        if (!Should_counter()) return false;
        if ((DefaultSolemnJudgment() && spell_trap_activate(true)))
        {
            ClientCard target = Util.GetLastChainCard();
            if (target != null && !target.IsMonster() && !spell_trap_activate(false, target)) return false;
            return true;
        }
        return false;
    }

    public bool Hand_act_eff()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        if (Card.IsCode(CardId.AB_JS) && Util.GetLastChainCard().HasSetcode(0x11e) && Util.GetLastChainCard().Location == CardLocation.Hand) // Danger! archtype hand effect
            return false;
        if (Card.IsCode(CardId.GO_SR) && Card.Location == CardLocation.Hand && Bot.HasInMonstersZone(CardId.GO_SR)) return false;
        return (Duel.LastChainPlayer == 1);
    }

    public bool GR_WC_activate()
    {
        if (DefaultCheckWhetherCardIsNegated(Card)) return false;
        int warrior_count = 0;
        int pendulum_count = 0;
        int link_count = 0;
        int altergeis_count = 0;
        bool has_skystriker_acer = false;
        bool has_tuner = false;
        bool has_level_1 = false;
        foreach (ClientCard card in Enemy.MonsterZone)
        {
            if (card == null) continue;
            if (card.IsCode(CardId.Kagari, CardId.Shizuku, CardId.Hayate, CardId.Raye, CardId.Drones_Token)) has_skystriker_acer = true;
            if (card.HasType(CardType.Pendulum)) pendulum_count++;
            if ((card.Race & (int)CardRace.Warrior) != 0) warrior_count++;
            if (card.IsTuner() && (Enemy.GetMonsterCount() >= 2)) has_tuner = true;
            if (isAltergeist(card)) altergeis_count++;
            if (!card.HasType(CardType.Link) && !card.HasType(CardType.Xyz) && card.Level == 1) has_level_1 = true;
            link_count += (card.HasType(CardType.Link) ? card.LinkCount : 1);
        }
        if (has_skystriker_acer)
        {
            if (!Enemy.HasInBanished(CardId.Kagari) && Bot.HasInExtra(CardId.Kagari))
            {
                AI.SelectCard(CardId.Kagari);
                return true;
            }
            else if (!Enemy.HasInBanished(CardId.Shizuku) && Bot.HasInExtra(CardId.Shizuku))
            {
                AI.SelectCard(CardId.Shizuku);
                return true;
            }
        }
        if (pendulum_count >= 2 && !(Enemy.HasInMonstersZoneOrInGraveyard(CardId.HeavymetalfoesElectrumite) || Enemy.HasInBanished(CardId.HeavymetalfoesElectrumite)) && Bot.HasInExtra(CardId.HeavymetalfoesElectrumite))
        {
            AI.SelectCard(CardId.HeavymetalfoesElectrumite);
            return true;
        }
        if (warrior_count >= 2 && !(Enemy.HasInMonstersZoneOrInGraveyard(CardId.Isolde) || Enemy.HasInBanished(CardId.Isolde)) && Bot.HasInExtra(CardId.Isolde))
        {
            AI.SelectCard(CardId.Isolde);
            return true;
        }
        if (has_tuner && !Enemy.HasInBanished(CardId.Needlefiber) && Bot.HasInExtra(CardId.Needlefiber) && !Enemy.HasInMonstersZone(CardId.Needlefiber))
        {
            AI.SelectCard(CardId.Needlefiber);
            return true;
        }
        if (has_level_1 && !Enemy.HasInHandOrInMonstersZoneOrInGraveyard(CardId.Linkuriboh) && !Enemy.HasInBanished(CardId.Linkuriboh) && Bot.HasInExtra(CardId.Linkuriboh))
        {
            AI.SelectCard(CardId.Linkuriboh);
            return true;
        }
        if (altergeis_count > 0 && !Enemy.HasInBanished(CardId.Hexstia) && Bot.HasInExtra(CardId.Hexstia))
        {
            AI.SelectCard(CardId.Hexstia);
            return true;
        }
        if (link_count >= 4)
        {
            if ((Bot.HasInMonstersZone(CardId.UltimateFalcon) || Bot.HasInMonstersZone(CardId.NaturalExterio)) && !(Enemy.HasInMonstersZoneOrInGraveyard(CardId.Borrelsword) || Enemy.HasInBanished(CardId.Borrelsword)) && Bot.HasInExtra(CardId.Borrelsword))
            {
                AI.SelectCard(CardId.Borrelsword);
                return true;
            }
            if (!(Enemy.HasInMonstersZoneOrInGraveyard(CardId.FWD) || Enemy.HasInBanished(CardId.FWD)) && Bot.HasInExtra(CardId.FWD))
            {
                AI.SelectCard(CardId.FWD);
                return true;
            }
        }

        return false;
    }
}
