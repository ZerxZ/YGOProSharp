namespace WindBot.Game.AI;

public abstract partial class DefaultExecutor
{
    /// <summary>
    /// Defined:
    /// if monster with code as KEY, other monsters with rules as VALUE won't be targeted for attack.
    /// </summary>
    protected Dictionary<int, Func<ClientCard, bool>> DefenderProtectRule = new Dictionary<int, Func<ClientCard, bool>> {
        {_CardId.BelialMarquisOfDarkness, defender => defender.IsFaceup()},
        {_CardId.ChirubiméPrincessOfAutumnLeaves, defender => defender.HasRace(CardRace.Plant)},
        {_CardId.PerformapalBarokuriboh, defender => true},
        {_CardId.LabrynthArchfiend, defender => defender.HasRace(CardRace.Fiend) && !defender.IsCode(_CardId.LabrynthArchfiend)},
        {_CardId.HarpiesPetDragonFearsomeFireBlast, defender => defender.Level <= 6 && defender.HasSetcode(_Setcode.Harpie)},
        {_CardId.DynaHeroFurHire, defender => defender.HasSetcode(_Setcode.FurHire)},
        {_CardId.Hieracosphinx, defender => defender.IsFacedown()},
        {_CardId.SpeedroidPassinglider, defender => defender.HasSetcode(_Setcode.Speedroid)},
        {_CardId.TyrOfTheNordicChampions, defender => defender.HasSetcode(_Setcode.Nordic)},
        {_CardId.ValkyrianKnight, defender => defender.HasRace(CardRace.Warrior) && !defender.IsCode(_CardId.ValkyrianKnight)},
        {_CardId.Victoria, defender => defender.HasRace(CardRace.Fairy)},
        {_CardId.MadolcheChouxvalier, defender => defender.HasSetcode(_Setcode.Madolche) && !defender.IsCode(_CardId.MadolcheChouxvalier)},
        {_CardId.LadyOfD, defender => defender.HasRace(CardRace.Dragon)},
        {_CardId.MermailAbysslung, defender => defender.HasAttribute(CardAttribute.Water)},
        {_CardId.HarpiesPetBabyDragon, defender => defender.HasSetcode(_Setcode.Harpie) && !defender.IsCode(_CardId.HarpiesPetBabyDragon)},
        {_CardId.HandHoldingGenie, defender => true},
        {_CardId.GolemDragon, defender => defender.HasRace(CardRace.Dragon)},
        {_CardId.MaraudingCaptain, defender => defender.HasRace(CardRace.Warrior)},
        {_CardId.TwilightRoseKnight, defender => defender.HasRace(CardRace.Plant)},
        {_CardId.PerformapalThunderhino, defender => defender.HasSetcode(_Setcode.Performapal)},
        {_CardId.MiracleFlipper, defender => defender.IsFaceup()},
        {_CardId.Decoyroid, defender => defender.IsFaceup()},
        {_CardId.DupeFrog, defender => true},
        {_CardId.AltergeistFifinellag, defender => defender.HasSetcode(_Setcode.Altergeist)},
        {_CardId.BatterymanD, defender => defender.HasRace(CardRace.Thunder) && !defender.IsCode(_CardId.BatterymanD)},
        {_CardId.Watthopper, defender => defender.HasSetcode(_Setcode.Watt) && defender.IsFaceup()},

        {_CardId.EgyptianGodSlime, defender => true},
        {_CardId.DinowrestlerChimeraTWrextle, defender => true},
        {_CardId.DinowrestlerGigaSpinosavate, defender => true},
        {_CardId.ScarredWarrior, defender => defender.HasRace(CardRace.Warrior) && defender.IsFaceup()},
        {_CardId.SharkFortress, defender => true},
        {_CardId.HeroicChampionClaivesolish, defender => true},
        {_CardId.GhostrickAlucard, defender => defender.HasSetcode(_Setcode.Ghostrick) || defender.IsFacedown()},
        {_CardId.MekkKnightCrusadiaAstram, defender => true},
        {_CardId.DinowrestlerKingTWrextle, defender => true},
        {_CardId.NumberF0UtopicFutureZexal, defender => true},
        {_CardId.RaiseMoonHopeSqueezeJackpot, defender => true}
    };

    /// <summary>
    /// Defined:
    /// if monster with KEY on field, and meet VALUE(monster, all monster), it cannot be targeted for attack.
    /// </summary>
    protected Dictionary<int, Func<ClientCard, List<ClientCard>, bool>> DefenderInvisbleRule = new Dictionary<int, Func<ClientCard, List<ClientCard>, bool>> {
        {_CardId.UltimayaTzolkin, (defender, list) => list.Any(monster => !monster.Equals(defender) && monster.HasType(CardType.Synchro))},
        {_CardId.PerformapalMissDirector, (defender, list) => list.Any(monster => monster.HasSetcode(_Setcode.OddEyes))},
        {_CardId.AncientWarriorsMasterfulSunMou, (defender, list) => list.Any(monster => !monster.Equals(defender) && monster.HasSetcode(_Setcode.AncientWarriors))},
        {_CardId.AncientWarriorsVirtuousLiuXuan, (defender, list) => list.Any(monster => !monster.Equals(defender) && monster.HasSetcode(_Setcode.AncientWarriors))},
        {_CardId.CommandKnight, (defender, list) => list.Any(monster => !monster.Equals(defender))},
        {_CardId.HunterOwl, (defender, list) => list.Any(monster => !monster.Equals(defender) && monster.HasAttribute(CardAttribute.Wind))},
        {_CardId.RokketRecharger, (defender, list) => list.Any(monster => monster.IsExtraCard() && monster.HasAttribute(CardAttribute.Dark))},
        {_CardId.EmissaryOfTheOasis, (defender, list) => list.Any(monster => monster.HasType(CardType.Normal) && monster.Level <= 3)},
        {_CardId.Zuttomozaurus, (defender, list) => list.Any(monster => !monster.Equals(defender) && monster.HasRace(CardRace.Dinosaur))},
        {_CardId.Otoshidamashi, (defender, list) => list.Any(monster => !monster.HasType(CardType.Tuner))},
        {_CardId.NaturiaMosquito, (defender, list) => list.Any(monster => !monster.Equals(defender) && monster.HasSetcode(_Setcode.Naturia))},
        {_CardId.RescueACEHydrant, (defender, list) => list.Any(monster => !monster.IsCode(_CardId.RescueACEHydrant) && monster.HasSetcode(_Setcode.RescueACE))},

        {_CardId.MeizenTheBattleNinja, (defender, list) => list.Any(monster => monster.IsFacedown())},
        {_CardId.VindikiteRGenex, (defender, list) => true},
        {_CardId.PrincessCologne, (defender, list) => list.Any(monster => !monster.Equals(defender))},
        {_CardId.Number48ShadowLich, (defender, list) => list.Any(monster => monster.IsCode(_CardId.PhantomToken))},
        {_CardId.DuelLinkDragonTheDuelDragon, (defender, list) => list.Any(monster => monster.IsCode(_CardId.DuelDragonToken))},
        {_CardId.SeleneQueenOfTheMasterMagicians, (defender, list) => list.Any(monster => monster.HasSetcode(_Setcode.Endymion))},

        {_CardId.TheWingedDragonofRaSphereMode, (defender, list) => true},
        {_CardId.SelettriceVaalmonica, (defender, list) => list.Any(monster => !monster.IsCode(_CardId.SelettriceVaalmonica))},
        {_CardId.PerformageTrapezeWitch, (defender, list) => list.Any(monster => !monster.IsCode(_CardId.PerformageTrapezeWitch) && monster.HasSetcode(_Setcode.Performage))},
        {_CardId.PoseidraTheStormingAtlantean, (defender, list) => list.Any(monster => !monster.IsCode(_CardId.PoseidraTheStormingAtlantean))}
    };

    /// <summary>
    /// Decide which card should the attacker attack.
    /// </summary>
    /// <param name="attacker">Card that attack.</param>
    /// <param name="defenders">Cards that defend.</param>
    /// <returns>BattlePhaseAction including the target, or null (in this situation, GameAI will check the next attacker)</returns>
    public override BattlePhaseAction OnSelectAttackTarget(ClientCard attacker, IList<ClientCard> defenders)
    {
        int power = attacker.GetAttackPower();
        int life = Enemy.LifePoints;
        bool canFinish = life > 0 && power >= life;
        if (canFinish && attacker.CanDirectAttack)
            return AI.Attack(attacker, null);

        // 只用公开攻击力估计致胜伤害。RealPower 还可能代表不会被战破，不能当作伤害数值。
        IEnumerable<ClientCard> targets = defenders;
        if (canFinish)
            targets = defenders.OrderByDescending(c => c.IsFaceup() && c.IsAttack() && c.HasAttack
                && c.Attack >= 0 && power - c.Attack >= life);

        ClientCard trade = null;
        foreach (ClientCard defender in targets)
        {
            if (!AttackSelection.CanBattle(this, attacker, defender, power))
                continue;

            if (attacker.RealPower > defender.RealPower)
                return AI.Attack(attacker, defender, expectWin: AttackSelection.Damage(power, defender).HasValue);
            // 先检查其他目标和直攻。队友留下的怪兽不用于主动等攻交换。
            if (attacker.IsLastAttacker && !TagCardSelection.Protected(attacker) && defender.IsAttack()
                && attacker.RealPower > 0 && attacker.RealPower == defender.RealPower)
                trade ??= defender;
        }

        if (AttackSelection.ShouldAttackDirectly(attacker))
            return AI.Attack(attacker, null);
        return trade == null ? null : AI.Attack(attacker, trade);
    }

    /// <summary>
    /// Decide whether to declare attack between attacker and defender.
    /// Can be overrided to update the RealPower of attacker for cards like Honest.
    /// </summary>
    /// <param name="attacker">Card that attack.</param>
    /// <param name="defender">Card that defend.</param>
    /// <returns>false if the attack shouldn't be done.</returns>
    public override bool OnPreBattleBetween(ClientCard attacker, ClientCard defender)
    {
        if (!attacker.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (defender.IsMonsterInvincible() && defender.IsDefense())
                return false;

            if (defender.IsMonsterDangerous())
            {
                bool canIgnoreIt = !attacker.IsDisabled() && (
                    attacker.IsCode(_CardId.UltimateConductorTytanno) && defender.IsDefense() ||
                    attacker.IsCode(_CardId.ElShaddollConstruct) && defender.IsSpecialSummoned ||
                    attacker.IsCode(_CardId.AllyOfJusticeCatastor) && !defender.HasAttribute(CardAttribute.Dark));
                if (!canIgnoreIt)
                    return false;
            }

            if (defender.EquipCards.Any(equip => equip.IsCode(new[] {_CardId.MoonMirrorShield, _CardId.MirrorBarrier}) && !equip.IsDisabled()))
                return false;

            if (!defender.IsDisabled())
            {
                if (defender.IsCode(_CardId.MekkKnightCrusadiaAstram) && defender.IsAttack() && attacker.IsSpecialSummoned)
                    defender.RealPower += attacker.Attack;

                if (defender.IsCode(_CardId.CrystalWingSynchroDragon) && defender.IsAttack() && attacker.Level >= 5)
                    defender.RealPower += attacker.Attack;

                if (defender.IsCode(_CardId.AllyOfJusticeCatastor) && !attacker.HasAttribute(CardAttribute.Dark))
                    return false;

                if (defender.IsCode(_CardId.NumberS39UtopiaTheLightning) && defender.IsAttack() && defender.HasXyzMaterial(2, _CardId.Number39Utopia))
                    defender.RealPower = 5000;

                if (defender.IsCode(_CardId.VampireFraeulein))
                    defender.RealPower += (Enemy.LifePoints > 3000) ? 3000 : (Enemy.LifePoints - 100);

                if (defender.IsCode(_CardId.InjectionFairyLily) && Enemy.LifePoints > 2000)
                    defender.RealPower += 3000;
            }
        }

        if (!defender.IsMonsterHasPreventActivationEffectInBattle())
        {
            if (attacker.IsCode(_CardId.NumberS39UtopiaTheLightning) && !attacker.IsDisabled() && attacker.HasXyzMaterial(2, _CardId.Number39Utopia))
                attacker.RealPower = 5000;

            if (attacker.IsCode(_CardId.EaterOfMillions) && !attacker.IsDisabled())
                attacker.RealPower = 9999;

            if (attacker.IsMonsterInvincible())
                attacker.RealPower = 9999;

            if (attacker.EquipCards.Any(equip => equip.IsCode(_CardId.MoonMirrorShield) && !equip.IsDisabled()))
                attacker.RealPower = defender.RealPower + 100;
        }

        // 同一次攻守比较只获取一次对方怪兽列表，避免为每条保护规则重复构造列表。
        var monsters = Enemy.GetMonsters();
        foreach (var protector in monsters)
        {
            if (protector != defender && protector.IsFaceup() && !protector.IsDisabled()
                && DefenderProtectRule.TryGetValue(protector.Id, out var protects) && protects(defender))
                return false;
        }

        if (attacker.EquipCards.Any(equip => equip.IsCode(_CardId.MoonMirrorShield) && !equip.IsDisabled()))
            attacker.RealPower = defender.RealPower + 100;

        if (!defender.IsDisabled() && DefenderInvisbleRule.TryGetValue(defender.Id, out var hidden)
            && hidden(defender, monsters))
            return false;

        if (monsters.Any(monster => !monster.Equals(defender) && monster.IsCode(_CardId.HamonLordofStrikingThunder) && !monster.IsDisabled() && monster.IsDefense()))
            return false;

        if (defender.OwnTargets.Any(card => card.IsCode(_CardId.PhantomKnightsFogBlade) && !card.IsDisabled()))
            return false;

        if (defender.HasSetcode(_Setcode.EarthboundImmortal) && !defender.IsDisabled())
            return false;

        bool attackHighestMonster =
            Enemy.HasInMonstersZone(_CardId.RockOfTheVanquisher, true) && monsters.Any(card => card.HasSetcode(_Setcode.VanquishSoul)) ||
            Enemy.HasInMonstersZone(_CardId.GladiatorBeastDomitianus, true) || Enemy.HasInMonstersZone(_CardId.PatricianOfDarkness) ||
            Enemy.HasInMonstersZone(_CardId.DictatorOfD, true) && monsters.Any(card => card.HasSetcode(_Setcode.BlueEyes));
        if (attackHighestMonster)
        {
            if (defender.HasPosition(CardPosition.FaceDown))
                return false;
            if (monsters.Any(card => card.IsFaceup() && card.Attack > defender.Attack))
                return false;
        }

        if (Enemy.HasInSpellZone(_CardId.SpiralDischarge, true) && Enemy.HasInMonstersZone(_CardId.GaiaTheDragonChampion) && !defender.IsCode(_CardId.GaiaTheDragonChampion))
            return false;

        if (Enemy.HasInSpellZone(_CardId.CrusadiaVanguard, true) && monsters.Any(card => card.HasSetcode(_Setcode.Crusadia) && card.HasType(CardType.Link)) && !defender.HasType(CardType.Link))
            return false;

        if (defender.IsCode(_CardId.RescueACEHydrant) && !defender.IsDisabled() && monsters.Any(monster => monster.HasSetcode(_Setcode.RescueACE) && !monster.IsCode(_CardId.RescueACEHydrant)))
            return false;

        if (Enemy.HasInSpellZone(_CardId.BarrierOfTheVoicelessVoice, true) && Enemy.HasInMonstersZone(_CardId.LoThePrayersOfTheVoicelessVoice, faceUp: true)
            && monsters.Any(card => card.HasType(CardType.Ritual) && card.IsFaceup()) && !defender.HasType(CardType.Ritual))
            return false;

        if (Enemy.HasInSpellZone(_CardId.ElfnotesRhapsodiaOfMadness, true))
        {
            ClientCard centerMonster = Enemy.MonsterZone[2];
            if (centerMonster != null && defender != centerMonster)
                return false;
        }

        return true;
    }

    public override bool OnSelectBattleReplay()
    {
        if (Bot.BattlingMonster == null)
            return false;
        List<ClientCard> defenders = Duel.Fields[1].GetMonsters();
        if (defenders.Count == 0)
            return true;
        defenders.Sort(CardContainer.CompareDefensePower);
        defenders.Reverse();
        return OnSelectAttackTarget(Bot.BattlingMonster, defenders)?.Action == BattlePhaseAction.BattleAction.Attack;
    }
}
