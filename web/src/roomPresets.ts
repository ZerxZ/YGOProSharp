export interface PresetItem {
  id: string;
  badge: string;
  label: string;
  desc: string;
  apply: () => Partial<RoomFormState>;
}

export interface RoomFormState {
  roomName: string;
  mode: number;
  region: number;
  masterRule: number;
  randomDeckMode: string;
  banlistChoice: string;
  startLp: number | '';
  startHand: number | '';
  drawCount: number | '';
  gameTimer: number;
  noCheckDeck: boolean;
  noShuffleDeck: boolean;
  suddenDeath: boolean;
  customRulePrefix: string;
  issuePlayerTokens: boolean;
  aiTokenCount: number;
  aiPlayerNames: string[];
}

export const PRESETS: PresetItem[] = [
  {
    id: 'std_1v1',
    badge: '经典',
    label: '标准 1v1 单局',
    desc: '常规 8000LP 构筑单挑',
    apply: () => ({
      mode: 0,
      region: 0,
      masterRule: 5,
      randomDeckMode: 'None',
      banlistChoice: 'default',
      startLp: 8000,
      startHand: 5,
      drawCount: 1,
      gameTimer: 240,
      noCheckDeck: false,
      noShuffleDeck: false,
      suddenDeath: false
    })
  },
  {
    id: 'rd_box',
    badge: '免组卡',
    label: '盲盒预组随机 (RD)',
    desc: '进房点准备即随机派发卡组',
    apply: () => ({
      mode: 0,
      masterRule: 5,
      randomDeckMode: 'PresetRandom',
      startLp: 8000,
      noCheckDeck: true
    })
  },
  {
    id: 'rdm_mirror',
    badge: '绝对公平',
    label: '镜像同卡组 (RDM)',
    desc: '双方/两队抽取对称卡组',
    apply: () => ({
      mode: 0,
      masterRule: 5,
      randomDeckMode: 'MirrorRandom',
      startLp: 8000,
      noCheckDeck: true
    })
  },
  {
    id: 'tag_2v2',
    badge: '卡片力量',
    label: '2v2 双打合作',
    desc: '4人双打 · 16000LP 共享场面',
    apply: () => ({
      mode: 2,
      region: 0,
      masterRule: 5,
      randomDeckMode: 'None',
      startLp: 16000,
      gameTimer: 240
    })
  },
  {
    id: 'chaos_40',
    badge: '大乱斗',
    label: '平衡混沌抽卡',
    desc: '全卡池黄金怪魔陷配比 40+15',
    apply: () => ({
      mode: 0,
      masterRule: 5,
      randomDeckMode: 'ChaosDraft',
      startLp: 8000,
      noCheckDeck: true
    })
  },
  {
    id: 'ai_cricket_1v1',
    badge: 'AI 互搏',
    label: '1v1 AI 斗蛐蛐房',
    desc: '300s思考 + 镜像随机 + 2枚令牌',
    apply: () => ({
      mode: 0,
      masterRule: 5,
      randomDeckMode: 'MirrorRandom',
      startLp: 8000,
      gameTimer: 300,
      noCheckDeck: true,
      issuePlayerTokens: true,
      aiTokenCount: 2
    })
  },
  {
    id: 'ai_cricket_2v2',
    badge: '2v2 战队',
    label: '2v2 AI 战队斗蛐蛐',
    desc: '16000LP + 镜像盲盒 + 4枚令牌',
    apply: () => ({
      mode: 2,
      masterRule: 5,
      randomDeckMode: 'MirrorRandom',
      startLp: 16000,
      gameTimer: 300,
      noCheckDeck: true,
      issuePlayerTokens: true,
      aiTokenCount: 4
    })
  },
  {
    id: 'match_bo3',
    badge: '竞技赛制',
    label: 'BO3 比赛局 (Match)',
    desc: '三局两胜标准备牌赛制',
    apply: () => ({
      mode: 1,
      region: 0,
      masterRule: 5,
      randomDeckMode: 'None',
      banlistChoice: 'default',
      startLp: 8000,
      gameTimer: 240,
      noCheckDeck: false
    })
  },
  {
    id: 'diy_fun',
    badge: '扩展包',
    label: 'DIY 新卡娱乐房',
    desc: '开放 DIY 扩展卡池 + 无禁限表',
    apply: () => ({
      mode: 0,
      region: 3,
      masterRule: 5,
      randomDeckMode: 'None',
      banlistChoice: 'none',
      startLp: 8000,
      noCheckDeck: true
    })
  }
];

// 模板只覆盖有差异的规则。每次从同一份默认值开始，避免混用上一次的卡池和禁限表。
export function presetForm(item: PresetItem, canIssueAiTokens: boolean, previous?: RoomFormState): RoomFormState {
  const patch = item.apply();
  return {
    roomName: previous?.roomName ?? '',
    mode: 0,
    region: 0,
    masterRule: 5,
    randomDeckMode: 'None',
    banlistChoice: 'default',
    startLp: 8000,
    startHand: 5,
    drawCount: 1,
    gameTimer: 240,
    noCheckDeck: false,
    noShuffleDeck: false,
    suddenDeath: false,
    customRulePrefix: '',
    aiTokenCount: patch.mode === 2 ? 4 : 2,
    aiPlayerNames: previous?.aiPlayerNames ?? ['', '', '', ''],
    ...patch,
    issuePlayerTokens: canIssueAiTokens && Boolean(patch.issuePlayerTokens)
  };
}
