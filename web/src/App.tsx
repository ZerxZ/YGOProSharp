import { Button, Modal } from '@heroui/react'
import { FlaskConical, Layers3, Moon, RefreshCw, Sun, Swords } from 'lucide-react'
import { useEffect, useState } from 'react'
import { getStatus, liveApi, messageOf } from './api/client'
import type { Api, Blueprint, CardInfo, Status } from './api/contracts'
import { createDemoApi, demoStatus } from './api/demo'
import { Lobby } from './features/lobby/Lobby'
import { Sandbox } from './features/sandbox/Sandbox'
import { Workshop } from './features/workshop/Workshop'
import { engineNames } from './ui'

const pages = [
  { title: '对局大厅', icon: Swords },
  { title: '制卡工坊', icon: Layers3 },
  { title: '对拍沙盒', icon: FlaskConical },
]
export type Draft = { card: CardInfo; blueprint: Blueprint; snapshotId: string }
export type Source = { api: Api; status: Status; demo: boolean }

export function App() {
  const [theme, setTheme] = useState(() => localStorage.getItem('theme') === 'light' ? 'light' : 'dark')
  const [source, setSource] = useState<Source>()
  const [issue, setIssue] = useState('')
  const [checking, setChecking] = useState(true)
  const [page, setPage] = useState(0)
  const [visited, setVisited] = useState([0])
  const [draft, setDraft] = useState<Draft>()
  const [open, setOpen] = useState(false)

  useEffect(() => {
    document.documentElement.dataset.theme = theme
    document.documentElement.className = theme
    localStorage.setItem('theme', theme)
  }, [theme])

  function navigate(index: number) {
    setPage(index)
    setVisited(current => current.includes(index) ? current : [...current, index])
    document.title = 'YGOProSharp · ' + pages[index]?.title
    window.scrollTo(0, 0)
  }

  useEffect(() => {
    if (!checking) return
    let current = true
    getStatus().then(status => {
      if (!current) return
      setSource({ api: liveApi, status, demo: false })
      setIssue('')
      setDraft(undefined)
      setOpen(false)
    }).catch(error => {
      if (!current) return
      setSource(prev => prev ?? { api: createDemoApi(), status: demoStatus, demo: true })
      setIssue(messageOf(error))
    }).finally(() => { if (current) setChecking(false) })
    return () => { current = false }
  }, [checking])

  const dark = theme === 'dark'
  return (
    <>
      <header className="masthead">
        <div className="wrap">
          <div className="brand"><img src="/mark.svg" width="36" alt="" />YGOPro<span>Sharp</span></div>
          <nav aria-label="主导航">
            {pages.map(({ title, icon: Icon }, index) => (
              <Button key={title} variant="ghost" aria-current={page === index ? 'page' : undefined}
                onPress={() => navigate(index)}><Icon />{title}</Button>
            ))}
          </nav>
          <div className="tools">
            <Button className="connection" variant="ghost" isDisabled={!source} onPress={() => setOpen(true)}>
              <i className={issue ? 'offline' : ''} />
              {checking ? '连接中' : source?.demo ? '演示模式' : issue ? '连接异常' : '服务在线'}
            </Button>
            <Button variant="ghost" isIconOnly aria-label={dark ? '切换到明亮主题' : '切换到星夜主题'}
              onPress={() => setTheme(dark ? 'light' : 'dark')}>{dark ? <Sun /> : <Moon />}</Button>
          </div>
        </div>
      </header>
      {source ? (
        <main key={source.demo ? 'demo' : 'live'}>
          <div hidden={page !== 0}><Lobby {...source} /></div>
          {visited.includes(1) && <div hidden={page !== 1}>
            <Workshop {...source} published={snapshotId => {
              setSource({ ...source, status: { ...source.status, snapshotId } })
              setDraft(undefined)
            }} test={value => { setDraft(value); navigate(2) }} />
          </div>}
          {visited.includes(2) && <div hidden={page !== 2}>
            <Sandbox {...source} key={draft ? JSON.stringify(draft.blueprint) : 'catalog'}
              draft={draft} clearDraft={() => setDraft(undefined)} />
          </div>}
        </main>
      ) : <main role="status" className="wrap py-16 text-muted">正在连接对局服务…</main>}
      <Modal.Backdrop isOpen={open} onOpenChange={setOpen}>
        <Modal.Container>
          <Modal.Dialog>
            <Modal.CloseTrigger aria-label="关闭" />
            <Modal.Header><Modal.Heading>引擎状态</Modal.Heading></Modal.Header>
            <Modal.Body className="gap-3">
              {source?.demo && <p>当前使用本地示例。连接服务后会清空演示房间与草稿。</p>}
              {issue && <p className="text-sm text-muted">{issue}</p>}
              {source?.status.engines.map(e => (
                <div key={e.id} className="flex justify-between gap-4">
                  <strong>{engineNames[e.id]}</strong>
                  <span>{source.demo ? '模拟' : e.available ? '可用' : e.reason ?? '不可用'}</span>
                </div>
              ))}
              <p className="text-xs text-muted">版本 {source?.status.version} · 快照 {source?.status.snapshotId}</p>
            </Modal.Body>
            <Modal.Footer>
              <Button isPending={checking} onPress={() => setChecking(true)}><RefreshCw />重新连接</Button>
            </Modal.Footer>
          </Modal.Dialog>
        </Modal.Container>
      </Modal.Backdrop>
    </>
  )
}
