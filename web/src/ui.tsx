import { Button, Input, ListBox, Select } from '@heroui/react'
import { ChevronLeft, ChevronRight, Search } from 'lucide-react'
import type { ReactNode } from 'react'
import type { Engine, Mode, Status } from './api/contracts'

export const engineNames: Record<Engine, string> = {
  ygo: 'Classic YGO', edo: 'EDO', kcg: 'KCG', ego: 'Managed Ego',
}
export const modeNames: Record<Mode, string> = { single: '1v1', match: 'Match', tag: '2v2 Tag' }
export function available(status: Status, id: Engine) {
  return status.engines.some(item => item.id === id && item.available)
}

interface Choice<T extends string> {
  label: string
  value: T
  items: { id: T; name: string; disabled?: boolean }[]
  onChange: (choice: T) => void
}

export function Picker<T extends string>({ label, value, items, onChange }: Choice<T>) {
  return (
    <Select aria-label={label} value={value} className="min-w-0"
      disabledKeys={items.filter(item => item.disabled).map(item => item.id)}
      onChange={key => {
        const match = items.find(item => item.id === key)
        if (match) onChange(match.id)
      }}>
      <Select.Trigger className="min-h-10 items-center">
        <Select.Value className="truncate text-sm" />
        <Select.Indicator />
      </Select.Trigger>
      <Select.Popover className="min-w-40">
        <ListBox>
          {items.map(item => (
            <ListBox.Item key={item.id} id={item.id} textValue={item.name}>
              {item.name}<ListBox.ItemIndicator />
            </ListBox.Item>
          ))}
        </ListBox>
      </Select.Popover>
    </Select>
  )
}

export function SearchBox({ label, value, onChange }: {
  label: string; value: string; onChange: (value: string) => void
}) {
  return (
    <div className="search-field relative min-w-0">
      <Search className="pointer-events-none absolute top-3 left-3.5 z-10 size-4 text-muted" />
      <Input type="search" className="h-10 w-full pl-10 text-sm" aria-label={label}
        placeholder={label} value={value} onChange={event => onChange(event.target.value)} />
    </div>
  )
}

export function Pager({ children, previous, next }: {
  children: ReactNode; previous?: () => void; next?: () => void
}) {
  return (
    <div className="flex items-center gap-2 text-sm text-muted tabular-nums">
      <Button size="sm" isIconOnly variant="ghost" aria-label="上一页" isDisabled={!previous} onPress={previous}>
        <ChevronLeft />
      </Button>
      {children}
      <Button size="sm" isIconOnly variant="ghost" aria-label="下一页" isDisabled={!next} onPress={next}>
        <ChevronRight />
      </Button>
    </div>
  )
}

export function Feedback({ error, retry }: { error: string; retry?: () => void }) {
  return (
    <div role="alert" className="flex flex-wrap items-center gap-2 text-sm text-danger">
      <span>{error}</span>
      {retry && <Button size="sm" variant="tertiary" onPress={retry}>重试</Button>}
    </div>
  )
}

export function Heading({ title, english, children }: { title: string; english: string; children?: ReactNode }) {
  return (
    <div className="scene">
      <div className="wrap">
        <div className="kicker"><span aria-hidden="true">✦</span>{english}</div>
        <h1>{title}</h1>
        {children}
      </div>
    </div>
  )
}
