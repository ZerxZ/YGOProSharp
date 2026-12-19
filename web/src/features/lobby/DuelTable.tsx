import { Button } from '@heroui/react'
import { useEffect, useRef, useState } from 'react'
import { messageOf } from '../../api/client'
import type { Admission, Api, Channel, RoomEvent } from '../../api/contracts'
import { engineNames, Feedback, modeNames } from '../../ui'

type Frame<T> = Extract<RoomEvent, { type: T }>
type Props = { session: Admission; api: Api; demo: boolean }

export function DuelTable({ session, api, demo }: Props) {
  const channel = useRef<Channel | null>(null)
  const seq = useRef(0)
  const [room, setRoom] = useState(session.room)
  const [seats, setSeats] = useState<Frame<'room'>['data']['seats']>()
  const [score, setScore] = useState<number[]>()
  const [board, setBoard] = useState<Frame<'board'>['data']>()
  const [prompt, setPrompt] = useState<Frame<'prompt'>>()
  const [end, setEnd] = useState<Frame<'end'>['data']>()
  const [summary, setSummary] = useState('正在订阅房间事件…')
  const [error, setError] = useState('')
  const [closed, setClosed] = useState('')
  const [pending, setPending] = useState(false)
  const [botNotice, setBotNotice] = useState('')
  const [adding, setAdding] = useState(false)
  const player = session.role === 'player'

  useEffect(() => {
    const link = api.listen(session, event => {
      if (event.seq <= seq.current) return
      seq.current = event.seq
      if (event.type === 'error') {
        setError(event.data.code + ' · ' + event.data.summary)
        setPending(false)
        return
      }
      if (event.type === 'prompt') {
        if (player) { setPrompt(event); setPending(false) }
        return
      }
      setSummary(event.data.summary)
      if (event.type === 'room') {
        if (event.data.room) setRoom(event.data.room)
        setBotNotice('')
        setSeats(event.data.seats)
        setScore(event.data.score)
      } else if (event.type === 'board') {
        setBoard(event.data)
        setEnd(undefined)
        setPrompt(current => current?.duelId === event.duelId ? current : undefined)
      } else {
        setEnd(event.data)
        setScore(event.data.score)
        setPrompt(undefined)
        setPending(false)
      }
    }, setClosed)
    channel.current = link
    return () => link.close()
  }, [api, session, player])

  function send(command: Parameters<Channel['send']>[0]) {
    if (!channel.current?.send(command)) return setClosed('连接已关闭，请重新进入房间。')
    setError('')
    setPending(true)
  }

  async function addBot() {
    if (!api.bot) return
    setAdding(true)
    setError('')
    const start = seq.current
    try {
      const result = await api.bot(room.id)
      if (seq.current === start) {
        setRoom(result.room)
        setBotNotice('人机已加入，席位详情等待同步。')
      }
      setPending(false)
    } catch (reason) { setError(messageOf(reason)) }
    finally { setAdding(false) }
  }

  const interactive = player && !demo && !closed
  return <div className="grid min-w-0 gap-3 wrap-anywhere">
    <p>#{room.id} · {modeNames[room.mode]} · {engineNames[room.engine]}</p>
    <div className="flex flex-wrap justify-between gap-2 text-sm text-muted">
      <span>{demo && '演示模式 · '}{player ? '玩家席' : '观众席'} · {room.players}/{room.capacity} 人</span>
      {!demo && score && <strong>比分 {score.join(' : ')}</strong>}
    </div>
    <p role="status">{summary}</p>
    {seats?.map(s => <div key={s.seatIndex} className="flex justify-between gap-2 text-sm">
      <span>{s.seatIndex + 1} 席 · {s.playerName} {s.isBot && ' · BOT'}</span>
      {!board && <span className="shrink-0">{s.isReady ? '已准备' : '等待准备'}</span>}
    </div>)}
    {botNotice && <p className="text-sm text-muted">{botNotice}</p>}
    {interactive && seats && ((!board && !end && room.state === 'waiting') || room.state === 'siding') &&
      <div className="flex flex-wrap gap-2">
        <Button isDisabled={pending || adding} onPress={() => send({ type: 'ready' })}>{pending ? '已提交准备' : '准备开局'}</Button>
        {room.state === 'waiting' && room.players < room.capacity && <Button variant="secondary" isPending={adding} onPress={addBot}>添加人机</Button>}
      </div>}
    {board && <section className="grid gap-2 rounded-xl bg-accent/5 p-3 text-sm">
      <strong>第 {board.turn} 回合 · {board.phase} · {board.activeSeat + 1} 席行动</strong>
      {board.sides.map((side, i) => <div key={i} className="rounded-lg bg-surface p-3">
        <b className="text-accent">{i ? 'B' : 'A'} 方　LP {side.lp}</b>
        <p className="my-1 text-muted">手牌 {side.handCount} · 主卡组 {side.deckCount} · 额外 {side.extraCount} · 墓地 {side.graveCount ?? '—'}</p>
        <div className="flex flex-wrap gap-2">
          {side.field.map((c, j) => <span key={j} className="rounded-md border border-border p-2 text-xs">
            {c.zone} {c.slot + 1} · {c.faceUp ? c.code ?? '表侧' : '里侧'}
          </span>)}
        </div>
      </div>)}
    </section>}
    {end && <strong>{end.winnerSide == null ? '平局' : (end.winnerSide ? 'B' : 'A') + ' 方获胜'} · {end.reason}</strong>}
    {error && <Feedback error={error} />}
    {closed && <Feedback error={closed} />}
    {interactive && prompt && !end && <Answer key={prompt.seq} data={prompt.data} pending={pending}
      submit={optionIds => send({ type: 'answer', duelId: prompt.duelId, ticket: prompt.data.ticket, seq: seq.current, optionIds })} />}
  </div>
}

function Answer({ data, pending, submit }: {
  data: Frame<'prompt'>['data']; pending: boolean; submit(ids: string[]): void
}) {
  const [ids, setIds] = useState<string[]>([])
  const [now, setNow] = useState(Date.now)
  useEffect(() => {
    const timer = setInterval(() => setNow(Date.now()), 500)
    return () => clearInterval(timer)
  }, [])
  const { min, max } = data
  const seconds = Math.ceil((Date.parse(data.expiresAt) - now) / 1000)
  const locked = pending || !(seconds > 0)
  return <section className="grid gap-2">
    <strong>{data.summary}</strong>
    <p className="text-sm text-muted">选择 {min === max ? min : min + '–' + max} 项 · 已选 {ids.length} · {seconds > 0 ? seconds + ' 秒' : '已过期'}</p>
    {data.options.map(({ id, label }) => {
      const active = ids.includes(id)
      return <Button key={id} variant={active ? 'secondary' : 'outline'} aria-pressed={active}
        className="h-auto min-h-10 whitespace-normal" isDisabled={locked || (!active && max !== 1 && ids.length >= max)}
        onPress={() => setIds(active ? ids.filter(x => x !== id) : max === 1 ? [id] : [...ids, id])}>{label}</Button>
    })}
    <Button isDisabled={locked || ids.length < min || ids.length > max}
      onPress={() => { if (Date.now() < Date.parse(data.expiresAt)) submit(ids) }}>{pending ? '等待响应' : '提交应答'}</Button>
  </section>
}
