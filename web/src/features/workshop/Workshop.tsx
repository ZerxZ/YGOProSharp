import { Button, Card } from '@heroui/react'
import { CodeXml, FlaskConical, Layers } from 'lucide-react'
import { useState } from 'react'
import type { Draft, Source } from '../../App'
import type { Api, CardInfo, Dictionary } from '../../api/contracts'
import { useBlueprint } from '../../hooks/useBlueprint'
import { useCards } from '../../hooks/useCards'
import { useResource } from '../../hooks/useResource'
import { Feedback, Heading } from '../../ui'
import { CardLibrary } from '../CardLibrary'
import { ScriptEditor } from './ScriptEditor'
import { usePublication } from './usePublication'
import { Blocks } from './Blocks'

type Test = (draft: Draft) => void

export function Workshop({ api, test, demo, status, published }: Source & { test: Test; published(id: string): void }) {
  const catalog = useCards(api, status.snapshotId)
  const publication = usePublication(catalog.snapshotId ?? catalog.data?.snapshotId ?? status.snapshotId, published)
  const dictionary = useResource(api.dictionary)
  const { card, snapshotId } = catalog
  const ready = dictionary.data && ['Condition', 'Cost', 'Target', 'Component']
    .every(slot => dictionary.data!.items.some(entry => entry.slot === slot))
  return (
    <>
      <Heading title="组合制卡工坊" english="Card Workshop">
        <p>从卡库选一张底卡，拼装它的新效果。</p>
      </Heading>
      <div className="wrap workspace studio">
        <CardLibrary catalog={catalog} />
        {dictionary.error ? <Feedback error={dictionary.error} retry={dictionary.refresh} />
          : dictionary.data && !ready ? <Feedback error="组件词典缺少必要阶段。" retry={dictionary.refresh} />
            : ready && dictionary.data && card && snapshotId
              ? <Editor api={api} dictionary={dictionary.data} card={card} test={test}
                  demo={demo} snapshotId={snapshotId} publication={publication} />
              : <p className="p-5 text-muted">{catalog.loading || dictionary.loading ? '正在加载…' : '请选择一张底卡'}</p>}
        {!demo && (!ready || !card || !snapshotId) && publication()}
      </div>
    </>
  )
}

interface Props { publication: ReturnType<typeof usePublication>; api: Api; card: CardInfo; dictionary: Dictionary; test: Test; demo: boolean; snapshotId: string }

function Editor({ api, dictionary, card, test, demo, snapshotId, publication }: Props) {
  const [view, setView] = useState<'ers' | 'lua'>('ers')
  const editor = useBlueprint(api, dictionary, card.code)
  const { managed, preview, blueprint } = editor
  const { data, error, loading, refresh } = preview
  const canRun = data?.lua && !managed && !data.diagnostics.some(d => d.severity === 'error')
  return (
    <>
      <Blocks editor={editor} />
      <Card className="preview">
        <Card.Header><Card.Title><Layers />卡片预览</Card.Title></Card.Header>
        <div className="illustration">
          <div className={`panorama art-${(card.code - 1) % 6}`} />
          <h2>{card.name}</h2>
          <p>{card.type} {card.level !== null && ` · ★ ${card.level}`}</p>
          {card.atk !== null && <strong>ATK {card.atk}　DEF {card.def ?? '—'}</strong>}
        </div>
        {error && <Feedback error={error} retry={refresh} />}
        <p aria-live="polite" className="text-sm leading-6">{loading ? '更新预览中…' : data?.description}</p>
        {data?.diagnostics.map((d, index) => (
          <p role="alert" key={index} className={d.severity === 'error' ? 'text-danger' : 'text-warning'}>
            {d.block !== null && `第 ${d.block + 1} 步 · `}{d.message}
          </p>
        ))}
        <div className="flex flex-wrap items-center gap-1">
          <CodeXml className="mr-auto size-5 text-muted" />
          {(['ers', 'lua'] as const).map(id => (
            <Button key={id} size="sm" variant={view === id ? 'secondary' : 'ghost'}
              aria-pressed={view === id} onPress={() => setView(id)}>{id === 'ers' ? '.ers' : 'OCG .lua'}</Button>
          ))}
        </div>
        <pre tabIndex={0} aria-label="脚本预览">{loading ? '…' : managed && view === 'lua' ? 'Ego 专属，无法导出纯 OCG Lua。'
          : data?.[view] ?? '暂无可用预览'}</pre>
        {!demo && <ScriptEditor key={card.code} editor={editor} dictionary={dictionary} view={view} />}
        {managed && <p className="text-warning">移除专属组件后可导出纯 Lua 和双核对拍。</p>}
        {demo && <p className="text-xs text-muted">本地示例代码，未经编译或执行。</p>}
        <Button className="primary-action" isDisabled={!canRun}
          onPress={() => test({ card, snapshotId, blueprint })}><FlaskConical />送入对拍沙盒</Button>
      </Card>
      {!demo && publication(data && !data.diagnostics.some(d => d.severity === 'error') ? blueprint : undefined)}
    </>
  )
}
