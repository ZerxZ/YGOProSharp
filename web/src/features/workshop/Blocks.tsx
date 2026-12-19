import { Button, Card } from '@heroui/react'
import { ArrowDown, ArrowUp, Boxes, Minus, Plus, Trash2 } from 'lucide-react'
import type { Composer } from '../../hooks/useBlueprint'
import { Picker } from '../../ui'

const labels = { Condition: '条件', Cost: '代价', Target: '对象', Component: '动作', Hook: '技能钩子' }

export function Blocks({ editor }: { editor: Composer }) {
  const { entries, choices, actions, blocks, hasHook, managed } = editor
  return (
    <Card className="blocks">
      <Card.Header className="flex-row items-center justify-between gap-2">
        <Card.Title><Boxes />效果拼装</Card.Title>
        <span className={managed ? 'text-warning' : 'text-success'}>{managed ? 'Ego 专属' : '标准组件'}</span>
      </Card.Header>
      <Card.Content className="gap-3">
        {entries.map(({ slot, amount, id }, i) => {
          const value = blocks[i]?.args.amount
          const multiple = slot === 'Component' && actions > 1
          const items = choices(slot)
          return (
            <section key={i} className="piece" data-slot-type={slot}>
              <div className="flex items-center justify-between gap-1">
                <h3>{labels[slot]} <small>{slot}</small></h3>
                <div className="flex">
                  {multiple && [-1, 1].map(offset => (
                    <Button key={offset} size="sm" isIconOnly variant="ghost"
                      aria-label={offset === -1 ? '上移动作' : '下移动作'}
                      isDisabled={entries[i + offset]?.slot !== 'Component'} onPress={() => editor.move(i, offset)}>
                      {offset === -1 ? <ArrowUp /> : <ArrowDown />}
                    </Button>
                  ))}
                  {(multiple || slot === 'Hook') && (
                    <Button size="sm" isIconOnly variant="ghost" aria-label={`移除${labels[slot]}`}
                      onPress={() => editor.remove(i)}><Trash2 /></Button>
                  )}
                </div>
              </div>
              <div className="piece-controls">
                <Picker label={labels[slot]} value={id} items={items}
                  onChange={next => editor.replace(i, items.find(e => e.id === next)!)} />
                {amount && value !== undefined && (
                  <div className="stepper">
                    <Button size="sm" isIconOnly variant="ghost" aria-label={`减小${labels[slot]}数值`}
                      isDisabled={value - amount.step < amount.min} onPress={() => editor.adjust(i, value - amount.step)}>
                      <Minus />
                    </Button>
                    <output>{value}</output>
                    <Button size="sm" isIconOnly variant="ghost" aria-label={`增大${labels[slot]}数值`}
                      isDisabled={value + amount.step > amount.max} onPress={() => editor.adjust(i, value + amount.step)}>
                      <Plus />
                    </Button>
                  </div>
                )}
              </div>
            </section>
          )
        })}
      </Card.Content>
      <Card.Footer className="flex-wrap gap-2">
        <Button variant="outline" isDisabled={actions >= 4} onPress={() => editor.add('Component')}>
          <Plus />添加动作
        </Button>
        {choices('Hook').length > 0 && <Button variant="ghost" isDisabled={hasHook} onPress={() => editor.add('Hook')}>
          <Plus />技能钩子 · Ego
        </Button>}
      </Card.Footer>
    </Card>
  )
}
