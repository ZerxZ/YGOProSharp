import { CARD_BITS, EditableDiyCard } from './ygoCardTaxonomy';

export type EgoComposerEntityKind = 'card' | 'skill' | 'relic';
export type EgoSkillSpeedMode = 'rule' | 'chain';
export type EgoTargetPlayerMode = 'self' | 'opponent' | 'both';

export interface EgoComposerConditionSpec {
  id: string;
  kind:
    | 'min_lp'
    | 'max_lp'
    | 'lp_deficit'
    | 'min_turn'
    | 'opp_monsters'
    | 'empty_field'
    | 'opp_chaining'
    | 'has_card';
  amount: number;
  player: EgoTargetPlayerMode;
  zone?: string;
  cardKind?: string;
}

export interface EgoComposerStampSpec {
  id: string;
  key: string;
  name: string;
  badge: string;
  attackDelta: number;
  defenseDelta: number;
  levelDelta: number;
  keywords: string[];
}

export interface EgoComposerActionSpec {
  id: string;
  kind:
    | 'pay_lp'
    | 'discard_hand'
    | 'banish_grave_cost'
    | 'send_self_grave'
    | 'draw'
    | 'search_deck'
    | 'spsummon_zone'
    | 'destroy_monsters'
    | 'banish_monsters'
    | 'bounce_cards'
    | 'boost_atk'
    | 'boost_def'
    | 'damage'
    | 'recover'
    | 'negate_chain'
    | 'grant_keyword'
    | 'add_counter'
    | 'conjure_card'
    | 'apply_stamp';
  amount: number;
  player: EgoTargetPlayerMode;
  zone?: string;
  cardKind?: string;
  cardCode?: number;
  cardName?: string;
  keyword?: string;
  flag?: boolean;
  stampName?: string;
}

export interface EgoComposerSlotSpec {
  id: string;
  trigger: string;
  hardOncePerTurn: boolean;
  oncePerDuel: boolean;
  everyNTriggers: number;
  conditions: EgoComposerConditionSpec[];
  costs: EgoComposerActionSpec[];
  actions: EgoComposerActionSpec[];
}

export interface EgoComposerDocumentState {
  entityKind: EgoComposerEntityKind;
  key: string;
  character: string;
  skillSpeed: EgoSkillSpeedMode;
  relicRarity: 'common' | 'rare' | 'epic' | 'legendary';
  slots: EgoComposerSlotSpec[];
  stamps: EgoComposerStampSpec[];
}

export interface EgoVisualOverlayMeta {
  entityKind: EgoComposerEntityKind;
  skillSpeed?: EgoSkillSpeedMode;
  character?: string;
  relicRarity?: 'common' | 'rare' | 'epic' | 'legendary';
  stamps?: EgoComposerStampSpec[];
}

export interface CompiledComposerOutputs {
  synthesizedDesc: string;
  hintStrings: string[];
  ersSource: string;
  ercSource: string;
  edoLuaSource: string;
  ygoLuaSource: string;
  composerJson: string;
}

export const TRIGGER_CATALOG: {
  value: string;
  label: string;
  forKinds: EgoComposerEntityKind[];
}[] = [
  { value: 'on_activate', label: '魔陷卡发动时 (Activate)', forKinds: ['card'] },
  { value: 'on_summon', label: '通常召唤成功时 (OnSummon)', forKinds: ['card', 'relic'] },
  { value: 'on_spsummon', label: '特殊召唤成功时 (OnSpSummon)', forKinds: ['card', 'relic'] },
  { value: 'on_to_grave', label: '被送去墓地时 (OnToGrave)', forKinds: ['card', 'relic'] },
  { value: 'on_destroyed', label: '被战斗·效果破坏时 (OnDestroyed)', forKinds: ['card'] },
  { value: 'on_battle_destroy', label: '战斗破坏对方怪兽时 (OnBattleDestroy)', forKinds: ['card', 'relic'] },
  { value: 'on_flip', label: '反转时 (OnFlip)', forKinds: ['card'] },
  { value: 'ignition_mzone', label: '主要阶段起动 · 怪兽区 (Ignition)', forKinds: ['card'] },
  { value: 'ignition_szone', label: '主要阶段起动 · 魔陷/场地区 (Ignition)', forKinds: ['card'] },
  { value: 'ignition_grave', label: '主要阶段起动 · 墓地 (Grave Ignition)', forKinds: ['card'] },
  { value: 'quick_free_chain', label: '双方回合二速自由发动 (Quick FreeChain)', forKinds: ['card'] },
  { value: 'when_chaining', label: '对方发动效果时 · 二速连锁 (WhenChaining)', forKinds: ['card'] },
  { value: 'counter_activate', label: '反击陷阱连锁发动 (Counter Trap)', forKinds: ['card'] },
  { value: 'skill_opening', label: '⚡ 决斗开始时 · 自动开场规则 (Opening)', forKinds: ['skill'] },
  { value: 'skill_main', label: '✦ 自己主要阶段 · 主动发动技能 (Skill Main)', forKinds: ['skill'] },
  { value: 'turn_start', label: '☀ 每到自己抽卡前 (Turn Start)', forKinds: ['relic'] },
  { value: 'turn_end', label: '🌙 每到自己结束阶段 (Turn End)', forKinds: ['relic'] },
  { value: 'on_draw', label: '🃏 每次因效果抽卡时 (OnDraw)', forKinds: ['relic'] },
  { value: 'on_damage', label: '💥 每次受到伤害时 (OnDamage)', forKinds: ['relic'] }
];

export const CONDITION_CATALOG: {
  kind: EgoComposerConditionSpec['kind'];
  label: string;
  defaultAmount: number;
}[] = [
  { kind: 'opp_monsters', label: '对方场上怪兽数 ≥ N', defaultAmount: 1 },
  { kind: 'empty_field', label: '自己场上没有怪兽', defaultAmount: 0 },
  { kind: 'min_lp', label: '自己基本分 ≥ N', defaultAmount: 4000 },
  { kind: 'max_lp', label: '自己基本分 ≤ N', defaultAmount: 4000 },
  { kind: 'lp_deficit', label: '基本分比开局减少 ≥ N', defaultAmount: 2000 },
  { kind: 'min_turn', label: '当前回合数 ≥ N', defaultAmount: 2 },
  { kind: 'opp_chaining', label: '对方把效果发动时', defaultAmount: 1 },
  { kind: 'has_card', label: '指定区域存在卡片 ≥ N', defaultAmount: 1 }
];

export const COST_CATALOG: {
  kind: EgoComposerActionSpec['kind'];
  label: string;
  defaultAmount: number;
}[] = [
  { kind: 'pay_lp', label: '支付基本分 (Pay LP)', defaultAmount: 1000 },
  { kind: 'discard_hand', label: '丢弃手卡 (Discard)', defaultAmount: 1 },
  { kind: 'banish_grave_cost', label: '除外墓地卡 (Banish Grave)', defaultAmount: 1 },
  { kind: 'send_self_grave', label: '把自身送去墓地 (Send Self)', defaultAmount: 1 }
];

export const ACTION_CATALOG: {
  kind: EgoComposerActionSpec['kind'];
  label: string;
  badge?: string;
  defaultAmount: number;
}[] = [
  { kind: 'draw', label: '从卡组抽卡 (Draw)', defaultAmount: 1 },
  { kind: 'search_deck', label: '从卡组检索加入手卡 (Search)', defaultAmount: 1 },
  { kind: 'spsummon_zone', label: '从墓地/手卡特殊召唤 (SpSummon)', defaultAmount: 1 },
  { kind: 'destroy_monsters', label: '选怪兽破坏 (Destroy)', defaultAmount: 1 },
  { kind: 'banish_monsters', label: '选对方怪兽除外 (Banish)', defaultAmount: 1 },
  { kind: 'bounce_cards', label: '弹回对方场上卡片 (Bounce)', defaultAmount: 1 },
  { kind: 'boost_atk', label: '自身攻击力上升 (ATK+)', defaultAmount: 800 },
  { kind: 'boost_def', label: '自身守备力上升 (DEF+)', defaultAmount: 800 },
  { kind: 'negate_chain', label: '无效连锁发动并可选破坏 (Negate)', defaultAmount: 1 },
  { kind: 'grant_keyword', label: '赋予能力词条 (贯通/直击/抗性/连击)', defaultAmount: 1 },
  { kind: 'damage', label: '给予效果伤害 (Damage)', defaultAmount: 800 },
  { kind: 'recover', label: '回复基本分 (Recover)', defaultAmount: 1000 },
  { kind: 'add_counter', label: '放置指示物 (Add Counter)', defaultAmount: 1 },
  { kind: 'conjure_card', label: '凭空印制卡牌入场/入手 (Conjure)', badge: 'Ego技能/肉鸽', defaultAmount: 1 },
  { kind: 'apply_stamp', label: '给手卡永久加盖改造印记 (Stamp)', badge: 'Ego肉鸽', defaultAmount: 500 }
];

export const KEYWORD_OPTIONS: { value: string; label: string; luaCode: string; desc: string }[] = [
  {
    value: 'pierce',
    label: '⚡ 守备贯通',
    luaCode: 'EFFECT_PIERCE',
    desc: '向守备表示怪兽攻击的场合，给与攻击力超过那个守备力的数值的战斗伤害'
  },
  {
    value: 'direct_attack',
    label: '🗡 直接攻击',
    luaCode: 'EFFECT_DIRECT_ATTACK',
    desc: '可以直接向对方玩家攻击'
  },
  {
    value: 'indes_battle',
    label: '🛡 战破抗性',
    luaCode: 'EFFECT_INDESTRUCTABLE_BATTLE',
    desc: '不会被战斗破坏'
  },
  {
    value: 'indes_effect',
    label: '✨ 效破抗性',
    luaCode: 'EFFECT_INDESTRUCTABLE_EFFECT',
    desc: '不会被效果破坏'
  },
  {
    value: 'extra_attack',
    label: '⚔ 同战斗阶段二连击',
    luaCode: 'EFFECT_EXTRA_ATTACK',
    desc: '同1次的战斗阶段中可以作2次攻击'
  }
];

let _uidSeq = 1;
export function nextComposerUid(prefix = 'blk'): string {
  _uidSeq += 1;
  return `${prefix}_${Date.now().toString(36)}_${_uidSeq}`;
}

export interface ComposerTemplatePreset {
  id: string;
  title: string;
  tag: string;
  cardPatch: Partial<EditableDiyCard>;
  doc: EgoComposerDocumentState;
}

export const COMPOSER_TEMPLATES: ComposerTemplatePreset[] = [
  {
    id: 'synchro_omni',
    title: '同调王牌 · 特召抽1 + 二速康破',
    tag: '标准卡',
    cardPatch: {
      name: '星辉圣珖龙',
      type: CARD_BITS.MONSTER | CARD_BITS.SYNCHRO | CARD_BITS.EFFECT,
      attribute: 0x10,
      race: 0x2000,
      level: 8,
      attack: 3000,
      defense: 2500
    },
    doc: {
      entityKind: 'card',
      key: 'ego:starlight_holy_dragon',
      character: '',
      skillSpeed: 'rule',
      relicRarity: 'epic',
      slots: [
        {
          id: 's1',
          trigger: 'on_spsummon',
          hardOncePerTurn: true,
          oncePerDuel: false,
          everyNTriggers: 1,
          conditions: [],
          costs: [],
          actions: [{ id: 'a1', kind: 'draw', amount: 1, player: 'self' }]
        },
        {
          id: 's2',
          trigger: 'when_chaining',
          hardOncePerTurn: true,
          oncePerDuel: false,
          everyNTriggers: 1,
          conditions: [{ id: 'c1', kind: 'opp_chaining', amount: 1, player: 'opponent' }],
          costs: [],
          actions: [{ id: 'a2', kind: 'negate_chain', amount: 1, player: 'opponent', flag: true }]
        }
      ],
      stamps: []
    }
  },
  {
    id: 'rogue_stamped_monster',
    title: '肉鸽改造怪兽 · 狂战双刻印',
    tag: '肉鸽单卡刻印',
    cardPatch: {
      name: '烬灭星界狂战士',
      type: CARD_BITS.MONSTER | CARD_BITS.EFFECT,
      attribute: 0x04,
      race: 0x1,
      level: 4,
      attack: 1900,
      defense: 1200
    },
    doc: {
      entityKind: 'card',
      key: 'ego:ember_berserker',
      character: '',
      skillSpeed: 'rule',
      relicRarity: 'epic',
      slots: [
        {
          id: 's1',
          trigger: 'on_battle_destroy',
          hardOncePerTurn: false,
          oncePerDuel: false,
          everyNTriggers: 1,
          conditions: [],
          costs: [],
          actions: [
            { id: 'a1', kind: 'draw', amount: 1, player: 'self' },
            { id: 'a2', kind: 'boost_atk', amount: 600, player: 'self', flag: true }
          ]
        }
      ],
      stamps: [
        {
          id: 'st1',
          key: 'stamp:berserk_800',
          name: '狂战刻印',
          badge: '🔥 ATK+800',
          attackDelta: 800,
          defenseDelta: 0,
          levelDelta: 0,
          keywords: ['pierce']
        },
        {
          id: 'st2',
          key: 'stamp:twin_strike',
          name: '疾风连斩',
          badge: '⚔ 二连击',
          attackDelta: 0,
          defenseDelta: 200,
          levelDelta: 0,
          keywords: ['extra_attack']
        }
      ]
    }
  },
  {
    id: 'skill_destiny_conjure',
    title: '角色技能 · 命运印卡（规则四速）',
    tag: 'Ego专属技能',
    cardPatch: {
      name: '命运印卡：苍穹龙临',
      type: CARD_BITS.SPELL | CARD_BITS.CONTINUOUS,
      attribute: 0x10,
      race: 0,
      level: 0,
      attack: 0,
      defense: 0
    },
    doc: {
      entityKind: 'skill',
      key: 'ego:skill_destiny_conjure',
      character: '海马 / 传奇决斗者',
      skillSpeed: 'rule',
      relicRarity: 'legendary',
      slots: [
        {
          id: 'sk_open',
          trigger: 'skill_opening',
          hardOncePerTurn: false,
          oncePerDuel: true,
          everyNTriggers: 1,
          conditions: [],
          costs: [],
          actions: [{ id: 'ao1', kind: 'recover', amount: 1000, player: 'self' }]
        },
        {
          id: 'sk_main',
          trigger: 'skill_main',
          hardOncePerTurn: true,
          oncePerDuel: true,
          everyNTriggers: 1,
          conditions: [{ id: 'sc1', kind: 'lp_deficit', amount: 2000, player: 'self' }],
          costs: [{ id: 'sco1', kind: 'discard_hand', amount: 1, player: 'self' }],
          actions: [
            {
              id: 'sa1',
              kind: 'conjure_card',
              amount: 1,
              player: 'self',
              zone: 'hand',
              cardCode: 89631139,
              cardName: '青眼白龙'
            },
            {
              id: 'sa2',
              kind: 'apply_stamp',
              amount: 500,
              player: 'self',
              zone: 'hand',
              stampName: '苍穹龙威(ATK+500)'
            }
          ]
        }
      ],
      stamps: []
    }
  },
  {
    id: 'relic_star_watch',
    title: '肉鸽圣遗物 · 星界魔导怀表',
    tag: 'Ego肉鸽圣遗物',
    cardPatch: {
      name: '星界魔导怀表',
      type: CARD_BITS.SPELL | CARD_BITS.EQUIP,
      attribute: 0,
      race: 0,
      level: 0,
      attack: 0,
      defense: 0
    },
    doc: {
      entityKind: 'relic',
      key: 'ego:relic_astral_watch',
      character: '',
      skillSpeed: 'rule',
      relicRarity: 'legendary',
      slots: [
        {
          id: 'rl1',
          trigger: 'on_spsummon',
          hardOncePerTurn: true,
          oncePerDuel: false,
          everyNTriggers: 2,
          conditions: [],
          costs: [],
          actions: [
            { id: 'ra1', kind: 'draw', amount: 1, player: 'self' },
            { id: 'ra2', kind: 'recover', amount: 500, player: 'self' }
          ]
        }
      ],
      stamps: []
    }
  }
];

export function createDefaultComposerDoc(): EgoComposerDocumentState {
  return JSON.parse(JSON.stringify(COMPOSER_TEMPLATES[0].doc));
}

const CIRCLED_NUMS = ['①', '②', '③', '④', '⑤', '⑥', '⑦', '⑧'];

function describePlayerCn(p: EgoTargetPlayerMode): string {
  return p === 'self' ? '自己' : p === 'opponent' ? '对方' : '双方';
}

function describeZoneCn(z?: string): string {
  switch (z) {
    case 'deck':
      return '卡组';
    case 'hand':
      return '手卡';
    case 'mzone':
      return '怪兽区域';
    case 'szone':
      return '魔法与陷阱区域';
    case 'grave':
      return '墓地';
    case 'removed':
      return '除外状态';
    case 'extra':
      return '额外卡组';
    default:
      return '手卡';
  }
}

function describeLocationLua(z?: string): string {
  switch (z) {
    case 'deck':
      return 'LOCATION_DECK';
    case 'hand':
      return 'LOCATION_HAND';
    case 'mzone':
      return 'LOCATION_MZONE';
    case 'szone':
      return 'LOCATION_SZONE';
    case 'grave':
      return 'LOCATION_GRAVE';
    case 'removed':
      return 'LOCATION_REMOVED';
    case 'extra':
      return 'LOCATION_EXTRA';
    default:
      return 'LOCATION_HAND';
  }
}

function describeConditionCn(c: EgoComposerConditionSpec): string {
  switch (c.kind) {
    case 'min_lp':
      return `自己基本分是${c.amount}以上`;
    case 'max_lp':
      return `自己基本分是${c.amount}以下`;
    case 'lp_deficit':
      return `自己基本分比初始减少${c.amount}以上`;
    case 'min_turn':
      return `第${Math.max(1, c.amount)}回合以后`;
    case 'opp_monsters':
      return c.amount <= 1 ? '对方场上有怪兽存在' : `对方场上有${c.amount}只以上怪兽存在`;
    case 'empty_field':
      return '自己场上没有怪兽存在';
    case 'opp_chaining':
      return '对方把魔法·陷阱·怪兽的效果发动时';
    case 'has_card':
      return `${describePlayerCn(c.player)}${describeZoneCn(c.zone)}有${Math.max(1, c.amount)}张以上卡存在`;
  }
}

function describeActionCn(a: EgoComposerActionSpec): string {
  switch (a.kind) {
    case 'pay_lp':
      return `支付${a.amount}基本分`;
    case 'discard_hand':
      return `丢弃${Math.max(1, a.amount)}张手卡`;
    case 'banish_grave_cost':
      return `从自己墓地把${Math.max(1, a.amount)}张卡除外`;
    case 'send_self_grave':
      return '把这张卡送去墓地';
    case 'draw':
      return a.player === 'both'
        ? `双方各自从卡组抽${Math.max(1, a.amount)}张`
        : `${describePlayerCn(a.player)}从卡组抽${Math.max(1, a.amount)}张`;
    case 'search_deck':
      return `从卡组把${Math.max(1, a.amount)}张${
        a.cardKind === 'monster' ? '怪兽' : a.cardKind === 'spell' ? '魔法卡' : a.cardKind === 'trap' ? '陷阱卡' : '卡'
      }加入手卡`;
    case 'spsummon_zone':
      return `从自己${describeZoneCn(a.zone || 'grave')}把1只怪兽特殊召唤`;
    case 'destroy_monsters':
      return a.amount > 0 ? `选对方场上最多${a.amount}只怪兽破坏` : '对方场上的怪兽全部破坏';
    case 'banish_monsters':
      return a.amount > 0 ? `选对方场上最多${a.amount}只怪兽除外` : '对方场上的怪兽全部除外';
    case 'bounce_cards':
      return `选对方场上最多${Math.max(1, a.amount)}张卡回到手卡`;
    case 'boost_atk':
      return `这张卡的攻击力${a.flag ? '' : '直到回合结束时'}上升${a.amount}`;
    case 'boost_def':
      return `这张卡的守备力${a.flag ? '' : '直到回合结束时'}上升${a.amount}`;
    case 'damage':
      return `给与${describePlayerCn(a.player)}基本分${a.amount}伤害`;
    case 'recover':
      return `${describePlayerCn(a.player)}回复${a.amount}基本分`;
    case 'negate_chain':
      return a.flag ? '那个发动无效并破坏' : '那个发动无效';
    case 'grant_keyword': {
      const kw = KEYWORD_OPTIONS.find((k) => k.value === (a.keyword || 'pierce')) || KEYWORD_OPTIONS[0];
      return `这张卡${a.flag ? '' : '直到回合结束时'}${kw.desc}`;
    }
    case 'add_counter':
      return `给这张卡放置${Math.max(1, a.amount)}个魔力指示物`;
    case 'conjure_card':
      return `从决斗外印制1张「${a.cardName || `#${a.cardCode || 89631139}`}」置入自己${describeZoneCn(a.zone || 'hand')}`;
    case 'apply_stamp':
      return `给自己${describeZoneCn(a.zone || 'hand')}的1张卡永久加盖肉鸽印记【${a.stampName || `强化+${a.amount}`}】`;
  }
}

function describeSlotTimingCn(trigger: string): string {
  switch (trigger) {
    case 'on_summon':
      return '这张卡召唤成功';
    case 'on_spsummon':
      return '这张卡特殊召唤成功';
    case 'on_to_grave':
      return '这张卡被送去墓地';
    case 'on_destroyed':
      return '这张卡被破坏';
    case 'on_battle_destroy':
      return '这张卡战斗破坏对方怪兽';
    case 'on_flip':
      return '这张卡反转';
    case 'ignition_mzone':
    case 'ignition_szone':
      return '自己的主要阶段';
    case 'ignition_grave':
      return '墓地的这张卡在自己的主要阶段';
    case 'quick_free_chain':
      return '自己·对方回合';
    case 'when_chaining':
    case 'counter_activate':
      return '';
    default:
      return '';
  }
}

function resolveLuaSlotMeta(trigger: string): {
  typeExpr: string;
  codeExpr: string;
  rangeExpr: string;
  propExpr: string;
} {
  switch (trigger) {
    case 'on_summon':
      return {
        typeExpr: 'EFFECT_TYPE_SINGLE+EFFECT_TYPE_TRIGGER_O',
        codeExpr: 'EVENT_SUMMON_SUCCESS',
        rangeExpr: '',
        propExpr: 'EFFECT_FLAG_DELAY'
      };
    case 'on_spsummon':
      return {
        typeExpr: 'EFFECT_TYPE_SINGLE+EFFECT_TYPE_TRIGGER_O',
        codeExpr: 'EVENT_SPSUMMON_SUCCESS',
        rangeExpr: '',
        propExpr: 'EFFECT_FLAG_DELAY'
      };
    case 'on_to_grave':
      return {
        typeExpr: 'EFFECT_TYPE_SINGLE+EFFECT_TYPE_TRIGGER_O',
        codeExpr: 'EVENT_TO_GRAVE',
        rangeExpr: '',
        propExpr: 'EFFECT_FLAG_DELAY'
      };
    case 'on_destroyed':
      return {
        typeExpr: 'EFFECT_TYPE_SINGLE+EFFECT_TYPE_TRIGGER_O',
        codeExpr: 'EVENT_DESTROYED',
        rangeExpr: '',
        propExpr: 'EFFECT_FLAG_DELAY'
      };
    case 'on_battle_destroy':
      return {
        typeExpr: 'EFFECT_TYPE_SINGLE+EFFECT_TYPE_TRIGGER_O',
        codeExpr: 'EVENT_BATTLE_DESTROYING',
        rangeExpr: '',
        propExpr: 'EFFECT_FLAG_DELAY'
      };
    case 'on_flip':
      return {
        typeExpr: 'EFFECT_TYPE_SINGLE+EFFECT_TYPE_FLIP+EFFECT_TYPE_TRIGGER_O',
        codeExpr: 'EVENT_FLIP',
        rangeExpr: '',
        propExpr: 'EFFECT_FLAG_DELAY'
      };
    case 'ignition_mzone':
      return { typeExpr: 'EFFECT_TYPE_IGNITION', codeExpr: '', rangeExpr: 'LOCATION_MZONE', propExpr: '' };
    case 'ignition_szone':
      return { typeExpr: 'EFFECT_TYPE_IGNITION', codeExpr: '', rangeExpr: 'LOCATION_SZONE', propExpr: '' };
    case 'ignition_grave':
      return { typeExpr: 'EFFECT_TYPE_IGNITION', codeExpr: '', rangeExpr: 'LOCATION_GRAVE', propExpr: '' };
    case 'quick_free_chain':
      return { typeExpr: 'EFFECT_TYPE_QUICK_O', codeExpr: 'EVENT_FREE_CHAIN', rangeExpr: 'LOCATION_MZONE', propExpr: '' };
    case 'when_chaining':
      return { typeExpr: 'EFFECT_TYPE_QUICK_O', codeExpr: 'EVENT_CHAINING', rangeExpr: 'LOCATION_MZONE', propExpr: '' };
    case 'counter_activate':
      return { typeExpr: 'EFFECT_TYPE_ACTIVATE', codeExpr: 'EVENT_CHAINING', rangeExpr: '', propExpr: '' };
    default:
      return { typeExpr: 'EFFECT_TYPE_ACTIVATE', codeExpr: 'EVENT_FREE_CHAIN', rangeExpr: '', propExpr: '' };
  }
}

function emitConditionGuard(c: EgoComposerConditionSpec, isEra: boolean): string {
  const ret = isEra ? 'return false' : 'then return false end';
  switch (c.kind) {
    case 'min_lp':
      return isEra ? `    if (Duel.GetLP(tp) < ${c.amount}) ${ret}` : `\tif Duel.GetLP(tp)<${c.amount} ${ret}`;
    case 'max_lp':
      return isEra ? `    if (Duel.GetLP(tp) > ${c.amount}) ${ret}` : `\tif Duel.GetLP(tp)>${c.amount} ${ret}`;
    case 'lp_deficit':
      return isEra ? `    if (Duel.GetLP(tp) > 8000 - ${c.amount}) ${ret}` : `\tif Duel.GetLP(tp)>8000-${c.amount} ${ret}`;
    case 'min_turn':
      return isEra ? `    if (Duel.GetTurnCount() < ${c.amount}) ${ret}` : `\tif Duel.GetTurnCount()<${c.amount} ${ret}`;
    case 'opp_monsters':
      return isEra
        ? `    if (Duel.GetFieldGroupCount(tp, 0, LOCATION_MZONE) < ${Math.max(1, c.amount)}) ${ret}`
        : `\tif Duel.GetFieldGroupCount(tp,0,LOCATION_MZONE)<${Math.max(1, c.amount)} ${ret}`;
    case 'empty_field':
      return isEra
        ? `    if (Duel.GetFieldGroupCount(tp, LOCATION_MZONE, 0) > 0) ${ret}`
        : `\tif Duel.GetFieldGroupCount(tp,LOCATION_MZONE,0)>0 ${ret}`;
    case 'opp_chaining':
      return isEra
        ? `    if (rp == tp || !Duel.IsChainNegatable(ev)) ${ret}`
        : `\tif rp==tp or not Duel.IsChainNegatable(ev) ${ret}`;
    case 'has_card': {
      const loc = describeLocationLua(c.zone);
      const sLoc = c.player === 'opponent' ? '0' : loc;
      const oLoc = c.player === 'self' ? '0' : loc;
      return isEra
        ? `    if (Duel.GetFieldGroupCount(tp, ${sLoc}, ${oLoc}) < ${Math.max(1, c.amount)}) ${ret}`
        : `\tif Duel.GetFieldGroupCount(tp,${sLoc},${oLoc})<${Math.max(1, c.amount)} ${ret}`;
    }
  }
}

function emitActionLines(a: EgoComposerActionSpec, isEra: boolean): string[] {
  const pExpr = a.player === 'opponent' ? '1-tp' : 'tp';
  const ind = isEra ? '    ' : '\t';
  switch (a.kind) {
    case 'pay_lp':
      return [isEra ? `${ind}Duel.PayLPCost(tp, ${a.amount})` : `${ind}Duel.PayLPCost(tp,${a.amount})`];
    case 'discard_hand':
      return [
        isEra
          ? `${ind}Duel.DiscardHand(tp, null, ${a.amount}, ${a.amount}, REASON_COST | REASON_DISCARD)`
          : `${ind}Duel.DiscardHand(tp,nil,${a.amount},${a.amount},REASON_COST+REASON_DISCARD)`
      ];
    case 'banish_grave_cost':
      return isEra
        ? [
            `${ind}const gCost = Duel.SelectMatchingCard(tp, null, tp, LOCATION_GRAVE, 0, ${a.amount}, ${a.amount}, e.GetHandler())`,
            `${ind}Duel.Remove(gCost, POS_FACEUP, REASON_COST)`
          ]
        : [
            `${ind}local gCost=Duel.SelectMatchingCard(tp,Card.IsAbleToRemoveAsCost,tp,LOCATION_GRAVE,0,${a.amount},${a.amount},e:GetHandler())`,
            `${ind}Duel.Remove(gCost,POS_FACEUP,REASON_COST)`
          ];
    case 'send_self_grave':
      return [isEra ? `${ind}Duel.SendtoGrave(e.GetHandler(), REASON_COST)` : `${ind}Duel.SendtoGrave(e:GetHandler(),REASON_COST)`];
    case 'draw':
      if (a.player === 'both') {
        return isEra
          ? [`${ind}Duel.Draw(tp, ${a.amount}, REASON_EFFECT)`, `${ind}Duel.Draw(1 - tp, ${a.amount}, REASON_EFFECT)`]
          : [`${ind}Duel.Draw(tp,${a.amount},REASON_EFFECT)`, `${ind}Duel.Draw(1-tp,${a.amount},REASON_EFFECT)`];
      }
      return [isEra ? `${ind}Duel.Draw(${pExpr}, ${a.amount}, REASON_EFFECT)` : `${ind}Duel.Draw(${pExpr},${a.amount},REASON_EFFECT)`];
    case 'search_deck':
      return isEra
        ? [
            `${ind}const g = Duel.SelectMatchingCard(tp, null, tp, LOCATION_DECK, 0, 1, ${Math.max(1, a.amount)}, null)`,
            `${ind}Duel.SendtoHand(g, null, REASON_EFFECT)`
          ]
        : [
            `${ind}local g=Duel.SelectMatchingCard(tp,Card.IsAbleToHand,tp,LOCATION_DECK,0,1,${Math.max(1, a.amount)},nil)`,
            `${ind}if #g>0 then Duel.SendtoHand(g,nil,REASON_EFFECT) Duel.ConfirmCards(1-tp,g) end`
          ];
    case 'spsummon_zone': {
      const loc = describeLocationLua(a.zone || 'grave');
      return isEra
        ? [
            `${ind}if (Duel.GetLocationCount(tp, LOCATION_MZONE) > 0) {`,
            `${ind}    const g = Duel.SelectMatchingCard(tp, null, tp, ${loc}, 0, 1, 1, null)`,
            `${ind}    Duel.SpecialSummon(g, 0, tp, tp, false, false, POS_FACEUP)`,
            `${ind}}`
          ]
        : [
            `${ind}if Duel.GetLocationCount(tp,LOCATION_MZONE)<=0 then return end`,
            `${ind}local g=Duel.SelectMatchingCard(tp,Card.IsCanBeSpecialSummoned,tp,${loc},0,1,1,nil,e,0,tp,false,false)`,
            `${ind}if #g>0 then Duel.SpecialSummon(g,0,tp,tp,false,false,POS_FACEUP) end`
          ];
    }
    case 'destroy_monsters':
      return isEra
        ? [
            `${ind}const g = Duel.SelectMatchingCard(tp, null, tp, 0, LOCATION_MZONE, 1, ${Math.max(1, a.amount)}, null)`,
            `${ind}Duel.Destroy(g, REASON_EFFECT)`
          ]
        : [
            `${ind}local g=Duel.SelectMatchingCard(tp,aux.TRUE,tp,0,LOCATION_MZONE,1,${Math.max(1, a.amount)},nil)`,
            `${ind}if #g>0 then Duel.Destroy(g,REASON_EFFECT) end`
          ];
    case 'banish_monsters':
      return isEra
        ? [
            `${ind}const g = Duel.SelectMatchingCard(tp, null, tp, 0, LOCATION_MZONE, 1, ${Math.max(1, a.amount)}, null)`,
            `${ind}Duel.Remove(g, POS_FACEUP, REASON_EFFECT)`
          ]
        : [
            `${ind}local g=Duel.SelectMatchingCard(tp,Card.IsAbleToRemove,tp,0,LOCATION_MZONE,1,${Math.max(1, a.amount)},nil)`,
            `${ind}if #g>0 then Duel.Remove(g,POS_FACEUP,REASON_EFFECT) end`
          ];
    case 'bounce_cards':
      return isEra
        ? [
            `${ind}const g = Duel.SelectMatchingCard(tp, null, tp, 0, LOCATION_ONFIELD, 1, ${Math.max(1, a.amount)}, null)`,
            `${ind}Duel.SendtoHand(g, null, REASON_EFFECT)`
          ]
        : [
            `${ind}local g=Duel.SelectMatchingCard(tp,Card.IsAbleToHand,tp,0,LOCATION_ONFIELD,1,${Math.max(1, a.amount)},nil)`,
            `${ind}if #g>0 then Duel.SendtoHand(g,nil,REASON_EFFECT) end`
          ];
    case 'boost_atk':
    case 'boost_def': {
      const code = a.kind === 'boost_def' ? 'EFFECT_UPDATE_DEFENSE' : 'EFFECT_UPDATE_ATTACK';
      return isEra
        ? [
            `${ind}const h = e.GetHandler()`,
            `${ind}const eb = Effect.CreateEffect(h)`,
            `${ind}eb.SetType(EFFECT_TYPE_SINGLE)`,
            `${ind}eb.SetCode(${code})`,
            `${ind}eb.SetValue(${a.amount})`,
            `${ind}eb.SetReset(${a.flag ? 'RESET_EVENT | RESETS_STANDARD' : 'RESET_EVENT | RESETS_STANDARD | RESET_PHASE_END'})`,
            `${ind}h.RegisterEffect(eb)`
          ]
        : [
            `${ind}local c=e:GetHandler()`,
            `${ind}if c:IsFaceup() and c:IsRelateToEffect(e) then`,
            `${ind}\tlocal e1=Effect.CreateEffect(c)`,
            `${ind}\te1:SetType(EFFECT_TYPE_SINGLE)`,
            `${ind}\te1:SetCode(${code})`,
            `${ind}\te1:SetValue(${a.amount})`,
            `${ind}\te1:SetReset(${a.flag ? 'RESET_EVENT+RESETS_STANDARD' : 'RESET_EVENT+RESETS_STANDARD+RESET_PHASE+PHASE_END'})`,
            `${ind}\tc:RegisterEffect(e1)`,
            `${ind}end`
          ];
    }
    case 'damage':
      return [isEra ? `${ind}Duel.Damage(${pExpr}, ${a.amount}, REASON_EFFECT)` : `${ind}Duel.Damage(${pExpr},${a.amount},REASON_EFFECT)`];
    case 'recover':
      return [isEra ? `${ind}Duel.Recover(${pExpr}, ${a.amount}, REASON_EFFECT)` : `${ind}Duel.Recover(${pExpr},${a.amount},REASON_EFFECT)`];
    case 'negate_chain':
      return isEra
        ? [
            `${ind}if (Duel.NegateActivation(ev)${a.flag ? ' && eg != null' : ''}) {`,
            ...(a.flag ? [`${ind}    Duel.Destroy(eg, REASON_EFFECT)`] : []),
            `${ind}}`
          ]
        : [
            `${ind}if Duel.NegateActivation(ev)${a.flag ? ' and re:GetHandler():IsRelateToEffect(re)' : ''} then`,
            ...(a.flag ? [`${ind}\tDuel.Destroy(eg,REASON_EFFECT)`] : []),
            `${ind}end`
          ];
    case 'grant_keyword': {
      const kw = KEYWORD_OPTIONS.find((k) => k.value === (a.keyword || 'pierce')) || KEYWORD_OPTIONS[0];
      return isEra
        ? [
            `${ind}const ek = Effect.CreateEffect(e.GetHandler())`,
            `${ind}ek.SetType(EFFECT_TYPE_SINGLE)`,
            `${ind}ek.SetCode(${kw.luaCode})`,
            `${ind}ek.SetValue(1)`,
            `${ind}e.GetHandler().RegisterEffect(ek)`
          ]
        : [
            `${ind}local ek=Effect.CreateEffect(e:GetHandler())`,
            `${ind}ek:SetType(EFFECT_TYPE_SINGLE)`,
            `${ind}ek:SetCode(${kw.luaCode})`,
            `${ind}ek:SetValue(1)`,
            `${ind}e:GetHandler():RegisterEffect(ek)`
          ];
    }
    case 'add_counter':
      return [
        isEra
          ? `${ind}e.GetHandler().AddCounter(0x1, ${Math.max(1, a.amount)})`
          : `${ind}e:GetHandler():AddCounter(0x1,${Math.max(1, a.amount)})`
      ];
    case 'conjure_card': {
      const code = a.cardCode || 89631139;
      return isEra
        ? [
            `${ind}// EgoOcg 原生 ConjureCard 印卡动作`,
            `${ind}const conjured = Duel.CreateToken(tp, ${code})`,
            `${ind}Duel.SendtoHand(conjured, tp, REASON_RULE)`
          ]
        : [
            `${ind}-- EgoOcg ConjureCard 兼容降级写法`,
            `${ind}local conjured=Duel.CreateToken(tp,${code})`,
            `${ind}Duel.SendtoHand(conjured,tp,REASON_RULE)`
          ];
    }
    case 'apply_stamp':
      return isEra
        ? [`${ind}// EgoOcg 单卡实例肉鸽改造印记: ${a.stampName || `ATK+${a.amount}`} (仅作用于目标单卡实例，不污染同名卡)`]
        : [`${ind}-- EgoOcg 单卡实例肉鸽改造印记: ${a.stampName || `ATK+${a.amount}`}`];
  }
}

export function compileComposerOutputs(
  card: EditableDiyCard,
  doc: EgoComposerDocumentState
): CompiledComposerOutputs {
  const cardId = Number(card.id) || 99000001;
  const safeName = (card.name || '未命名造物').trim();
  const safeKey = (doc.key || `ego:card_${cardId}`).trim();

  // 1. 合成中文 PSCT / 技能 / 圣遗物描述与提示串
  let synthesizedDesc = '';
  const hintStrings: string[] = [];

  if (doc.entityKind === 'skill') {
    const lines: string[] = [
      doc.skillSpeed === 'rule' ? '【技能｜规则四速·不入连锁】' : '【技能｜入连锁响应】'
    ];
    if (doc.character.trim()) {
      lines[0] += ` · 专属：${doc.character.trim()}`;
    }
    for (const s of doc.slots) {
      if (s.trigger === 'skill_opening') {
        const ops = s.actions.map(describeActionCn).join('；');
        lines.push(`●决斗开始时：${ops || '发动开场效果'}。`);
      } else {
        const lim = s.oncePerDuel ? '决斗中1次，' : s.hardOncePerTurn ? '1回合1次，' : '';
        const conds = s.conditions.map(describeConditionCn).join('且');
        const costs = s.costs.map(describeActionCn).join('，');
        const ops = s.actions.map(describeActionCn).join('。那之后，');
        lines.push(
          `●${lim}${conds ? `${conds}的场合，` : ''}${costs ? `${costs}，` : ''}自己的主要阶段才能发动：${ops || '执行技能动作'}。`
        );
        hintStrings.push(ops.slice(0, 18) || '发动技能');
      }
    }
    synthesizedDesc = lines.join('\n');
  } else if (doc.entityKind === 'relic') {
    const rarityMap = { common: 'COMMON 普通', rare: 'RARE 稀有', epic: 'EPIC 史诗', legendary: 'LEGENDARY 传说' };
    const lines: string[] = [`【肉鸽圣遗物｜${rarityMap[doc.relicRarity]}】`];
    const s = doc.slots[0];
    if (s) {
      const trigLabel = TRIGGER_CATALOG.find((t) => t.value === s.trigger)?.label.replace(/\s*\(.*\)/, '') || '满足条件';
      const freq = s.everyNTriggers > 1 ? `每累计 ${s.everyNTriggers} 次` : '每次';
      const hopt = s.hardOncePerTurn ? '（1回合最多1次）' : '';
      const ops = s.actions.map(describeActionCn).join('，');
      lines.push(`●${freq}【${trigLabel}】${hopt}自动触发：${ops || '获得圣遗物增益'}。`);
    }
    synthesizedDesc = lines.join('\n');
  } else {
    const lines: string[] = [];
    if ((card.type & CARD_BITS.SYNCHRO) !== 0) lines.push('调整＋调整以外的怪兽1只以上');
    else if ((card.type & CARD_BITS.LINK) !== 0) lines.push('效果怪兽2只以上');
    else if ((card.type & CARD_BITS.XYZ) !== 0) lines.push(`${Math.max(1, card.level || 4)}星怪兽×2`);
    else if ((card.type & CARD_BITS.FUSION) !== 0) lines.push('效果怪兽×2');

    const hoptNums: string[] = [];
    const duelNums: string[] = [];
    doc.slots.forEach((s, idx) => {
      const num = CIRCLED_NUMS[idx] || `(${idx + 1})`;
      if (s.oncePerDuel) duelNums.push(num);
      else if (s.hardOncePerTurn) hoptNums.push(num);
    });
    if (hoptNums.length > 0) {
      lines.push(`这个卡名的${hoptNums.join('')}的效果1回合${hoptNums.length > 1 ? '各能' : '只能'}使用1次。`);
    }
    if (duelNums.length > 0) {
      lines.push(`这个卡名的${duelNums.join('')}的效果在决斗中只能使用1次。`);
    }

    doc.slots.forEach((s, idx) => {
      const num = CIRCLED_NUMS[idx] || `(${idx + 1})`;
      const timing = describeSlotTimingCn(s.trigger);
      const conds = [timing, ...s.conditions.map(describeConditionCn)].filter(Boolean);
      const costs = s.costs.map(describeActionCn).filter(Boolean);
      const ops = s.actions.map(describeActionCn).filter(Boolean);

      let head = `${num}：`;
      const condStr = conds.join('，');
      const costStr = costs.join('，');
      if (condStr && costStr) {
        head += `${condStr}的场合，${costStr}才能发动。`;
      } else if (condStr) {
        head += condStr.endsWith('时') ? `${condStr}才能发动。` : `${condStr}的场合才能发动。`;
      } else if (costStr) {
        head += `${costStr}才能发动。`;
      }
      head += ops.length > 0 ? `${ops.join('。那之后，')}。` : '';
      lines.push(head);
      hintStrings.push((ops[0] || `效果${num}`).slice(0, 18));
    });

    for (const st of doc.stamps) {
      const mods: string[] = [];
      if (st.attackDelta) mods.push(`ATK${st.attackDelta > 0 ? '+' : ''}${st.attackDelta}`);
      if (st.defenseDelta) mods.push(`DEF${st.defenseDelta > 0 ? '+' : ''}${st.defenseDelta}`);
      if (st.levelDelta) mods.push(`星级${st.levelDelta > 0 ? '+' : ''}${st.levelDelta}`);
      for (const kw of st.keywords) {
        const kwMeta = KEYWORD_OPTIONS.find((k) => k.value === kw);
        if (kwMeta) mods.push(kwMeta.label);
      }
      lines.push(`【肉鸽刻印·${st.name}】${mods.join(' · ') || '实例强化'}`);
    }
    synthesizedDesc = lines.join('\n');
  }

  // 2. 生成隔离目录 ego/*.erc 配置
  const ercPath = doc.entityKind === 'card'
    ? `data/c${cardId}`
    : `${doc.entityKind}s/${safeKey.replace(/[^a-zA-Z0-9_-]/g, '_')}`;
  const ercLines = [
    `// 保存路径: ego/${ercPath}.erc`,
    `${doc.entityKind}(${JSON.stringify(safeKey)})`,
    `    set_name(${JSON.stringify(safeName)})`
  ];
  if (doc.entityKind === 'skill') {
    ercLines.push(`    set_speed(${JSON.stringify(doc.skillSpeed)})`);
    if (doc.character.trim()) ercLines.push(`    set_character(${JSON.stringify(doc.character.trim())})`);
    ercLines.push('    set_max_uses_per_turn(1)', '    set_max_uses_per_duel(1)');
  } else if (doc.entityKind === 'relic') {
    const s0 = doc.slots[0];
    ercLines.push(
      `    set_rarity(${JSON.stringify(doc.relicRarity)})`,
      `    set_trigger(${JSON.stringify(s0?.trigger || 'turn_end')})`,
      `    set_every_n(${Math.max(1, s0?.everyNTriggers || 1)})`
    );
  } else {
    const kind = card.type & CARD_BITS.SPELL ? 'spell' : card.type & CARD_BITS.TRAP ? 'trap' : 'monster';
    ercLines.push(
      `    set_legacy_code(${cardId})`,
      `    set_kind("${kind}")`,
      `    set_script("cards/c${cardId}.ers")`
    );
  }
  ercLines.push(`    set_desc(${JSON.stringify(synthesizedDesc)})`, '');
  const ercSource = ercLines.join('\n');

  // 3. 生成 EraScript (.ers) 与 EDOPro / YGOPro Lua
  const buildLua = (edoStyle: boolean): string => {
    const tbl = edoStyle ? 's' : `c${cardId}`;
    const out: string[] = [
      `-- ${safeName} (${cardId}) [${doc.entityKind.toUpperCase()}]`,
      `-- 由 EgoOcg 组合式制卡器自动生成 (${edoStyle ? 'EDOPro GetID 方言' : 'YGOPro 经典方言'})`,
      ...(edoStyle ? ['local s,id=GetID()'] : []),
      `function ${tbl}.initial_effect(c)`
    ];

    doc.slots.forEach((s, idx) => {
      const n = idx + 1;
      const meta = resolveLuaSlotMeta(s.trigger);
      out.push(`\tlocal e${n}=Effect.CreateEffect(c)`);
      out.push(`\te${n}:SetDescription(aux.Stringid(${edoStyle ? 'id' : cardId},${idx}))`);
      out.push(`\te${n}:SetType(${meta.typeExpr})`);
      if (meta.codeExpr) out.push(`\te${n}:SetCode(${meta.codeExpr})`);
      if (meta.propExpr) out.push(`\te${n}:SetProperty(${meta.propExpr})`);
      if (meta.rangeExpr) out.push(`\te${n}:SetRange(${meta.rangeExpr})`);
      if (s.hardOncePerTurn || s.oncePerDuel) {
        const baseId = edoStyle ? `id+${idx * 100}` : `${cardId + idx * 100}`;
        const duelSuffix = s.oncePerDuel ? (edoStyle ? ',EFFECT_COUNT_CODE_DUEL' : '+EFFECT_COUNT_CODE_DUEL') : '';
        out.push(`\te${n}:SetCountLimit(1,${baseId}${duelSuffix})`);
      }
      if (s.conditions.length > 0) out.push(`\te${n}:SetCondition(${tbl}.con${n})`);
      if (s.costs.length > 0) out.push(`\te${n}:SetCost(${tbl}.cost${n})`);
      if (s.actions.length > 0) {
        out.push(`\te${n}:SetTarget(${tbl}.tg${n})`);
        out.push(`\te${n}:SetOperation(${tbl}.op${n})`);
      }
      out.push(`\tc:RegisterEffect(e${n})`);
    });

    out.push('end');

    doc.slots.forEach((s, idx) => {
      const n = idx + 1;
      if (s.conditions.length > 0) {
        out.push(`function ${tbl}.con${n}(e,tp,eg,ep,ev,re,r,rp)`);
        s.conditions.forEach((c) => out.push(emitConditionGuard(c, false)));
        out.push('\treturn true\nend');
      }
      if (s.costs.length > 0) {
        out.push(`function ${tbl}.cost${n}(e,tp,eg,ep,ev,re,r,rp,chk)`);
        out.push('\tif chk==0 then return true end');
        s.costs.forEach((cost) => out.push(...emitActionLines(cost, false)));
        out.push('end');
      }
      if (s.actions.length > 0) {
        out.push(`function ${tbl}.tg${n}(e,tp,eg,ep,ev,re,r,rp,chk)\n\tif chk==0 then return true end\nend`);
        out.push(`function ${tbl}.op${n}(e,tp,eg,ep,ev,re,r,rp)`);
        s.actions.forEach((act) => out.push(...emitActionLines(act, false)));
        out.push('end');
      }
    });

    return out.join('\n') + '\n';
  };

  const ersLines: string[] = [
    `// 保存路径: ego/cards/c${cardId}.ers (独立 EraScript 强类型空间，零 script/*.lua 污染)`,
    `// 实体名称: ${safeName} [${doc.entityKind.toUpperCase()}]`,
    `const CARD_ID = ${cardId}`,
    ''
  ];

  doc.slots.forEach((s, idx) => {
    const n = idx + 1;
    if (s.conditions.length > 0) {
      ersLines.push(`function con${n}(e: Effect, tp: int, eg: any, ep: int, ev: int, re: any, r: int, rp: int): bool {`);
      s.conditions.forEach((c) => ersLines.push(emitConditionGuard(c, true)));
      ersLines.push('    return true\n}\n');
    }
    if (s.costs.length > 0) {
      ersLines.push(`function cost${n}(e: Effect, tp: int, eg: any, ep: int, ev: int, re: any, r: int, rp: int, chk: int): bool {`);
      ersLines.push('    if (chk == 0) return true');
      s.costs.forEach((cost) => ersLines.push(...emitActionLines(cost, true)));
      ersLines.push('    return true\n}\n');
    }
    if (s.actions.length > 0) {
      ersLines.push(`function op${n}(e: Effect, tp: int, eg: any, ep: int, ev: int, re: any, r: int, rp: int) {`);
      s.actions.forEach((act) => ersLines.push(...emitActionLines(act, true)));
      ersLines.push('}\n');
    }
  });

  ersLines.push('export function initial_effect(c: Card) {');
  doc.slots.forEach((s, idx) => {
    const n = idx + 1;
    const meta = resolveLuaSlotMeta(s.trigger);
    ersLines.push(`    const e${n} = Effect.CreateEffect(c)`);
    ersLines.push(`    e${n}.SetType(${meta.typeExpr.replace(/\+/g, ' | ')})`);
    if (meta.codeExpr) ersLines.push(`    e${n}.SetCode(${meta.codeExpr})`);
    if (meta.propExpr) ersLines.push(`    e${n}.SetProperty(${meta.propExpr})`);
    if (meta.rangeExpr) ersLines.push(`    e${n}.SetRange(${meta.rangeExpr})`);
    if (s.hardOncePerTurn || s.oncePerDuel) {
      ersLines.push(`    e${n}.SetCountLimit(1, CARD_ID + ${idx * 100})`);
    }
    if (s.conditions.length > 0) ersLines.push(`    e${n}.SetCondition(con${n})`);
    if (s.costs.length > 0) ersLines.push(`    e${n}.SetCost(cost${n})`);
    if (s.actions.length > 0) ersLines.push(`    e${n}.SetOperation(op${n})`);
    ersLines.push(`    c.RegisterEffect(e${n})`);
  });
  ersLines.push('}');

  const composerJson = JSON.stringify(
    {
      entityKind: doc.entityKind,
      key: safeKey,
      cardCode: cardId,
      name: safeName,
      character: doc.character || undefined,
      skillSpeed: doc.skillSpeed,
      relicRarity: doc.relicRarity,
      slots: doc.slots,
      stamps: doc.stamps
    },
    null,
    2
  );

  return {
    synthesizedDesc,
    hintStrings,
    ersSource: ersLines.join('\n') + '\n',
    ercSource,
    edoLuaSource: buildLua(true),
    ygoLuaSource: buildLua(false),
    composerJson
  };
}
