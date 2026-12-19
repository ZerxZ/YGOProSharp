namespace WindBot.Game.AI.Decks;

internal partial class ExosisterExecutor
{
    public bool DefaultExosisterTransform()
    {
        List<int> canTransformList = new List<int>
        {
            CardId.ExosisterElis, CardId.ExosisterStella, CardId.ExosisterIrene, CardId.ExosisterSophia, CardId.ExosisterMartha
        };
        if (Card.IsDisabled() || !canTransformList.Contains(Card.Id))
        {
            return false;
        }
        List<int> checkTransformCode = new List<int>{
            Util.GetStringId(CardId.ExosisterElis, 1),
            Util.GetStringId(CardId.ExosisterStella, 1),
            Util.GetStringId(CardId.ExosisterIrene, 1),
            Util.GetStringId(CardId.ExosisterSophia, 1),
            Util.GetStringId(CardId.ExosisterMartha, 1)
        };
        if (!checkTransformCode.Contains(ActivateDescription) && ActivateDescription != -1)
        {
            return false;
        }

        // mikailis
        if (!Bot.HasInMonstersZone(CardId.ExosisterMikailis) && !mikailisEffect1Activated && (Duel.Player == 1 || !mikailisEffect3Activated)
            && !transformDestList.Contains(CardId.ExosisterMikailis) && Bot.HasInExtra(CardId.ExosisterMikailis))
        {
            exosisterTransformEffectList.Add(Card.Id);
            transformDestList.Add(CardId.ExosisterMikailis);
            return true;
        }

        // kaspitell on bot's turn
        if (!Bot.HasInMonstersZone(CardId.ExosisterKaspitell) && !kaspitellEffect3Activated && Duel.Player == 0
            && !transformDestList.Contains(CardId.ExosisterKaspitell) && Bot.HasInExtra(CardId.ExosisterKaspitell))
        {
            exosisterTransformEffectList.Add(Card.Id);
            transformDestList.Add(CardId.ExosisterKaspitell);
            return true;
        }

        // gibrine
        if (!Bot.HasInMonstersZone(CardId.ExosisterGibrine) && !gibrineEffect1Activated
            && !transformDestList.Contains(CardId.ExosisterGibrine) && Bot.HasInExtra(CardId.ExosisterGibrine))
        {
            exosisterTransformEffectList.Add(Card.Id);
            transformDestList.Add(CardId.ExosisterGibrine);
            return true;
        }

        // asophiel
        if (!Bot.HasInMonstersZone(CardId.ExosisterAsophiel) && !asophielEffect1Activated
            && !transformDestList.Contains(CardId.ExosisterAsophiel) && Bot.HasInExtra(CardId.ExosisterAsophiel))
        {
            exosisterTransformEffectList.Add(Card.Id);
            transformDestList.Add(CardId.ExosisterAsophiel);
            return true;
        }

        // kaspitell on bot's turn
        if (!Bot.HasInMonstersZone(CardId.ExosisterKaspitell) && !kaspitellEffect1Activated
            && !transformDestList.Contains(CardId.ExosisterKaspitell) && Bot.HasInExtra(CardId.ExosisterKaspitell))
        {
            exosisterTransformEffectList.Add(Card.Id);
            transformDestList.Add(CardId.ExosisterKaspitell);
            return true;
        }

        return false;
    }

    public bool ExosisterArmentActivate()
    {
        if (Bot.LifePoints <= 800) return false;
        var target = Duel.LastChainPlayer == 1
            ? Duel.LastChainTargets.FirstOrDefault(c => c.Controller == 0 && c.Location == CardLocation.MonsterZone
                && c.IsFaceup() && c.HasSetcode(SetcodeExosister))
            : null;
        if (target == null)
        {
            if (Duel.Player == 0 && !NeedsXyzPartner(CardLocation.Extra)) return false;
            var choices = Bot.GetMonsters().Where(c => c.IsFaceup() && c.HasSetcode(SetcodeExosister) && !c.HasType(CardType.Xyz)).ToList();
            if (choices.Count == 0) return false;
            choices.Sort(CardContainer.CompareCardAttack);
            target = choices[0];
        }
        int id = ArmentDestinations().FirstOrDefault(code => !Bot.HasInMonstersZone(code)
            && !transformDestList.Contains(code) && Bot.HasInExtra(code));
        if (id == 0) return false;
        if (Card.Location != CardLocation.SpellZone) SelectSTPlace(null, true);
        AI.SelectCard(target);
        transformDestList.Add(id);
        return true;
    }

    private IEnumerable<int> ArmentDestinations()
    {
        if (!mikailisEffect1Activated && (Duel.Player == 1 || !mikailisEffect3Activated)) yield return CardId.ExosisterMikailis;
        if (!kaspitellEffect3Activated && Duel.Player == 0) yield return CardId.ExosisterKaspitell;
        if (!gibrineEffect1Activated) yield return CardId.ExosisterGibrine;
        if (!asophielEffect1Activated) yield return CardId.ExosisterAsophiel;
        if (!kaspitellEffect1Activated) yield return CardId.ExosisterKaspitell;
    }
}
