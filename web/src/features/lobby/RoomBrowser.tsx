import { Button, Card } from '@heroui/react'
import { ArrowRight, Eye, LockKeyhole, RefreshCw, Users } from 'lucide-react'
import { useState } from 'react'
import { engines, modes, type Room } from '../../api/contracts'
import { engineNames, Feedback, modeNames, Pager, Picker, SearchBox } from '../../ui'

const pageSize = 6
const modeOptions = [{ id: 'all', name: '全部模式' }, ...modes.map(id => ({ id, name: modeNames[id] }))]
const engineOptions = [{ id: 'all', name: '全部引擎' }, ...engines.map(id => ({ id, name: engineNames[id] }))]

interface Props {
  rooms: Room[]
  error?: string
  loading: boolean
  busy: boolean
  refresh: () => void
  enter: (room: Room, watch: boolean) => void
}

export function RoomBrowser({ rooms, error, loading, busy, refresh, enter }: Props) {
  const [query, setQuery] = useState('')
  const [mode, setMode] = useState('all')
  const [engine, setEngine] = useState('all')
  const [page, setPage] = useState(1)

  const filtered = rooms.filter(r =>
    (mode === 'all' || mode === r.mode) && (engine === 'all' || engine === r.engine)
    && `${r.name} #${r.id}`.toLowerCase().includes(query.toLowerCase().trim()))
  const pages = Math.max(1, Math.ceil(filtered.length / pageSize))
  const current = Math.min(page, pages)
  const visible = filtered.slice((current - 1) * pageSize, current * pageSize)

  return (
    <Card className="browser">
      <Card.Header className="filters">
        <SearchBox label="搜索房间名或房间号" value={query} onChange={v => { setQuery(v); setPage(1) }} />
        <Picker label="筛选对局模式" items={modeOptions} value={mode} onChange={v => { setMode(v); setPage(1) }} />
        <Picker label="筛选决斗引擎" items={engineOptions} value={engine} onChange={v => { setEngine(v); setPage(1) }} />
        <Button isIconOnly variant="outline" aria-label="刷新房间列表" isDisabled={loading} onPress={refresh}>
          <RefreshCw className={loading ? 'motion-safe:animate-spin' : ''} />
        </Button>
      </Card.Header>
      <Card.Content className="gap-0">
        <div className="room-grid room-columns" aria-hidden="true">
          <span>房间</span><span>模式</span><span>引擎</span><span>席位</span><span>状态</span><span>操作</span>
        </div>
        {error ? <div className="p-6"><Feedback error={error} retry={refresh} /></div>
          : !visible.length && <div role="status" className="empty">
            {loading ? '正在获取房间…' : rooms.length ? '没有符合条件的房间' : '暂无公开房间'}
            {!loading && rooms.length > 0 && (
              <Button variant="secondary" onPress={() => {
                setQuery(''); setMode('all'); setEngine('all'); setPage(1)
              }}>清除筛选</Button>
            )}
          </div>}
        {visible.map((room, index) => {
          const join = room.state === 'waiting' && room.players < room.capacity
          const locked = !join && !room.allowSpectators
          return (
            <article key={room.id} className="room-grid room" aria-label={room.name}>
              <div className="room-heading">
                <div className={`portrait art-${index}`} aria-hidden="true" />
                <div className="min-w-0">
                  <h2 className="truncate" title={room.name}>{room.name}</h2>
                  <span className="serial">#{room.id}</span>
                </div>
              </div>
              <span className="room-mode">{modeNames[room.mode]}</span>
              <span className="engine-tag" data-engine={room.engine}>{room.engine.toUpperCase()}</span>
              <span className="seats"><Users />{room.players}/{room.capacity}</span>
              <span className={join ? 'room-state ready' : 'room-state'}>
                {room.state === 'siding' ? '换边中' : room.state === 'playing' ? '对局中' : join ? '等待中' : '已满员'}
              </span>
              <Button variant={join ? 'secondary' : 'outline'} className="join" size="sm"
                isDisabled={busy || locked} onPress={() => enter(room, !join)}>
                {join ? <>加入<ArrowRight /></> : locked ? <><LockKeyhole />关闭</> : <><Eye />观战</>}
              </Button>
            </article>
          )
        })}
      </Card.Content>
      <Card.Footer className="justify-between">
        <span className="text-sm text-muted">共 {filtered.length} 个房间</span>
        <Pager previous={current > 1 ? () => setPage(current - 1) : undefined}
          next={current < pages ? () => setPage(current + 1) : undefined}>
          <strong className="text-foreground">{current}</strong> / {pages}
        </Pager>
      </Card.Footer>
    </Card>
  )
}
