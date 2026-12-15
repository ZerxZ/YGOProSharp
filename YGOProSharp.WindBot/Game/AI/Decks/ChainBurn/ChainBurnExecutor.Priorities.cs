namespace WindBot.Game.AI.Decks;

public partial class ChainBurnExecutor
{
    public int[] all_List() =>
    [
        CardId.SandaionTheTimelord, CardId.MichionTimelord, CardId.Mathematician,
        CardId.DiceJar, CardId.CardcarD, CardId.BattleFader,
        CardId.AbouluteKingBackJack, CardId.PotOfDesires, CardId.CardOfDemise,
        CardId.PotOfDuality, CardId.ChainStrike, CardId.Waboku,
        CardId.SecretBlast, CardId.JustDesserts, CardId.OjamaTrio,
        CardId.SectetBarrel, CardId.ThreateningRoar, CardId.Ceasefire,
        CardId.RecklessGreed, CardId.MagicCylinder, CardId.BalanceOfJudgment,
        CardId.BlazingMirrorForce, CardId.RingOfDestruction, CardId.AccuulatedFortune,
    ];

    public int[] AbouluteKingBackJack_List_1() =>
    [
        CardId.BlazingMirrorForce, CardId.Waboku, CardId.ThreateningRoar,
        CardId.MagicCylinder, CardId.RingOfDestruction, CardId.RecklessGreed,
        CardId.SecretBlast, CardId.JustDesserts, CardId.OjamaTrio,
        CardId.SectetBarrel, CardId.Ceasefire, CardId.BalanceOfJudgment,
        CardId.AccuulatedFortune,
    ];

    public int[] AbouluteKingBackJack_List_2() =>
    [
        CardId.MichionTimelord, CardId.SandaionTheTimelord, CardId.PotOfDesires,
        CardId.Mathematician, CardId.DiceJar, CardId.CardcarD,
        CardId.BattleFader, CardId.BlazingMirrorForce, CardId.Waboku,
        CardId.ThreateningRoar, CardId.MagicCylinder, CardId.RingOfDestruction,
        CardId.RecklessGreed, CardId.SecretBlast, CardId.JustDesserts,
        CardId.OjamaTrio, CardId.SectetBarrel, CardId.Ceasefire,
        CardId.BalanceOfJudgment, CardId.AccuulatedFortune,
    ];

    public int[] now_List() =>
    [
        CardId.Waboku, CardId.SecretBlast, CardId.JustDesserts,
        CardId.SectetBarrel, CardId.ThreateningRoar, CardId.Ceasefire,
        CardId.RecklessGreed, CardId.RingOfDestruction,
    ];

    public int[] pot_list() =>
    [
        CardId.PotOfDesires, CardId.MichionTimelord, CardId.SandaionTheTimelord,
        CardId.BattleFader, CardId.Waboku, CardId.ThreateningRoar,
        CardId.MagicCylinder, CardId.BlazingMirrorForce, CardId.RingOfDestruction,
    ];
}
