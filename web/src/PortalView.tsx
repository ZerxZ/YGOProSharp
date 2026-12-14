import React, { useEffect, useState, useCallback, useRef, useMemo } from 'react';
import {
  Alert,
  Button,
  Card,
  Chip,
  Input,
  Label,
  SearchField,
  Surface,
  Switch,
  Tabs,
  Spinner,
  TextField
} from '@heroui/react';
import {
  Sparkles, Video, ShieldCheck, Search, Eye, Plus, BookOpen, Radio
} from 'lucide-react';
import { apiFetch, setPortalCsrfToken } from './api';
import { fetchReplayPage, replayPageSize, watchPage, type ReplayPage } from './historyQueries';
import { QuickCopyPill, RoomConfigurator } from './RoomConfigurator';
import {
  SmallCopy,
  LpVersusBar,
  type PortalUser,
  type SurfaceInfo
} from './portal/portalTypes';
import { PortalAuthModal } from './portal/PortalAuthModal';
import { PortalAiTokenCenter } from './portal/PortalAiTokenCenter';
import { TagForceCommandPad } from './portal/TagForceCommandPad';
import { ReplayReviewPanel } from './portal/ReplayReviewPanel';
import { CARD_BITS, formatStatDisplay, resolveCardFrameTheme } from './diy/ygoCardTaxonomy';
import type { ConsoleLogEntry } from './components/WorkspaceShell';
import { DuelLobby, type RoomFilter, type LobbyStatus } from './portal/DuelLobby';
import { LobbyEvents, PortalFrame, PortalPanel, usePortalPage, type AuthMode, type PanelKey } from './portal/DuelPortal';

export type { SurfaceInfo } from './portal/portalTypes';

const DeckSixDimRadarSection = React.lazy(() => import('./portal/DeckSixDimRadarSection').then(m => ({ default: m.DeckSixDimRadarSection })));
const PortalDiyWorkshop = React.lazy(() => import('./portal/PortalDiyWorkshop').then(m => ({ default: m.PortalDiyWorkshop })));
const CodeMirrorEditor = React.lazy(() => import('./components/CodeMirrorEditor').then(m => ({ default: m.CodeMirrorEditor })));

function RoomDetailBody({
  room,
  portalUser,
  onRequireAuth,
  notify
}: {
  room: any;
  portalUser: PortalUser | null;
  onRequireAuth: () => void;
  notify: (t: string, k?: 'ok' | 'err') => void;
}) {
  const hostPw = room.summary.hostPassword || room.summary.roomName;
  const isTag = room.summary.mode === 2;

  return (
    <div className="space-y-3 text-xs">
      <Surface variant="secondary" className="rounded-xl p-3 space-y-2.5 border border-border">
        <div className="flex items-center justify-between gap-2">
          <span className="font-bold text-sm text-emerald-300 truncate">{room.summary.roomName}</span>
          <Chip size="sm" variant="soft" className="h-5 px-2 text-[10px]">
            MR{room.summary.masterRule} · {room.summary.banlistName || '无禁限'}
          </Chip>
        </div>

        <LpVersusBar
          team0Lp={room.summary.team0Lp}
          team1Lp={room.summary.team1Lp}
          startLp={room.summary.startLp}
          turnCount={room.summary.turnCount}
          isTag={isTag}
        />

        <div className="flex items-center justify-between gap-2 flex-wrap pt-0.5">
          <span className="text-muted truncate">
            进房密码: <code className="font-mono text-foreground font-semibold">{hostPw}</code>
          </span>
          <QuickCopyPill text={hostPw} label="复制口令" onCopied={() => notify(`已复制主机密码：${hostPw}`)} />
        </div>

        {room.summary.fullHostPassword && room.summary.fullHostPassword !== room.summary.roomName && (
          <div className="flex items-center justify-between gap-2 flex-wrap pt-2 border-t border-separator">
            <span className="text-muted truncate">
              完整规则串: <code className="font-mono text-emerald-300">{room.summary.fullHostPassword}</code>
            </span>
            <QuickCopyPill
              text={room.summary.fullHostPassword}
              label="复制规则串"
              onCopied={() => notify(`已复制规则口令：${room.summary.fullHostPassword}`)}
            />
          </div>
        )}
      </Surface>

      {isTag && (
        <TagForceCommandPad
          roomName={room.summary.roomName}
          slots={room.summary.slots || []}
          user={portalUser}
          onRequireAuth={onRequireAuth}
          notify={notify}
        />
      )}

      <Surface variant="secondary" className="rounded-xl p-3 space-y-1.5 border border-border">
        <div className="font-semibold text-sky-300 flex items-center justify-between">
          <span>观战席 ({(room.summary.observers || []).length} 人)</span>
          <span className="text-[10px] text-muted">满座进房自动转观战</span>
        </div>
        {(room.summary.observers || []).length > 0 ? (
          <div className="flex flex-wrap gap-1.5 pt-0.5">
            {(room.summary.observers || []).map((obs: any, idx: number) => (
              <Chip key={`${obs.playerName}-${idx}`} size="sm" variant="soft" color="accent" className="h-5 px-2 text-[11px]">
                <Eye className="w-3 h-3" />
                <Chip.Label>{obs.playerName}</Chip.Label>
              </Chip>
            ))}
          </div>
        ) : (
          <div className="text-muted text-[11px]">当前暂无观战观众</div>
        )}
      </Surface>

      <div className="space-y-1.5">
        <div className="font-semibold text-foreground flex items-center justify-between">
          <span>实时公开战况与房间聊天</span>
          <span className="text-[10px] text-muted">战争迷雾保护</span>
        </div>
        <Surface variant="secondary" className="h-64 overflow-y-auto rounded-xl p-3 space-y-1.5 border border-border">
          {(room.publicEvents || []).length === 0 && (room.chats || []).length === 0 && (
            <div className="text-muted text-center py-10">等待玩家出牌或发言...</div>
          )}
          {(room.publicEvents || []).map((e: any, i: number) => (
            <div key={`e-${i}`} className="text-emerald-300 leading-relaxed font-mono text-[11px]">
              · {e.summary}
            </div>
          ))}
          {(room.chats || []).map((c: any, i: number) => {
            const st = Number(c.senderType ?? 16);
            const badge =
              st === 8
                ? { text: '系统', cls: 'bg-amber-500/20 text-amber-300 border-amber-500/30' }
                : st >= 0 && st < 4
                  ? isTag
                    ? st < 2
                      ? { text: 'A队', cls: 'bg-emerald-500/20 text-emerald-300 border-emerald-500/30' }
                      : { text: 'B队', cls: 'bg-sky-500/20 text-sky-300 border-sky-500/30' }
                    : st === 0
                      ? { text: '0席', cls: 'bg-emerald-500/20 text-emerald-300 border-emerald-500/30' }
                      : { text: '1席', cls: 'bg-sky-500/20 text-sky-300 border-sky-500/30' }
                  : { text: '观战', cls: 'bg-surface-tertiary text-muted border-border' };
            return (
              <div key={`c-${i}`} className="text-foreground flex items-baseline gap-1.5 flex-wrap leading-relaxed">
                <span className={`px-1.5 py-0.2 rounded border text-[10px] font-semibold ${badge.cls}`}>{badge.text}</span>
                <span className="text-amber-300 font-medium">{c.senderName}:</span>
                <span>{c.message}</span>
              </div>
            );
          })}
        </Surface>
      </div>
    </div>
  );
}

export function UserPortalApp({
  surfaceInfo,
  onNavigateAdmin
}: {
  surfaceInfo: SurfaceInfo;
  onNavigateAdmin?: () => void;
}) {
  const page = usePortalPage();
  const tab = page.key;
  const [portalUser, setPortalUser] = useState<PortalUser | null>(null);
  const [authModalMode, setAuthModalMode] = useState<AuthMode | null>(null);
  const [roomFilter, setRoomFilter] = useState<RoomFilter>('all');
  const [roomKeyword, setRoomKeyword] = useState<string>('');

  const [panel, setPanel] = useState<PanelKey | null>(null);
  const [preset, setPreset] = useState('std_1v1');
  const [status, setStatus] = useState<LobbyStatus>('loading');
  const [connected, setConnected] = useState(false);
  const [busy, setBusy] = useState(false);
  const [recentUnavailable, setRecentUnavailable] = useState(false);
  const [packagesUnavailable, setPackagesUnavailable] = useState(false);
  const lobbyRequest = useRef(0);
  const roomRequest = useRef(0);
  const [consoleLogs, setConsoleLogs] = useState<ConsoleLogEntry[]>([]);

  const [overview, setOverview] = useState<any>(null);
  const [rooms, setRooms] = useState<any[]>([]);
  const [selectedRoom, setSelectedRoom] = useState<any>(null);
  const [selectedReplayDetail, setSelectedReplayDetail] = useState<any>(null);
  const [loadingReplayId, setLoadingReplayId] = useState<number | null>(null);
  const replayRequest = useRef(0);
  const [recentPage, setRecentPage] = useState<ReplayPage | null>(null);
  const [replayQuery, setReplayQuery] = useState<{ filter: string; cursors: number[] }>({ filter: '', cursors: [] });
  const [searchPage, setSearchPage] = useState<ReplayPage | null>(null);
  const [searchFailed, setSearchFailed] = useState(false);
  const { filter: replayFilter, cursors } = replayQuery;
  const showRecent = !replayFilter.trim() && cursors.length === 0;
  const replayPage = showRecent ? recentPage : searchPage;
  const replayUnavailable = showRecent ? recentUnavailable : searchFailed;
  const filteredReplays = replayPage?.replays ?? [];
  const replayOffset = cursors.length * replayPageSize;
  const [diyPackages, setDiyPackages] = useState<any[]>([]);
  const [cards, setCards] = useState<any[] | null>(null);
  const [searching, setSearching] = useState(false);
  const [catalogTool, setCatalogTool] = useState('cards');
  const [cardQuery, setCardQuery] = useState('');
  const [diyOnlySearch, setDiyOnlySearch] = useState(false);
  const [chaosDeck, setChaosDeck] = useState<any>(null);
  const [toast, setToast] = useState<{ text: string; kind: 'ok' | 'err' } | null>(null);
  const wsRef = useRef<WebSocket | null>(null);
  const replayTheaterRef = useRef<HTMLDivElement | null>(null);
  const selectedRoomNameRef = useRef<string | null>(null);
  selectedRoomNameRef.current = panel === 'room' ? selectedRoom?.summary?.roomName : null;
  const closePanel = useCallback(() => {
    roomRequest.current++;
    setPanel(null);
    setSelectedRoom(null);
  }, []);
  useEffect(() => { closePanel(); }, [tab, closePanel]);

  const [vpassName, setVpassName] = useState('');
  const [vpassCode, setVpassCode] = useState('');
  const [vpassResult, setVpassResult] = useState('');

  const [tTag, setTTag] = useState('weekly');
  const [tPlayer, setTPlayer] = useState('');
  const [tYdk, setTYdk] = useState('');
  const [tResultHash, setTResultHash] = useState('');

  const pushLog = useCallback((source: string, message: string, level: ConsoleLogEntry['level'] = 'info') => {
    const time = new Date().toLocaleTimeString('zh-CN', { hour12: false });
    setConsoleLogs((prev) => [{ id: `${Date.now()}-${Math.random()}`, time, level, source, message }, ...prev].slice(0, 60));
  }, []);

  const notify = useCallback((text: string, kind: 'ok' | 'err' = 'ok') => {
    setToast({ text, kind });
    setTimeout(() => setToast((cur) => (cur?.text === text ? null : cur)), 3600);
  }, []);

  const refreshPortalAuth = useCallback(async () => {
    try {
      const me = await apiFetch<{ authenticated: boolean; user: PortalUser | null }>('/api/portal/auth/me');
      if (me.authenticated && me.user) {
        setPortalCsrfToken(me.user.csrfToken);
        setPortalUser(me.user);
      } else {
        setPortalCsrfToken('');
        setPortalUser(null);
      }
    } catch {
      setPortalCsrfToken('');
      setPortalUser(null);
    }
  }, []);

  const loadLobby = useCallback(async () => {
    const request = ++lobbyRequest.current;
    setBusy(true);
    // 房间先到先显示，战报或扩展包加载较慢时也能继续操作。
    const current = () => request === lobbyRequest.current;
    const updateList = async (path: string, key: string, update: (items: any[]) => void, failed: (value: boolean) => void) => {
      try {
        const response = await apiFetch(path);
        if (!current()) return;
        if (!Array.isArray(response?.[key])) {
          failed(true);
          return;
        }
        update(response[key]);
        failed(false);
      } catch {
        if (current()) failed(true);
      }
    };
    // 大厅广播只更新最新一页，避免把正在查看的搜索结果或历史页冲掉。
    void fetchReplayPage('').then(page => {
      if (!current()) return;
      setRecentPage(page);
      setRecentUnavailable(false);
    }).catch(() => { if (current()) setRecentUnavailable(true); });
    void updateList('/api/portal/diy/packages', 'packages', setDiyPackages, setPackagesUnavailable);
    void apiFetch('/api/portal/overview').then(ov => {
      if (current()) setOverview(ov);
    }).catch(() => { /* 保留上次的大厅信息和联机地址 */ });
    await updateList('/api/portal/rooms', 'rooms', setRooms, failed => setStatus(failed ? 'offline' : 'ready'));
    if (current()) setBusy(false);
  }, []);

  const openRoomDetail = useCallback(
    async (roomName: string, refresh = false) => {
      const request = ++roomRequest.current;
      try {
        const res = await apiFetch(`/api/portal/rooms/${encodeURIComponent(roomName)}`);
        if (request !== roomRequest.current) return;
        setSelectedRoom(res.room);
        if (!refresh) setPanel('room');
      } catch (err) {
        if (request !== roomRequest.current) return;
        if (refresh) closePanel();
        notify(err instanceof Error ? err.message : '房间已结束', 'err');
      }
    },
    [closePanel, notify]
  );

  const closeReplayDetail = () => {
    replayRequest.current++;
    setSelectedReplayDetail(null);
    setLoadingReplayId(null);
  };

  const changeReplayQuery = (filter: string, cursors: number[] = []) => {
    closeReplayDetail();
    setSearchPage(null);
    setSearchFailed(false);
    setReplayQuery({ filter, cursors });
  };

  useEffect(() => {
    if (showRecent) return;
    return watchPage(
      signal => fetchReplayPage(replayQuery.filter, replayQuery.cursors.at(-1), signal),
      setSearchPage,
      () => setSearchFailed(true),
      replayQuery.cursors.length ? 0 : 300
    );
  }, [showRecent, replayQuery]);

  const openReplayDetail = useCallback(
    async (duelId: number) => {
      const request = ++replayRequest.current;
      setLoadingReplayId(duelId);
      try {
        const detail = replayPage?.detail?.duelId === duelId
          ? replayPage.detail
          : await apiFetch(`/api/portal/replays/${duelId}/detail`);
        if (request !== replayRequest.current) return;
        setSelectedReplayDetail(detail);
        setTimeout(() => {
          if (request === replayRequest.current) replayTheaterRef.current?.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }, 80);
      } catch (err) {
        if (request === replayRequest.current) notify(err instanceof Error ? err.message : '读取赛后复盘详情失败', 'err');
      } finally {
        if (request === replayRequest.current) setLoadingReplayId(null);
      }
    },
    [notify, replayPage?.detail]
  );

  useEffect(() => {
    refreshPortalAuth();
    loadLobby();


    let disposed = false;
    let attempt = 0;
    let retryTimer: ReturnType<typeof setTimeout> | null = null;
    let debounceTimer: ReturnType<typeof setTimeout> | null = null;

    const scheduleRefresh = () => {
      if (debounceTimer) return;
      debounceTimer = setTimeout(() => {
        debounceTimer = null;
        if (disposed) return;
        loadLobby();
        if (selectedRoomNameRef.current) {
          openRoomDetail(selectedRoomNameRef.current, true);
        }
      }, 280);
    };

    const connectPublicWs = () => {
      if (disposed) return;
      const proto = window.location.protocol === 'https:' ? 'wss:' : 'ws:';
      const ws = new WebSocket(`${proto}//${window.location.host}/ws/public`);
      wsRef.current = ws;
      ws.onopen = () => {
        if (disposed) return;
        if (attempt > 0) scheduleRefresh();
        attempt = 0;
        setConnected(true);
        pushLog('大厅', '已连接实时广播');
      };
      ws.onmessage = (ev) => {
        try {
          const parsed = JSON.parse(ev.data);
          const typeStr = String(parsed.type || 'lobby.sync');
          const evtData = parsed.data ?? parsed.payload;
          const summaryStr =
            evtData?.summary ||
            evtData?.message ||
            evtData?.roomName ||
            '大厅状态已同步';
          pushLog(typeStr, String(summaryStr), typeStr.includes('chat') ? 'chat' : 'event');
        } catch {
          pushLog('ws.public', '收到大厅状态更新');
        }
        scheduleRefresh();
      };
      ws.onclose = () => {
        if (disposed) return;
        setConnected(false);
        if (attempt === 0) pushLog('大厅', '广播连接中断，正在重连', 'warn');
        const delayMs = Math.min(15000, 1000 * Math.pow(2, Math.min(attempt++, 4)));
        retryTimer = setTimeout(connectPublicWs, delayMs);
      };
    };

    connectPublicWs();
    return () => {
      disposed = true;
      if (retryTimer) clearTimeout(retryTimer);
      if (debounceTimer) clearTimeout(debounceTimer);
      wsRef.current?.close();
    };
  }, [loadLobby, openRoomDetail, pushLog, refreshPortalAuth]);

  const handlePortalLogout = async () => {
    try {
      await apiFetch('/api/portal/auth/logout', { method: 'POST', body: '{}' });
    } catch {
      // ignore
    }
    setPortalCsrfToken('');
    setPortalUser(null);
    notify('已退出玩家账号');
  };

  const closeOwnRoom = async (roomName: string) => {
    try {
      await apiFetch(`/api/portal/rooms/${encodeURIComponent(roomName)}`, { method: 'DELETE' });
      notify(`已关闭房间 ${roomName}`);
      if (selectedRoom?.summary?.roomName === roomName) {
        closePanel();
      }
      loadLobby();
    } catch (err) {
      notify(err instanceof Error ? err.message : '关闭房间失败', 'err');
    }
  };

  const runSearch = async (e?: React.FormEvent) => {
    e?.preventDefault();
    if (searching) return;
    setSearching(true);
    try {
      const res = await apiFetch(
        `/api/portal/cards/search?q=${encodeURIComponent(cardQuery)}&diyOnly=${diyOnlySearch}&limit=36`
      );
      setCards(res.cards || []);
    } catch (err) {
      notify(err instanceof Error ? err.message : '检索失败', 'err');
    } finally {
      setSearching(false);
    }
  };

  const drawChaos = async () => {
    try {
      const res = await apiFetch('/api/portal/decks/chaos-preview', {
        method: 'POST',
        body: JSON.stringify({ mainSize: 40, pureChaos: false })
      });
      setChaosDeck(res);
    } catch (err) {
      notify(err instanceof Error ? err.message : '试抽失败', 'err');
    }
  };

  const submitVpass = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const res = await apiFetch('/api/portal/player/vpass', {
        method: 'POST',
        body: JSON.stringify({ playerName: vpassName, vpass: vpassCode })
      });
      setVpassResult(res.loginFormat);
      notify(res.message);
    } catch (err) {
      notify(err instanceof Error ? err.message : '绑定失败', 'err');
    }
  };

  const submitTournamentDeck = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!tYdk.trim()) {
      notify('请先粘贴或输入 .ydk 卡组文本内容', 'err');
      return;
    }
    try {
      const res = await apiFetch('/api/portal/tournament-decks', {
        method: 'POST',
        body: JSON.stringify({ tournamentTag: tTag, playerName: tPlayer, ydkContent: tYdk })
      });
      setTResultHash(res.deckHash);
      notify(`交牌成功！主:${res.mainCount} 额:${res.extraCount} 副:${res.sideCount}`);
    } catch (err) {
      notify(err instanceof Error ? err.message : '交牌失败', 'err');
    }
  };

  const filteredRooms = useMemo(() => {
    return rooms.filter((r) => {
      if (roomFilter === 'lobby' && r.state !== 'Lobby') return false;
      if (roomFilter === 'duel' && r.state === 'Lobby') return false;
      if (roomFilter === 'tag' && r.mode !== 2) return false;
      if (roomFilter === 'random' && (!r.randomDeckMode || r.randomDeckMode === 'None')) return false;
      if (roomKeyword.trim()) {
        const kw = roomKeyword.trim().toLowerCase();
        const inName = String(r.roomName || '').toLowerCase().includes(kw);
        const inSlot = (r.slots || []).some((s: any) => String(s.playerName || '').toLowerCase().includes(kw));
        if (!inName && !inSlot) return false;
      }
      return true;
    });
  }, [rooms, roomFilter, roomKeyword]);

  const gameHost = overview?.publicGameHost || surfaceInfo.publicGameHost || window.location.hostname;
  const gamePort = overview?.gamePort || surfaceInfo.gamePort || 7911;
  const fullServerAddr = `${gameHost}:${gamePort}`;

  const showPanel = (key: PanelKey, mode = 'std_1v1') => {
    roomRequest.current++;
    if (key === 'create') setPreset(mode);
    setPanel(key);
  };

  return (
    <PortalFrame page={page} user={portalUser} onAuth={setAuthModalMode} onLogout={handlePortalLogout}
      onAdmin={surfaceInfo.unifiedPortal !== false ? onNavigateAdmin : undefined} onPanel={showPanel}>
      {panel === 'guides' && (
        <PortalPanel title="联机指南" icon={BookOpen} onClose={closePanel}>
          <div className="space-y-3 text-xs">
            <Surface variant="secondary" className="rounded-xl p-3 space-y-2 border border-border">
              <div className="font-semibold text-emerald-300">MDPro3 / YGOPro 客户端三步直连</div>
              <div className="space-y-1 text-muted leading-relaxed">
                <div>① 打开游戏客户端进入「联机模式」</div>
                <div>
                  ② 主机地址填 <code className="text-foreground font-mono">{gameHost}</code>，端口填{' '}
                  <code className="text-foreground font-mono">{gamePort}</code>
                </div>
                <div>③ 主机密码框粘贴房间名或下方规则前缀口令（输入 R#编号 可直接看云回放）</div>
              </div>
              <QuickCopyPill
                text={fullServerAddr}
                label={`复制地址 ${fullServerAddr}`}
                onCopied={() => notify(`已复制服务器地址：${fullServerAddr}`)}
              />
            </Surface>

            <div className="space-y-2">
              <div className="font-semibold text-foreground px-0.5">免登录客户端建房规则前缀</div>
              {(overview?.ruleGuides || []).map((g: any) => (
                <Surface key={g.prefix} variant="secondary" className="rounded-xl p-3 space-y-1 border border-border">
                  <div className="flex items-center justify-between">
                    <span className="font-mono font-bold text-emerald-300">{g.prefix}</span>
                    <SmallCopy text={g.prefix} label="复制" onCopied={() => notify(`已复制口令模板：${g.prefix}`)} />
                  </div>
                  <div className="font-semibold text-foreground">{g.title}</div>
                  <div className="text-[11px] text-muted leading-relaxed">{g.desc}</div>
                </Surface>
              ))}
            </div>
          </div>
        </PortalPanel>
      )}
      {panel === 'events' && (
        <PortalPanel title="大厅动态" icon={Radio} onClose={closePanel}>
          <LobbyEvents logs={consoleLogs} />
        </PortalPanel>
      )}
      {panel === 'room' && selectedRoom && (
        <PortalPanel title="房间实况" icon={Eye} onClose={closePanel}>
          <RoomDetailBody room={selectedRoom} portalUser={portalUser}
            onRequireAuth={() => setAuthModalMode('login')} notify={notify} />
        </PortalPanel>
      )}
      {panel === 'create' && (
        <PortalPanel title="创建房间" icon={Plus} wide onClose={closePanel}>
          <RoomConfigurator
            apiEndpoint="/api/portal/rooms"
            initialPreset={preset}
            canCreateOnServer={Boolean(portalUser)}
            canIssueAiTokens={Boolean(portalUser?.allowedMcpRolesToIssue?.includes('player'))}
            banlists={overview?.banlists || []}
            onRequireAuth={() => setAuthModalMode('login')}
            onCreated={loadLobby}
            onViewRoom={name => openRoomDetail(name)}
            notify={notify}
          />
        </PortalPanel>
      )}
      {authModalMode && (
        <PortalAuthModal
          mode={authModalMode}
          currentUser={portalUser}
          onSwitchMode={setAuthModalMode}
          onClose={() => setAuthModalMode(null)}
          onAuthenticated={(u, msg) => {
            setPortalCsrfToken(u.csrfToken);
            setPortalUser(u);
            setAuthModalMode(null);
            notify(msg);
          }}
        />
      )}
      {toast && (
        <div className="fixed bottom-20 md:bottom-10 right-4 left-4 sm:left-auto sm:max-w-md z-[100] animate-slide-up" role="status">
          <Alert status={toast.kind === 'ok' ? 'success' : 'danger'} className="shadow-2xl">
            <Alert.Indicator />
            <Alert.Content><Alert.Title className="text-sm">{toast.text}</Alert.Title></Alert.Content>
          </Alert>
        </div>
      )}
      {tab === 'lobby' && (
        <DuelLobby
          overview={overview} server={fullServerAddr} status={status} connected={connected} busy={busy}
          count={rooms.length} shown={filteredRooms.length} filter={roomFilter} keyword={roomKeyword}
          replays={recentPage?.replays ?? []} onReplay={id => { changeReplayQuery(''); window.location.hash = 'replays'; openReplayDetail(id); }}
          onFilter={setRoomFilter} onKeyword={setRoomKeyword} onPanel={showPanel}
          onCreate={id => showPanel('create', id)} onRefresh={loadLobby}
          onCopyError={() => notify('复制失败，请长按或选中联机地址复制', 'err')}
        >
          <div className="duel-rooms">
            {filteredRooms.map((r) => {
              const observers: any[] = r.observers || [];
              const hostPw = r.hostPassword || r.roomName;
              const isSelected = selectedRoom?.summary?.roomName === r.roomName;
              const isTag = r.mode === 2;
              return (
                <div
                  key={r.roomName}
                  onClick={() => openRoomDetail(r.roomName)}
                  className="cursor-pointer transition active:scale-[0.996]"
                >
                  <Card
                    className={`rounded-xl p-3.5 space-y-2.5 transition ${
                      isSelected
                        ? 'border-accent ring-1 ring-accent/35'
                        : 'hover:border-foreground/25'
                    }`}
                  >
                    <div className="flex items-center justify-between gap-2 flex-wrap">
                      <div className="flex items-center gap-2 min-w-0">
                        <span
                          className={`w-2 h-2 rounded-full shrink-0 ${
                            r.state === 'Lobby' ? 'bg-amber-400' : 'bg-emerald-400 animate-pulse'
                          }`}
                        />
                        <span className="font-bold text-sm text-foreground truncate">{r.roomName}</span>
                      </div>
                      <div className="flex items-center gap-1.5 shrink-0">
                        {r.randomDeckMode && r.randomDeckMode !== 'None' && (
                          <Chip size="sm" variant="soft" className="h-5 px-2 text-[10px]">
                            {r.randomDeckMode}
                          </Chip>
                        )}
                        <Chip
                          size="sm"
                          variant="soft"
                          color={r.state === 'Lobby' ? 'warning' : 'success'}
                          className="h-5 px-2 text-[10px]"
                        >
                          {isTag ? '2v2 双打' : r.mode === 1 ? 'Match' : '1v1'} ·{' '}
                          {r.state === 'Lobby' ? '待开局' : '决斗中'}
                        </Chip>
                      </div>
                    </div>

                    <LpVersusBar
                      team0Lp={r.team0Lp}
                      team1Lp={r.team1Lp}
                      startLp={r.startLp}
                      turnCount={r.turnCount}
                      isTag={isTag}
                    />

                    <Surface variant="secondary" className="flex items-center justify-between gap-2 px-2.5 py-1.5 rounded-lg text-xs border border-border/70">
                      <span className="text-muted truncate">
                        口令: <code className="text-emerald-400 font-mono font-bold">{hostPw}</code>
                      </span>
                      <QuickCopyPill
                        text={hostPw}
                        label="复制口令"
                        onCopied={() => notify(`已复制房间主机密码：${hostPw}`)}
                      />
                    </Surface>

                    <div className="grid grid-cols-2 gap-1.5 text-xs">
                      {r.slots.map((s: any) => (
                        <div
                          key={s.seatIndex}
                          className={`px-2.5 py-1.5 rounded-lg border flex items-center justify-between gap-1 ${
                            s.playerName
                              ? 'bg-surface-secondary border-border text-foreground'
                              : 'bg-background/40 border-dashed border-border/70 text-muted'
                          }`}
                        >
                          <span className="truncate">
                            <span className="text-muted font-mono mr-1">#{s.seatIndex}</span>
                            {s.playerName || '空席待入'}
                          </span>
                          {s.isHost ? (
                            <span className="text-amber-400 text-[10px] shrink-0">房主</span>
                          ) : s.playerName && r.state === 'Lobby' ? (
                            <span className={`text-[10px] shrink-0 ${s.isReady ? 'text-emerald-400' : 'text-muted'}`}>
                              {s.isReady ? '就绪' : '准备中'}
                            </span>
                          ) : null}
                        </div>
                      ))}
                    </div>

                    <div className="pt-2 border-t border-separator flex items-center justify-between gap-2 text-[11px] text-muted">
                      <div className="flex items-center gap-1 truncate">
                        <Eye className="w-3.5 h-3.5 text-sky-400 shrink-0" />
                        <span>观众 {r.observerCount ?? observers.length}</span>
                        {observers.length > 0 && (
                          <span className="text-foreground/80 truncate">
                            · {observers.map((o: any) => o.playerName).join('、')}
                          </span>
                        )}
                      </div>
                      <div className="flex items-center gap-2 shrink-0" onClick={(e) => e.stopPropagation()}>
                        <Button variant="ghost" size="sm" className="text-accent" onPress={() => openRoomDetail(r.roomName)}>查看实况 →</Button>
                        {portalUser &&
                          r.ownerUsername &&
                          portalUser.username.toLowerCase() === String(r.ownerUsername).toLowerCase() && (
                            <Button
                              size="sm"
                              variant="danger-soft"
                              className="h-6 px-2 text-[11px]"
                              onPress={() => closeOwnRoom(r.roomName)}
                            >
                              关房
                            </Button>
                          )}
                      </div>
                    </div>
                  </Card>
                </div>
              );
            })}
          </div>
        </DuelLobby>
      )}

      {((tab === 'replays' && replayUnavailable) || (tab === 'diy_workshop' && packagesUnavailable)) && (
        <div className="duel-notice mb-4" role="status">
          {tab === 'replays' ? '战报列表暂时无法更新' : '扩展包列表暂时无法更新'}
          <Button size="sm" variant="secondary" onPress={() => {
            if (tab === 'replays' && !showRecent) changeReplayQuery(replayFilter, cursors);
            else void loadLobby();
          }}>重试</Button>
        </div>
      )}
      <React.Suspense fallback={<div className="grid place-items-center py-16"><Spinner aria-label="正在加载工具" /></div>}>
        {tab === 'ai_tokens' && (
          <PortalAiTokenCenter
            user={portalUser}
            mcpPortHint={surfaceInfo.mcpPortHint}
            onRequireAuth={() => setAuthModalMode('register')}
            notify={notify}
          />
        )}

        {tab === 'replays' && (
          <div className="space-y-4 animate-fade-in">
            <div className="scroll-mt-24" ref={replayTheaterRef}>
              {selectedReplayDetail && (
                <ReplayReviewPanel
                  detail={selectedReplayDetail}
                  onClose={closeReplayDetail}
                  notify={notify}
                />
              )}
            </div>

            <Card className="rounded-xl p-4 sm:p-5 space-y-4">
              <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                <div>
                  <h2 className="text-sm sm:text-base font-bold flex items-center gap-2">
                    <Video className="w-4 h-4 text-emerald-400" /> 历史战报
                  </h2>
                  <p className="text-[11px] text-muted mt-0.5">
                    在游戏客户端输入 <code className="text-emerald-400 font-mono">R#编号</code> 可直接观看云回放；点击「AI 复盘详情」查看 0~100 发挥评分与时间轴
                  </p>
                </div>
                <SearchField
                  aria-label="筛选历史战报"
                  variant="secondary"
                  value={replayFilter}
                  onChange={value => changeReplayQuery(value)}
                  className="sm:w-60"
                >
                  <SearchField.Group>
                    <SearchField.SearchIcon />
                    <SearchField.Input placeholder="选手名、房间名或 R#编号" className="text-xs" />
                    <SearchField.ClearButton />
                  </SearchField.Group>
                </SearchField>
              </div>

              <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                <span role="status" className="text-muted">
                  {replayPage ? (filteredReplays.length
                    ? `${replayFilter.trim() ? '匹配结果' : '全部战报'} · 第 ${replayOffset + 1}–${replayOffset + filteredReplays.length} 条`
                    : '暂无匹配的历史战报') : !replayUnavailable && '正在查询战报…'}
                </span>
                <div className="flex items-center gap-2">
                  <Button size="sm" variant="secondary" isDisabled={!cursors.length}
                    onPress={() => changeReplayQuery(replayFilter, cursors.slice(0, -1))}>上一页</Button>
                  <Button size="sm" variant="secondary" isDisabled={!replayPage?.nextBeforeId}
                    onPress={() => {
                      if (replayPage?.nextBeforeId) changeReplayQuery(replayFilter, [...cursors, replayPage.nextBeforeId]);
                    }}>下一页</Button>
                </div>
              </div>

              {/* 移动端卡片列表 */}
              <div className="md:hidden space-y-2.5">
                {filteredReplays.map((r) => (
                  <Surface
                    key={r.id}
                    variant="secondary"
                    className={`rounded-xl p-3.5 space-y-2.5 text-xs border ${
                      selectedReplayDetail?.duelId === r.id ? 'border-accent' : 'border-border'
                    }`}
                  >
                    <div onClick={() => openReplayDetail(r.id)} className="space-y-2 cursor-pointer">
                      <div className="flex items-center justify-between gap-2">
                        <div className="flex items-center gap-2">
                          <span className="font-mono font-bold text-emerald-400 text-sm">{r.replayCode}</span>
                          <Chip size="sm" variant="soft" className="h-5 px-2 text-[10px]">
                            {r.mode === 2 ? '2v2 双打' : r.mode === 1 ? 'Match' : '1v1'} · {r.turnCount} 回合
                          </Chip>
                        </div>
                        <span className="text-[11px] text-muted">{new Date(r.endedAt).toLocaleDateString()}</span>
                      </div>

                      <div className="text-foreground font-medium leading-relaxed">
                        {(r.players || []).map((p: any, idx: number) => (
                          <span key={idx}>
                            {idx > 0 && <span className="text-muted mx-1.5">vs</span>}
                            <span className={p.isWinner ? 'text-emerald-400 font-bold' : 'text-foreground/85'}>
                              {p.playerName}
                              {p.isWinner ? ' (胜)' : ''}
                            </span>
                          </span>
                        ))}
                      </div>
                    </div>

                    <div className="flex items-center gap-2 pt-1">
                      <Button
                        size="sm"
                        variant="primary"
                        className="flex-1"
                        isPending={loadingReplayId === r.id}
                        onPress={() => openReplayDetail(r.id)}
                      >
                        {loadingReplayId === r.id ? '加载中...' : '打开 AI 复盘剧场'}
                      </Button>
                      <QuickCopyPill
                        text={r.replayCode}
                        label="复制口令"
                        onCopied={() => notify(`已复制回放口令：${r.replayCode}`)}
                      />
                      {r.hasYrp && (
                        <a
                          href={`/api/portal/replays/${r.id}.yrp`}
                          download
                          className="px-3 py-1.5 rounded-lg bg-surface-tertiary text-sky-400 font-medium border border-border"
                        >
                          .yrp
                        </a>
                      )}
                    </div>
                  </Surface>
                ))}
              </div>

              {/* 桌面端数据表格 */}
              <div className="hidden md:block overflow-x-auto">
                <table className="w-full text-xs text-left">
                  <thead className="text-muted border-b border-separator">
                    <tr>
                      <th className="py-2.5">回放口令</th>
                      <th>房间</th>
                      <th>模式</th>
                      <th>对阵选手</th>
                      <th>回合</th>
                      <th>结束时间</th>
                      <th className="text-right">复盘 & 录像</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-separator">
                    {filteredReplays.map((r) => (
                      <tr
                        key={r.id}
                        onClick={() => openReplayDetail(r.id)}
                        className={`cursor-pointer transition hover:bg-surface-secondary/60 ${
                          selectedReplayDetail?.duelId === r.id ? 'bg-surface-secondary' : ''
                        }`}
                      >
                        <td className="py-3" onClick={(e) => e.stopPropagation()}>
                          <QuickCopyPill
                            text={r.replayCode}
                            label={r.replayCode}
                            onCopied={() => notify(`已复制回放主机密码：${r.replayCode}`)}
                          />
                        </td>
                        <td className="font-semibold text-foreground">{r.roomName}</td>
                        <td>
                          <Chip size="sm" variant="soft" className="h-5 px-2 text-[11px]">
                            {r.mode === 2 ? '2v2 Tag' : r.mode === 1 ? 'Match' : 'Single'}
                          </Chip>
                        </td>
                        <td>
                          {(r.players || []).map((p: any, idx: number) => (
                            <span key={idx}>
                              {idx > 0 && <span className="text-muted mx-1">vs</span>}
                              <span className={p.isWinner ? 'text-emerald-400 font-semibold' : 'text-foreground/85'}>
                                {p.playerName}
                                {p.isWinner ? '(胜)' : ''}
                              </span>
                            </span>
                          ))}
                        </td>
                        <td className="font-mono">{r.turnCount}</td>
                        <td className="text-muted">{new Date(r.endedAt).toLocaleString()}</td>
                        <td className="text-right space-x-2" onClick={(e) => e.stopPropagation()}>
                          <Button
                            size="sm"
                            variant="secondary"
                            isPending={loadingReplayId === r.id}
                            onPress={() => openReplayDetail(r.id)}
                          >
                            {loadingReplayId === r.id ? '加载中...' : 'AI 复盘详情'}
                          </Button>
                          {r.hasYrp && (
                            <a href={`/api/portal/replays/${r.id}.yrp`} download className="text-sky-400 hover:underline">
                              下载 .yrp
                            </a>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </Card>
          </div>
        )}

        {tab === 'diy_workshop' && (
          <PortalDiyWorkshop diyPackages={diyPackages} portalUser={portalUser} notify={notify} />
        )}

        {tab === 'catalog' && (
          <div className="space-y-4 animate-fade-in">
            <Tabs selectedKey={catalogTool} onSelectionChange={key => setCatalogTool(String(key))}>
              <Tabs.ListContainer>
                <Tabs.List aria-label="卡组工具">
                  <Tabs.Tab id="cards">卡片检索<Tabs.Indicator /></Tabs.Tab>
                  <Tabs.Tab id="analysis">卡组分析<Tabs.Indicator /></Tabs.Tab>
                  <Tabs.Tab id="tournament">赛事与昵称<Tabs.Indicator /></Tabs.Tab>
                </Tabs.List>
              </Tabs.ListContainer>
              <Tabs.Panel id="analysis" className="pt-4">
                <DeckSixDimRadarSection chaosYdk={chaosDeck?.ydk} notify={notify} />
              </Tabs.Panel>
              <Tabs.Panel id="cards" className="pt-4">
                <div className="grid grid-cols-1 lg:grid-cols-3 gap-4">
                  <Card className="lg:col-span-2 rounded-xl p-4 sm:p-5 space-y-3.5">
                    <form onSubmit={runSearch} className="flex flex-col sm:flex-row sm:items-center gap-2.5">
                      <SearchField
                        aria-label="检索卡密或卡名"
                        variant="secondary"
                        value={cardQuery}
                        onChange={setCardQuery}
                        className="flex-1"
                      >
                        <SearchField.Group>
                          <SearchField.SearchIcon />
                          <SearchField.Input placeholder="输入卡密、卡名或效果关键字查卡..." className="text-xs" />
                          <SearchField.ClearButton />
                        </SearchField.Group>
                      </SearchField>

                      <div className="flex items-center justify-between sm:justify-end gap-3">
                        <Switch size="sm" isSelected={diyOnlySearch} onChange={setDiyOnlySearch}>
                          <Switch.Control>
                            <Switch.Thumb />
                          </Switch.Control>
                          <Switch.Content>
                            <Label className="text-xs">仅看 DIY 新卡</Label>
                          </Switch.Content>
                        </Switch>

                        <Button type="submit" variant="primary" isPending={searching}>
                          {searching ? <Spinner size="sm" color="current" /> : <Search size={16} />} 检索卡片
                        </Button>
                      </div>
                    </form>

                    <div className="card-results" aria-live="polite">
                      {cards?.map(c => {
                        const frame = resolveCardFrameTheme(c.type);
                        const link = (c.type & CARD_BITS.LINK) !== 0;
                        return (
                          <details key={c.id}>
                            <summary>
                              <span className={`card-swatch ${frame.dotColor}`} />
                              <strong>{c.name}</strong>
                              {c.isDiy && <span className="text-accent">DIY</span>}
                              <span>{frame.kindLabel}</span>
                            </summary>
                            <div className="flex flex-wrap gap-3 items-center">
                              <code>#{c.id}</code>
                              <SmallCopy text={String(c.id)} label="复制卡密" />
                              {(c.type & CARD_BITS.MONSTER) !== 0 && (
                                <strong>{link ? 'LINK-' : c.type & CARD_BITS.XYZ ? '阶级 ' : '等级 '}{c.level & 0xff}
                                  {' · ATK '}{formatStatDisplay(c.attack)}{!link && ' / DEF ' + formatStatDisplay(c.defense)}</strong>
                              )}
                            </div>
                            <p>{c.desc || '暂无效果说明'}</p>
                          </details>
                        );
                      })}
                      {!cards?.length && (
                        <div className="py-12 text-center text-sm text-muted">
                          {cards ? '没有匹配的卡片，试试其他关键词' : '按名称、卡密或效果查卡，展开结果可查看完整卡文'}
                        </div>
                      )}
                    </div>
                  </Card>

                  <Card className="rounded-xl p-4 sm:p-5 space-y-3 text-xs">
                    <Card.Header className="p-0 flex-row items-center justify-between">
                      <Card.Title className="font-bold text-sm">混沌随机组卡试抽</Card.Title>
                      <Button size="sm" variant="secondary" onPress={drawChaos}>
                        <Sparkles className="w-3.5 h-3.5 text-purple-400" />
                        试抽一套
                      </Button>
                    </Card.Header>
                    <Card.Content className="p-0">
                      {chaosDeck ? (
                        <Surface variant="secondary" className="space-y-2.5 p-3.5 rounded-lg border border-border">
                          <div className="flex justify-between items-center">
                            <span className="text-purple-400 font-semibold">
                              主卡组 {chaosDeck.mainCount} + 额外 {chaosDeck.extraCount}
                            </span>
                            <SmallCopy text={chaosDeck.ydk} label="复制 .ydk" onCopied={() => notify('已复制 .ydk 卡组内容')} />
                          </div>
                          <div className="text-[11px] text-muted leading-relaxed">
                            {chaosDeck.sampleMainCards.map((x: any) => x.name).join('、')}
                          </div>
                          <Button size="sm" variant="primary" onPress={() => setCatalogTool('analysis')}>前往卡组分析</Button>
                        </Surface>
                      ) : (
                        <Surface variant="secondary" className="text-muted py-10 px-4 text-center rounded-lg border border-border">
                          试抽一套混沌卡组，复制为 .ydk 或查看卡组分析。
                        </Surface>
                      )}
                    </Card.Content>
                  </Card>
                </div>

              </Tabs.Panel>
              <Tabs.Panel id="tournament" className="pt-4">
                <div className="grid grid-cols-1 lg:grid-cols-2 gap-4 text-xs">
                  <Card className="rounded-xl p-5">
                    <form onSubmit={submitVpass} className="space-y-3.5">
                      <div className="space-y-1">
                        <h3 className="text-sm font-bold text-emerald-400 flex items-center gap-1.5">
                          <ShieldCheck className="w-4 h-4" /> 游戏昵称防冒用保护 ($vpass)
                        </h3>
                        <p className="text-muted leading-relaxed">
                          绑定专属口令后，客户端输入 <code className="text-emerald-400 font-mono">昵称$口令</code> 即可受保护登录，防止他人冒名顶替。
                        </p>
                      </div>
                      <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                        <TextField fullWidth isRequired value={vpassName} onChange={setVpassName}>
                          <Label className="text-xs">游戏昵称</Label>
                          <Input variant="secondary" placeholder="如 Kaiba" />
                        </TextField>
                        <TextField fullWidth isRequired type="password" value={vpassCode} onChange={setVpassCode}>
                          <Label className="text-xs">保护口令 (4~32位)</Label>
                          <Input variant="secondary" placeholder="设置专属口令" />
                        </TextField>
                      </div>
                      <Button type="submit" variant="primary" fullWidth>
                        绑定 / 验证昵称口令
                      </Button>
                      {vpassResult && (
                        <Surface variant="secondary" className="p-3 rounded-lg border border-emerald-500/40 font-mono flex justify-between items-center gap-2">
                          <span className="truncate">客户端填：{vpassResult}</span>
                          <SmallCopy text={vpassResult} onCopied={() => notify('已复制登录格式')} />
                        </Surface>
                      )}
                    </form>
                  </Card>

                  <Card className="rounded-xl p-5">
                    <form onSubmit={submitTournamentDeck} className="space-y-3">
                      <h3 className="text-sm font-bold text-sky-400">赛事选手自助交牌 (.ydk)</h3>
                      <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                        <TextField fullWidth isRequired value={tTag} onChange={setTTag}>
                          <Label className="text-xs">赛事标识</Label>
                          <Input variant="secondary" placeholder="weekly" />
                        </TextField>
                        <TextField fullWidth isRequired value={tPlayer} onChange={setTPlayer}>
                          <Label className="text-xs">参赛游戏昵称</Label>
                          <Input variant="secondary" placeholder="输入参赛昵称" />
                        </TextField>
                      </div>
                      <CodeMirrorEditor
                        value={tYdk}
                        onChange={setTYdk}
                        language="ydk"
                        accent="emerald"
                        placeholder={'#created by ...\n#main\n89631143\n#extra\n!side'}
                        minHeight="135px"
                        maxHeight="220px"
                        compact
                      />
                      <Button type="submit" variant="secondary" fullWidth>
                        提交比赛卡组并获取校验码
                      </Button>
                      {tResultHash && (
                        <Surface variant="secondary" className="p-2.5 rounded-lg border border-sky-500/40 font-mono text-[11px] break-all">
                          SHA-256 凭证：{tResultHash}
                        </Surface>
                      )}
                    </form>
                  </Card>
                </div>
              </Tabs.Panel>
            </Tabs>
          </div>
        )}
      </React.Suspense>
    </PortalFrame>
  );
}
