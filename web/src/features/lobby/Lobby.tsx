import { Button, Modal } from '@heroui/react'
import { DoorOpen, Radio, Swords } from 'lucide-react'
import { useState } from 'react'
import type { Source } from '../../App'
import { messageOf } from '../../api/client'
import type { Admission } from '../../api/contracts'
import { useResource } from '../../hooks/useResource'
import { Feedback, Heading } from '../../ui'
import { DuelTable } from './DuelTable'
import { CreatePanel } from './CreatePanel'
import { RoomBrowser } from './RoomBrowser'

export function Lobby({ api, status, demo }: Source) {
  const { data: rooms = [], loading, refresh, error } = useResource(api.rooms)
  const [session, setSession] = useState<Admission>()
  const [busy, setBusy] = useState(false)
  const [failure, setFailure] = useState('')
  async function connect(request: Promise<Admission>) {
    setBusy(true)
    setFailure('')
    try {
      setSession(await request)
      refresh()
    } catch (reason) {
      setFailure(messageOf(reason))
    } finally {
      setBusy(false)
    }
  }

  return (
    <>
      <Heading title="对局大厅" english="Duel Lobby">
        <div className="statistics">
          <span><Radio />公开房间 <b>{rooms.length}</b></span>
          <span><DoorOpen />可加入 <b>{rooms.filter(r => r.state === 'waiting' && r.players < r.capacity).length}</b></span>
          <span><Swords />对局中 <b>{rooms.filter(r => r.state === 'playing').length}</b></span>
        </div>
      </Heading>
      <div className="wrap workspace lobby">
        <RoomBrowser rooms={rooms} loading={loading} busy={busy} refresh={refresh} error={error}
          enter={(room, watch) => connect(api.enter(room.id, watch ? 'spectator' : 'player'))} />
        <CreatePanel status={status} busy={busy} create={settings => connect(api.create(settings))} />
      </div>
      <Modal.Backdrop isOpen={Boolean(session || failure)} onOpenChange={open => {
        if (!open) { setSession(undefined); setFailure(''); refresh() }
      }}>
        <Modal.Container size="lg" scroll="inside">
          <Modal.Dialog>
            <Modal.CloseTrigger aria-label="关闭" />
            <Modal.Header>
              <Modal.Heading>{session ? session.room.name : '无法进入房间'}</Modal.Heading>
            </Modal.Header>
            <Modal.Body className="gap-3">
              {session && <DuelTable session={session} api={api} demo={demo} />}
              {failure && <Feedback error={failure} />}
            </Modal.Body>
            <Modal.Footer><Button slot="close">返回大厅</Button></Modal.Footer>
          </Modal.Dialog>
        </Modal.Container>
      </Modal.Backdrop>
    </>
  )
}
