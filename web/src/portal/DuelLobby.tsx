import { useState, type ReactNode } from 'react';
import { Button, SearchField } from '@heroui/react';
import {
  Activity, BookOpen, Check, Clapperboard, ChevronRight, CircleAlert, Copy, GalleryVerticalEnd, Globe2,
  Layers3, PackageOpen, Plus, Radio, RefreshCw, Signal, Swords, UsersRound, WifiOff
} from 'lucide-react';
import type { PanelKey } from './DuelPortal';

export const roomFilters = [
  ['all', '全部'], ['lobby', '等待加入'], ['duel', '决斗中'], ['tag', '双打'], ['random', '随机盲盒']
] as const;
export type RoomFilter = typeof roomFilters[number][0];
export type LobbyStatus = 'loading' | 'ready' | 'offline';

const quickModes = [
  ['std_1v1', '标准决斗', '1V1 SINGLE', 'single'],
  ['match_bo3', '竞技比赛', 'BO3 MATCH', 'match'],
  ['tag_2v2', '双打决斗', '2V2 TAG', 'tag'],
  ['rd_box', '随机盲盒', 'RANDOM DECK', 'random']
] as const;

interface LobbyProps {
  overview: {
    clientCount?: number; presetDeckCount?: number; enabledDiyPackageCount?: number;
    maintenanceMode?: boolean; maintenanceReason?: string; catalogVersion?: number;
  } | null;
  server: string;
  status: LobbyStatus;
  connected: boolean;
  busy: boolean;
  count: number;
  shown: number;
  filter: RoomFilter;
  keyword: string;
  onFilter: (filter: RoomFilter) => void;
  onKeyword: (keyword: string) => void;
  onPanel: (key: PanelKey) => void;
  onCreate: (preset: string) => void;
  onRefresh: () => void;
  onCopyError: () => void;
  replays: { id: number; roomName: string; replayCode: string }[];
  onReplay: (id: number) => void;
  children: ReactNode;
}

function ServerAddress({ server, onCopyError }: Pick<LobbyProps, 'server' | 'onCopyError'>) {
  const [copied, setCopied] = useState(false);
  const copy = async () => {
    try {
      await navigator.clipboard.writeText(server);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1700);
    } catch { onCopyError(); }
  };
  return (
    <div className="duel-address">
      <code>{server}</code>
      <Button isIconOnly variant="ghost" onPress={copy} aria-label={copied ? '已复制联机地址' : '复制联机地址'}>
        {copied ? <Check size={18} /> : <Copy size={17} />}
      </Button>
    </div>
  );
}

export function DuelLobby({
  overview, server, status, connected, busy, count, shown, filter, keyword,
  onFilter, onKeyword, onPanel, onCreate, onRefresh, onCopyError, replays, onReplay, children
}: LobbyProps) {
  const hasFilters = filter !== 'all' || !!keyword.trim();
  const unavailable = status === 'offline';
  const reset = () => { onFilter('all'); onKeyword(''); };
  const create = () => onCreate('std_1v1');
  return (
    <div className="duel-lobby">
      <section className="duel-hero" aria-labelledby="duel-title">
        <img src="/duel/sky.webp" alt="" fetchPriority="high" width="2172" height="724" />
        <div className="duel-hero-copy">
          <div className="duel-kicker"><i /> DUEL LOBBY</div>
          <h1 id="duel-title">决斗大厅<span aria-hidden="true" /></h1>
          <div className="duel-stats">
            <span><UsersRound />在线玩家 <b>{overview?.clientCount ?? '—'}</b></span>
            <span><Layers3 />活动房间 <b>{status === 'ready' || count ? count : '—'}</b></span>
          </div>
          <div className="duel-actions">
            <Button variant="primary" className="duel-start" onPress={create}><Plus strokeWidth={3} />创建房间</Button>
            <Button variant="secondary" className="duel-guide" onPress={() => onPanel('guides')}><BookOpen />联机指南</Button>
          </div>
        </div>
      </section>
      {overview?.maintenanceMode && (
        <div className="duel-notice" role="status"><CircleAlert size={18} />服务器维护中　{overview.maintenanceReason}</div>
      )}
      <section className="duel-modes" aria-label="按模式快速建房">
        {quickModes.map(([id, title, en, kind]) => (
          <button type="button" className={'duel-mode mode-' + kind} key={id}
            onClick={() => onCreate(id)} aria-label={title + ' · 创建房间'}>
            <span className="mode-art" aria-hidden="true" />
            <span className="mode-text">{title}<small>{en}</small></span>
            <ChevronRight className="mode-forward" strokeWidth={3} />
          </button>
        ))}
      </section>
      <div className="duel-columns">
        <section className="duel-board duel-panel" aria-label="房间列表">
          <div className="duel-toolbar">
            <h2><Swords />房间列表 <small>{hasFilters ? shown + ' / ' : ''}{count}</small></h2>
            <div className="duel-search">
              <SearchField aria-label="搜索房间名或玩家" variant="secondary" value={keyword} onChange={onKeyword}>
                <SearchField.Group>
                  <SearchField.SearchIcon />
                  <SearchField.Input placeholder="搜索房间或玩家" />
                  <SearchField.ClearButton />
                </SearchField.Group>
              </SearchField>
              <Button isIconOnly variant="secondary" aria-label="刷新房间列表"
                isDisabled={busy} onPress={onRefresh}>
                <RefreshCw size={17} className={busy ? 'motion-safe:animate-spin' : ''} />
              </Button>
            </div>
          </div>
          <div className="duel-filters" role="group" aria-label="筛选房间">
            {roomFilters.map(([id, label]) => (
              <button type="button" key={id} aria-pressed={filter === id} onClick={() => onFilter(id)}>{label}</button>
            ))}
          </div>
          {unavailable && count > 0 && <div role="status" className="duel-notice"><WifiOff size={16} />连接中断，暂时显示上次的房间列表。</div>}
          {shown > 0 ? children : (
            <div className="duel-empty" role="status">
              {unavailable && !count ? <WifiOff size={34} /> : <div className="empty-stack" aria-hidden="true"><i /><i /><i>✦</i></div>}
              {status === 'loading' ? <b>正在同步房间…</b> : unavailable && !count ? (
                <><b>暂时无法连接大厅</b><button type="button" onClick={onRefresh}>重新连接</button></>
              ) : hasFilters ? (
                <><b>没有找到匹配的房间</b><button type="button" onClick={reset}>清空筛选</button></>
              ) : (
                <><b>暂无活动房间</b><span>选择上方玩法，或 <button type="button" onClick={create}>创建房间</button> 邀请好友决斗</span></>
              )}
            </div>
          )}
        </section>
        <aside className="duel-aside" aria-label="联机信息">
          <section className="duel-server">
            <div className="server-top">
              <h2><Globe2 />联机地址</h2>
              <span className={connected && !unavailable && !overview?.maintenanceMode ? 'is-live' : ''}>
                <Signal size={14} />{overview?.maintenanceMode ? '维护中' : unavailable ? '连接中断' : connected ? '已连接' : '连接中'}
              </span>
            </div>
            <ServerAddress server={server} onCopyError={onCopyError} />
            <button type="button" onClick={() => onPanel('guides')}>MDPro3 / YGOPro 联机指南 <ChevronRight size={15} /></button>
          </section>
          <section className="duel-panel duel-links">
            <h2><Activity />大厅速览</h2>
            <a href="#catalog"><GalleryVerticalEnd />预组卡组 <strong>{overview?.presetDeckCount ?? '—'} 套</strong><ChevronRight /></a>
            <a href="#diy_workshop"><PackageOpen />DIY 扩展包 <strong>{overview?.enabledDiyPackageCount ?? '—'} 个</strong><ChevronRight /></a>
            <button type="button" onClick={() => onPanel('events')}><Radio />大厅动态 <strong>{connected ? '实时' : '历史'}</strong><ChevronRight /></button>
          </section>
          {replays.length > 0 && (
            <section className="duel-panel duel-links">
              <h2><Clapperboard />最新战报</h2>
              {replays.slice(0, 3).map(replay => (
                <button key={replay.id} type="button" onClick={() => onReplay(replay.id)}>
                  <span className="duel-replay">{replay.roomName}</span>
                  <strong>{replay.replayCode}</strong><ChevronRight />
                </button>
              ))}
            </section>
          )}
        </aside>
      </div>
    </div>
  );
}
