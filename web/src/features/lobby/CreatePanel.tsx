import { Button, Card, Input, Label, Switch } from '@heroui/react'
import { Atom, Check, Cpu, Diamond, Hexagon, Plus, SlidersHorizontal, Swords, Trophy, Users } from 'lucide-react'
import { useState } from 'react'
import { engines, modes, type CreateRoom, type Mode, type Status } from '../../api/contracts'
import { available, engineNames, modeNames } from '../../ui'

const modeIcons = { single: Swords, match: Trophy, tag: Users }
const engineIcons = { ygo: Diamond, edo: Atom, kcg: Hexagon, ego: Cpu }

interface Props {
  status: Status
  busy: boolean
  create: (room: CreateRoom) => void
}

export function CreatePanel({ status, busy, create }: Props) {
  const [name, setName] = useState('')
  const [mode, setMode] = useState<Mode>('single')
  const [selected, setEngine] = useState(engines.find(id => available(status, id)))
  const engine = selected && available(status, selected) ? selected : engines.find(id => available(status, id))
  const [allowSpectators, setAllowSpectators] = useState(true)

  return (
    <Card className="create-panel">
      <Card.Header><Card.Title><SlidersHorizontal />创建房间</Card.Title></Card.Header>
      <form onSubmit={event => {
        event.preventDefault()
        if (engine && !busy) create({ name: name.trim() || '自由对局', mode, engine, allowSpectators })
      }}>
        <div className="grid gap-2">
          <Label htmlFor="room-name">房间名称</Label>
          <Input id="room-name" placeholder="自由对局" value={name} maxLength={32}
            onChange={event => setName(event.target.value)} />
        </div>
        <fieldset>
          <legend>对局模式</legend>
          <div className="grid grid-cols-3 gap-2">
            {modes.map(id => {
              const Icon = modeIcons[id]
              return (
                <Button key={id} className="mode-choice" variant="outline" aria-pressed={id === mode}
                  onPress={() => setMode(id)}><Icon />{modeNames[id]}</Button>
              )
            })}
          </div>
        </fieldset>
        <fieldset>
          <legend>决斗引擎</legend>
          <div className="grid grid-cols-2 gap-2">
            {engines.map(id => {
              const Icon = engineIcons[id]
              const enabled = available(status, id)
              return (
                <Button key={id} variant="outline" className="engine-choice" aria-pressed={id === engine}
                  onPress={() => setEngine(id)} isDisabled={!enabled}>
                  <Icon data-engine={id} />{engineNames[id]}
                  {id === engine && <span className="chosen"><Check className="mx-auto my-[3px] size-[11px]" /></span>}
                </Button>
              )
            })}
          </div>
          {!engine && <p role="alert" className="mt-2 text-sm text-danger">暂无可用引擎</p>}
        </fieldset>
        <Switch isSelected={allowSpectators} onChange={setAllowSpectators} aria-label="允许观战">
          <Switch.Content className="w-full justify-between">
            允许观战<Switch.Control><Switch.Thumb /></Switch.Control>
          </Switch.Content>
        </Switch>
        <Button type="submit" className="primary-action" isDisabled={!engine || busy}>
          <Plus />创建房间
        </Button>
      </form>
    </Card>
  )
}
