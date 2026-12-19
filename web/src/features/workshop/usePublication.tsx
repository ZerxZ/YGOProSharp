import { Button, Card } from '@heroui/react'
import { PackageCheck } from 'lucide-react'
import { useState } from 'react'
import * as v from 'valibot'
import { messageOf, request } from '../../api/client'
import { previewSchema, type Blueprint } from '../../api/contracts'
import { Feedback } from '../../ui'

const id = v.pipe(v.string(), v.nonEmpty())
const copySchema = v.object({ copyId: id, revision: id, baseSnapshotId: id })
const reportSchema = v.object({
  ready: v.boolean(), diagnostics: previewSchema.entries.diagnostics, preflightId: v.nullable(id),
})
const publishedSchema = v.object({ snapshotId: id, previousSnapshotId: id })
const root = '/diy/copies'

export function usePublication(baseSnapshotId: string, published: (id: string) => void) {
  const [copy, setCopy] = useState<v.InferOutput<typeof copySchema>>()
  const [report, setReport] = useState<v.InferOutput<typeof reportSchema>>()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [file, setFile] = useState<File>()
  const [writes, setWrites] = useState<string[]>([])
  const path = root + '/' + encodeURIComponent(copy?.copyId ?? '')
  const revision = copy?.revision
  const ready = report?.ready && report.preflightId && !report.diagnostics.some(d => d.severity === 'error')

  async function perform(action: () => Promise<void>) {
    if (busy) return
    setBusy(true)
    setReport(undefined)
    setError('')
    setNotice('')
    try { await action() }
    catch (reason) { setError(messageOf(reason)) }
    finally { setBusy(false) }
  }

  async function write(input: Blueprint | File) {
    if (!copy) return
    const archive = input instanceof File
    const form = new FormData()
    if (archive) {
      form.append('revision', copy.revision)
      form.append('file', input)
    }
    const result = await request(path + (archive ? '/archive' : '/cards/' + input.cardCode),
      v.object({ revision: id }), archive ? form : { revision, blueprint: input }, 'PUT')
    setCopy({ ...copy, revision: result.revision })
    setWrites([...writes, archive ? input.name : '#' + input.cardCode])
    setNotice('已写入，请预检当前版本。')
  }

  function reset() {
    setCopy(undefined)
    setFile(undefined)
    setWrites([])
  }

  return (blueprint?: Blueprint) => <Card className="col-span-full min-w-0 gap-3 wrap-anywhere">
    <Card.Header><Card.Title><PackageCheck />原子发布</Card.Title></Card.Header>
    <p className="text-sm text-muted">基础快照 {copy?.baseSnapshotId ?? baseSnapshotId}
      {copy && ' · 副本 ' + copy.copyId + ' · 版本 ' + copy.revision}</p>
    {!copy ? <Button className="self-start" isPending={busy} onPress={() => perform(async () => {
      setCopy(await request(root, copySchema, { baseSnapshotId }))
    })}>创建工作副本</Button> : <>
      <div className="flex flex-wrap items-center gap-2">
        <Button variant="secondary" isDisabled={busy || !blueprint || copy.baseSnapshotId !== baseSnapshotId}
          onPress={() => blueprint && perform(() => write(blueprint))}>写入卡牌草稿</Button>
        <input type="file" aria-label="选择工坊归档" className="min-w-0 max-w-full text-sm" disabled={busy}
          onChange={event => setFile(event.target.files?.[0])} />
        <Button variant="outline" isDisabled={busy || !file} onPress={() => file && perform(() => write(file))}>上传归档</Button>
      </div>
      <p className="text-sm">仅发布已写入的副本。{writes.length > 0 && '写入记录 · ' + writes.join('、')}</p>
      <div className="flex flex-wrap gap-2">
        <Button variant="secondary" isDisabled={busy || !writes.length} onPress={() => perform(async () => {
          setReport(await request(path + '/preflight', reportSchema, { revision }))
        })}>预检副本</Button>
        <Button isDisabled={busy || !ready} onPress={() => perform(async () => {
          const result = await request(path + '/publish', publishedSchema, {
            revision, baseSnapshotId: copy.baseSnapshotId, preflightId: report?.preflightId,
          })
          reset()
          setNotice('发布成功 · 新快照 ' + result.snapshotId)
          published(result.snapshotId)
        })}>发布副本</Button>
        <Button variant="ghost" isDisabled={busy} onPress={() => perform(async () => {
          await request(path, v.unknown(), undefined, 'DELETE')
          reset()
          setNotice('已丢弃工作副本。')
        })}>丢弃副本</Button>
      </div>
    </>}
    {report && <p role="status" className={ready ? 'text-success' : 'text-danger'}>{ready ? '预检通过' : '预检未通过'}</p>}
    {report?.diagnostics.map((d, i) => <p role="alert" key={i} className={d.severity === 'error' ? 'text-danger' : 'text-warning'}>
      {d.block != null && '第 ' + (d.block + 1) + ' 步 · '}{d.message}
    </p>)}
    {error && <Feedback error={error} />}
    {(busy || notice) && <p role="status">{busy ? '正在处理…' : notice}</p>}
  </Card>
}
