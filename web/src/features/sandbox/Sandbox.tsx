import { Button, Card, Switch } from '@heroui/react'
import { Columns2, FlaskConical, Play, Repeat2 } from 'lucide-react'
import { useState } from 'react'
import type { Draft, Source } from '../../App'
import { messageOf } from '../../api/client'
import { engines, type CardInfo, type Native, type Result } from '../../api/contracts'
import { useCards } from '../../hooks/useCards'
import { available, engineNames, Feedback, Heading, Picker } from '../../ui'
import { CardLibrary } from '../CardLibrary'

interface Props extends Source { draft?: Draft; clearDraft: () => void }

export function Sandbox(props: Props) {
  const { api, draft, clearDraft } = props
  const catalog = useCards(api, props.status.snapshotId)
  const { card, snapshotId } = draft ?? catalog
  return (
    <>
      <Heading title="双核对拍沙盒" english="Engine Sandbox">
        <p>使用相同种子与输入，逐帧对照原生核和托管核。</p>
      </Heading>
      <div className="wrap workspace studio sandbox">
        {draft ? (
          <Card>
            <Card.Header><Card.Title><FlaskConical />工坊草稿</Card.Title></Card.Header>
            <Card.Content>{draft.card.name} · {draft.blueprint.blocks.length} 个积木</Card.Content>
            <Button variant="secondary" onPress={clearDraft}><Repeat2 />改用卡库</Button>
          </Card>
        ) : <CardLibrary catalog={catalog} />}
        {card && snapshotId && <Runner {...props} key={card.code + ':' + snapshotId}
          card={card} snapshotId={snapshotId} />}
      </div>
    </>
  )
}

function Runner({ api, card, status, snapshotId, draft, demo }: Props & { card: CardInfo; snapshotId: string }) {
  const natives = engines.filter((id): id is Native => id !== 'ego')
  const [native, setNative] = useState<Native>(() => natives.find(id => available(status, id)) ?? 'ygo')
  const [result, setResult] = useState<Result>()
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [diffOnly, setDiffOnly] = useState(false)
  const enabled = available(status, native) && available(status, 'ego')
  const mismatches = result?.frames.filter(row => !row.equal)
  const frames = diffOnly ? mismatches : result?.frames

  async function run() {
    setBusy(true)
    setResult(undefined)
    setError('')
    setDiffOnly(false)
    try {
      setResult(await api.run({
        cardCode: card.code, native, snapshotId, blueprint: draft?.blueprint, seed: ['1', '2', '3', '4'],
      }))
    } catch (reason) { setError(messageOf(reason)) }
    finally { setBusy(false) }
  }

  return (
    <Card className="runner">
      <Card.Header><Card.Title><FlaskConical />{card.name}<span className="serial">#{card.code}</span></Card.Title></Card.Header>
      <p className="text-sm text-muted">{draft ? '使用工坊蓝图临时覆盖单卡效果' : card.text}</p>
      <div className="comparison">
        <Picker label="原生引擎" value={native}
          items={natives.map(id => ({ id, name: engineNames[id], disabled: busy || !available(status, id) }))}
          onChange={id => { setNative(id); setResult(undefined); setError(''); setDiffOnly(false) }} />
        <span className="text-muted">VS</span>
        <span className="managed">Managed Ego</span>
        <Button isDisabled={!enabled} isPending={busy} onPress={run}>
          <Play />{busy ? '运行中…' : demo ? '演示对拍' : '开始对拍'}
        </Button>
      </div>
      {!enabled && <Feedback error="对拍需要一个可用的原生核与托管核。" />}
      {demo && <p className="text-sm text-muted">示例帧仅用于预览。选择 KCG 可查看模拟缺帧，未实际运行引擎。</p>}
      {error && <Feedback error={error} />}
      <div className="frame-heading">
        <Card.Title><Columns2 />事件帧对照</Card.Title>
        {result && <span className={mismatches?.length ? 'text-warning' : 'text-muted'}>
          {result.frames.length} 帧 · {mismatches?.length} 处差异
        </span>}
        <Switch isSelected={diffOnly} isDisabled={!result} size="sm" onChange={setDiffOnly}>
          <Switch.Content><Switch.Control><Switch.Thumb /></Switch.Control>仅看差异</Switch.Content>
        </Switch>
      </div>
      <div className="frame-grid text-muted"><span>序号</span><span>{engineNames[native]}</span><span>Managed Ego</span></div>
      {!frames?.length && <div role="status" className="empty">
        {busy ? '正在获取事件帧…' : !result ? '运行后在这里查看两侧事件帧' : diffOnly ? '未发现差异帧' : '未返回事件帧'}
      </div>}
      {frames?.map(row => (
        <div key={row.seq} className={`frame-grid ${row.equal ? '' : 'different'}`}>
          <span>{row.seq}{!row.equal && ' ≠'}</span>
          {(['native', 'ego'] as const).map(key => (
            <div key={key}>
              <code>{row[key]?.event ?? '缺帧'}</code>
              <p>{row[key]?.summary}</p>
            </div>
          ))}
        </div>
      ))}
    </Card>
  )
}
