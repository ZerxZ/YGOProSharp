import * as v from 'valibot'

export const engines = ['ygo', 'edo', 'kcg', 'ego'] as const
export const modes = ['single', 'match', 'tag'] as const
export const slots = ['Condition', 'Cost', 'Target', 'Component', 'Hook'] as const
export type Engine = typeof engines[number]
export type Native = Exclude<Engine, 'ego'>
export type Mode = typeof modes[number]
export type Slot = typeof slots[number]

const id = v.pipe(v.string(), v.nonEmpty())
const count = v.pipe(v.number(), v.integer(), v.minValue(0))
const engine = v.picklist(engines)
const statusItem = v.object({ id: engine, available: v.boolean(), reason: v.nullish(v.string()) })
export const statusSchema = v.object({
  version: id,
  snapshotId: id,
  engines: v.pipe(v.array(statusItem), v.length(4), v.check(items => new Set(items.map(x => x.id)).size === 4)),
})
export type Status = v.InferOutput<typeof statusSchema>

export const room = v.object({
  id, name: id, mode: v.picklist(modes), engine, allowSpectators: v.boolean(),
  players: count, capacity: v.picklist([2, 4]), state: v.picklist(['waiting', 'playing', 'siding']),
})
export const roomsSchema = v.object({ items: v.array(room) })
export const admissionSchema = v.object({
  room, role: v.picklist(['player', 'spectator']), streamToken: id,
})
export type Room = v.InferOutput<typeof room>
export type CreateRoom = Pick<Room, 'name' | 'mode' | 'engine' | 'allowSpectators'>
export type Admission = v.InferOutput<typeof admissionSchema>
const score = v.tuple([count, count])
const summary = v.string()
const seat = v.object({ seatIndex: count, playerName: v.string(), isReady: v.boolean(), isBot: v.boolean() })
const side = v.object({
  lp: v.number(), handCount: count, deckCount: count, extraCount: count, graveCount: v.optional(count),
  field: v.array(v.object({ zone: v.union([id, count]), slot: count, faceUp: v.boolean(), code: v.nullish(count) })),
})
export const eventSchema = v.variant('type', [
  v.object({ type: v.literal('room'), seq: count, data: v.object({ summary, room: v.nullable(room), seats: v.array(seat), score }) }),
  v.object({ type: v.literal('board'), seq: count, duelId: id, data: v.object({
    summary, turn: count, phase: id, activeSeat: count, sides: v.tuple([side, side]),
  }) }),
  v.object({ type: v.literal('prompt'), seq: count, duelId: id, data: v.object({
    summary, ticket: id, kind: id, expiresAt: id, min: count, max: count,
    options: v.array(v.object({ id, label: v.string() })),
  }) }),
  v.object({ type: v.literal('end'), seq: count, data: v.object({
    summary, winnerSide: v.nullable(v.number()), reason: v.union([count, v.string()]), score,
  }) }),
  v.object({ type: v.literal('error'), seq: count, data: v.object({ summary, code: id }) }),
])
export type RoomEvent = v.InferOutput<typeof eventSchema>
export type Channel = {
  close(): void
  send(command: { type: 'ready' } | { type: 'answer'; seq: number; duelId: string; ticket: string; optionIds: string[] }): boolean
}

const card = v.object({
  code: count, name: id, type: id, level: v.nullable(v.pipe(v.number(), v.integer())),
  atk: v.nullable(v.number()), def: v.nullable(v.number()), text: v.string(),
})
export const cardsSchema = v.object({
  items: v.array(card), nextCursor: v.nullable(id), snapshotId: id,
})
export type CardInfo = v.InferOutput<typeof card>
export type CardPage = v.InferOutput<typeof cardsSchema>

const entry = v.object({
  id, slot: v.picklist(slots), name: id, scope: v.picklist(['standard', 'ego']),
  description: v.string(),
  amount: v.nullish(v.pipe(
    v.object({ min: count, max: count, step: count, initial: count }),
    v.check(a => a.step > 0 && a.initial >= a.min && a.initial <= a.max && (a.initial - a.min) % a.step === 0),
  )),
})
export const dictionarySchema = v.object({
  version: id,
  items: v.pipe(v.array(entry), v.check(items => new Set(items.map(item => item.id)).size === items.length)),
})
export type Dictionary = v.InferOutput<typeof dictionarySchema>
export type Entry = v.InferOutput<typeof entry>
export type Block = { id: string; args: { amount?: number } }
export type Blueprint = { dictionaryVersion: string; cardCode: number; blocks: Block[] }
const block = v.object({ id, args: v.pipe(v.nullish(v.object({ amount: v.nullish(count) }), {}),
  v.transform(args => args?.amount == null ? {} : { amount: args.amount })) })
export const blueprintSchema = v.object({ dictionaryVersion: id, cardCode: count, blocks: v.array(block) })
export const previewSchema = v.object({
  ers: v.string(), lua: v.nullable(v.string()), description: v.string(),
  diagnostics: v.array(v.object({ block: v.nullable(count), message: id, severity: v.picklist(['error', 'warning']) })),
})
export type Preview = v.InferOutput<typeof previewSchema>
export interface Trial {
  cardCode: number
  native: Native
  seed: [string, string, string, string]
  snapshotId: string
  blueprint?: Blueprint
}
const frame = v.object({ event: id, summary: v.string() })
export const resultSchema = v.object({
  frames: v.array(v.object({
    seq: count, native: v.nullable(frame), ego: v.nullable(frame), equal: v.boolean(),
  })),
})
export type Result = v.InferOutput<typeof resultSchema>

export interface Api {
  rooms(): Promise<Room[]>
  create(settings: CreateRoom): Promise<Admission>
  enter(roomId: string, role: Admission['role']): Promise<Admission>
  bot?(roomId: string): Promise<{ room: Room }>
  listen(session: Admission, receive: (event: RoomEvent) => void, fail: (message: string) => void): Channel
  cards(q: string, cursor?: string): Promise<CardPage>
  dictionary(): Promise<Dictionary>
  preview(blueprint: Blueprint): Promise<Preview>
  run(trial: Trial): Promise<Result>
}
