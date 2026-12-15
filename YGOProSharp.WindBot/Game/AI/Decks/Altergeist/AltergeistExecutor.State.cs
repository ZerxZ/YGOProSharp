namespace WindBot.Game.AI.Decks;

public partial class AltergeistExecutor
{

    bool Multifaker_ssfromhand = false;
    bool Multifaker_ssfromdeck = false;
    bool Marionetter_reborn = false;
    bool Hexstia_searched = false;
    bool Meluseek_searched = false;
    bool summoned = false;
    bool Silquitous_bounced = false;
    bool Silquitous_recycled = false;
    bool ss_other_monster = false;
    List<ClientCard> attacked_Meluseek = [];
    List<int> SkyStrike_list = new List<int> {
        CardId.Raye, CardId.Hayate, CardId.Kagari, CardId.Shizuku,
        21623008, 25955749, 63166095, 99550630,
        25733157, 51227866, CardId.Drones_Token-1,98338152,
        24010609, 97616504, 50005218
    };

    List<int> cards_improper = new List<int>
    {
        0,CardId.WakingtheDragon, CardId.SolemnStrike, CardId.Spoofing,   CardId.OneForOne, CardId.PotofDesires,
        CardId.Manifestation, CardId.SecretVillage, CardId.ImperialOrder,   _CardId.HarpiesFeatherDuster, CardId.GR_WC,
        CardId.Protocol, CardId.SolemnJudgment, CardId.Storm, CardId.GO_SR, CardId.Silquitous,
        CardId.MaxxC,  CardId.Impermanence, CardId.Meluseek,   CardId.AB_JS, CardId.Kunquery,
        CardId.Marionetter, CardId.Multifaker
    };

    List<int> normal_counter = new List<int>
    {
        53262004, 98338152, 32617464, 45041488, CardId.SolemnStrike,
        61257789, 23440231, 27354732, 12408276, 82419869, CardId.Impermanence,
        49680980, 18621798, 38814750, 17266660, 94689635,CardId.AB_JS,
        74762582, 75286651, 4810828,  44665365, 21123811, _CardId.CrystalWingSynchroDragon,
        82044279, 82044280, 79606837, 10443957, 1621413,  CardId.Protocol,
        90809975, 8165596,  9753964,  53347303, 88307361, _CardId.GamecieltheSeaTurtleKaiju,
        5818294,  2948263,  6150044,  26268488, 51447164, _CardId.JizukirutheStarDestroyingKaiju,
        97268402
    };

    List<int> should_not_negate = new List<int>
    {
        81275020, 28985331
    };
}
