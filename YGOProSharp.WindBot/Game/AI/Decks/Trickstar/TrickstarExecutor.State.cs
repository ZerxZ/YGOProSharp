namespace WindBot.Game.AI.Decks;

public partial class TrickstarExecutor
{

    bool NormalSummoned = false;
    ClientCard stage_locked = null;
    bool pink_ss = false;
    bool snake_four_s = false;
    bool tuner_eff_used = false;
    bool crystal_eff_used = false;
    bool white_eff_used = false;
    bool lockbird_useful = false;
    bool lockbird_used = false;
    List<int> currentNegatingIdList = [];
    List<int> SkyStrike_list = new List<int> {
        26077387, 8491308, 63288573, 90673288,
        21623008, 25955749, 63166095, 99550630,
        25733157, 51227866, 52340444,98338152,
        24010609, 97616504, 50005218
    };
}
