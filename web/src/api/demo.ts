import type { Api, CardInfo, Room, Status } from './contracts'
import { engines } from './contracts'
import { dictionary, preview, sampleRun } from './demoWorkshop'

export const demoStatus: Status = {
  version: 'M0', snapshotId: 'demo', engines: engines.map(id => ({ id, available: true })),
}

const cards: CardInfo[] = [
  { code: 91001001, name: '星轨巡礼者', type: '光 · 魔法师族', level: 4, atk: 1800, def: 1200, text: '召唤成功时，强化场上的伙伴。' },
  { code: 91001002, name: '月蚀的守望龙', type: '暗 · 龙族', level: 7, atk: 2600, def: 2100, text: '特殊召唤成功时，可以破坏场上 1 张卡。' },
  { code: 91001003, name: '极光翼骑士', type: '风 · 战士族', level: 5, atk: 2100, def: 1600, text: '这张卡登场时，可以提升自身攻击力。' },
  { code: 91001004, name: '焰心灵狐', type: '炎 · 兽族', level: 3, atk: 1300, def: 600, text: '这张卡召唤成功时，可以抽 1 张卡。' },
  { code: 91001005, name: '深海观星师', type: '水 · 魔法师族', level: 4, atk: 1500, def: 1800, text: '召唤成功时，回复 500 LP。' },
  { code: 91001006, name: '寂静石像', type: '地 · 岩石族', level: 2, atk: 300, def: 1900, text: '这张卡召唤成功时，提升守备力。' },
]

const entries: [string, string, Room['mode'], Room['engine'], Room['players'], Room['state']][] = [
  ['1024', '星海练习场', 'single', 'ygo', 1, 'waiting'],
  ['1023', '月下竞技场', 'match', 'edo', 2, 'playing'],
  ['1022', '双星协奏 · 组队来', 'tag', 'kcg', 2, 'waiting'],
  ['1021', '新卡效果测试', 'single', 'ego', 1, 'waiting'],
  ['1020', '极光杯决赛', 'match', 'ygo', 2, 'playing'],
  ['1019', '夜航者的甲板', 'tag', 'edo', 3, 'waiting'],
  ['1018', '观星台', 'single', 'kcg', 2, 'playing'],
  ['1017', '风起之地', 'match', 'ego', 1, 'waiting'],
  ['1016', '卡组调试中', 'single', 'edo', 2, 'playing'],
  ['1015', '深空远征', 'tag', 'ygo', 1, 'waiting'],
  ['1014', '日落之前', 'single', 'ego', 2, 'playing'],
  ['1013', '新人友谊赛', 'single', 'edo', 1, 'waiting'],
]

export function createDemoApi(): Api {
  const rooms: Room[] = entries.map(([id, name, mode, engine, players, state]) => ({
    id, name, mode, engine, players, state, capacity: mode === 'tag' ? 4 : 2, allowSpectators: id !== '1016',
  }))
  return {
    rooms: async () => [...rooms],
    async create(settings) {
      const room: Room = { ...settings, id: String(1013 + rooms.length), state: 'waiting',
        players: 1, capacity: settings.mode === 'tag' ? 4 : 2 }
      rooms.unshift(room)
      return { room, role: 'player', streamToken: 'demo' }
    },
    async enter(id, role) {
      const room = rooms.find(r => r.id === id)
      if (!room) throw new Error('房间已关闭。')
      return { room, role, streamToken: 'demo' }
    },
    listen({ room, role }, receive) {
      const summary = role === 'spectator' ? '第 3 回合 · 战斗阶段 · 公开视角' : '已进入房间，等待玩家准备。'
      receive({ type: 'room', seq: 1, data: { summary, room, seats: [], score: [0, 0] } })
      return { close() {}, send: () => false }
    },
    async cards(q) {
      const items = cards.filter(c => [c.name, String(c.code), c.type, c.text].some(field => field.includes(q)))
      return { items, nextCursor: null, snapshotId: demoStatus.snapshotId }
    },
    dictionary: async () => dictionary,
    preview: async blueprint => preview(blueprint),
    run: async trial => sampleRun(trial),
  }
}
