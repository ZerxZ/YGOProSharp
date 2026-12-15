-- 只示范尤贝尔的起手检索与备选通召。未评分的动作仍按下方规则处理。
deck("ExampleYubelPlans")
    set_deckfile("AI_Yubel")
    plan_search(73628505, 4000, 93729896)
    plan_search(80312545, 3500, 81034083)
        then_summon(81034083, 3400)
        interrupted_summon(27439792, 2500)
    plan_battle(100, 30)

    on_activate(93729896)
    on_summon(81034083)
    add_default("Repos", "DefaultMonsterRepos")
deck_end()
