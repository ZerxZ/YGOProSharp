import { useEffect, useState, type ReactNode } from 'react';
import { Button, Modal, Tooltip } from '@heroui/react';
import {
  BookOpen, ChevronRight, Clapperboard, GalleryVerticalEnd, House, KeyRound, LogOut,
  Moon, Paintbrush, Plus, Radio, Shield, Sun, UserRound, type LucideIcon
} from 'lucide-react';
import { useUiColorMode, type ConsoleLogEntry } from '../components/WorkspaceShell';
import type { PortalUser } from './portalTypes';

const pages = [
  { key: 'lobby', title: '决斗大厅', short: '大厅', en: 'Duel Lobby', icon: House },
  { key: 'catalog', title: '卡组中心', short: '卡组', en: 'Deck Center', icon: GalleryVerticalEnd },
  { key: 'diy_workshop', title: '制卡工坊', short: '工坊', en: 'Card Studio', icon: Paintbrush },
  { key: 'replays', title: '对局回放', short: '回放', en: 'Replays', icon: Clapperboard },
  { key: 'ai_tokens', title: 'AI 令牌', short: '令牌', en: 'AI Tokens', icon: KeyRound }
] as const;

export type PanelKey = 'room' | 'create' | 'guides' | 'events';
export type AuthMode = 'login' | 'register' | 'password';

function currentPage() {
  return pages.find(page => page.key === window.location.hash.slice(1)) ?? pages[0];
}

// 使用锚点，让浏览器前进、后退和刷新都能保留当前功能区。
export function usePortalPage() {
  const [page, setPage] = useState(currentPage);
  useEffect(() => {
    const sync = () => {
      setPage(currentPage());
      window.scrollTo({ top: 0, behavior: 'instant' });
    };
    window.addEventListener('hashchange', sync);
    return () => window.removeEventListener('hashchange', sync);
  }, []);
  useEffect(() => { document.title = 'YGOProSharp · ' + page.title; }, [page]);
  return page;
}

interface PortalFrameProps {
  page: typeof pages[number];
  user: PortalUser | null;
  onAuth: (mode: AuthMode) => void;
  onLogout: () => void;
  onAdmin?: () => void;
  onPanel: (key: PanelKey) => void;
  children: ReactNode;
}

export function PortalFrame({ page, user, onAuth, onLogout, onAdmin, onPanel, children }: PortalFrameProps) {
  const [mode, toggleMode] = useUiColorMode();
  const modeTitle = mode === 'dark' ? '切换到日间模式' : '切换到夜间模式';
  return (
    <div className="portal-theme duel-portal">
      <header className="duel-header">
        <div className="duel-width duel-bar">
          <a className="duel-brand" href="#lobby" aria-label="YGOProSharp 大厅">
            <img src="/duel/mark.svg" alt="" width="44" height="42" />
            <span>YGOPro<b>Sharp</b></span>
          </a>
          <nav className="duel-nav" aria-label="玩家导航">
            {pages.map(({ key, title, short, icon: Icon }) => (
              <a key={key} href={'#' + key} aria-current={page.key === key ? 'page' : undefined}>
                <Icon size={18} strokeWidth={2.2} />
                <span>{title}</span><small>{short}</small>
              </a>
            ))}
          </nav>
          <div className="duel-tools">
            <Tooltip delay={250}>
              <Button isIconOnly variant="ghost" aria-label={modeTitle} onPress={toggleMode}>
                {mode === 'dark' ? <Sun size={19} /> : <Moon size={19} />}
              </Button>
              <Tooltip.Content>{modeTitle}</Tooltip.Content>
            </Tooltip>
            {onAdmin && (
              <Tooltip delay={250}>
                <Button isIconOnly variant="ghost" aria-label="管理控制台" onPress={onAdmin}>
                  <Shield size={19} />
                </Button>
                <Tooltip.Content>管理控制台</Tooltip.Content>
              </Tooltip>
            )}
            <span className="duel-divider" />
            <Button className="duel-account" variant="primary" onPress={() => onAuth(user ? 'password' : 'login')}
              aria-label={user ? '账号设置 ' + user.displayName : '登录 / 注册'}>
              <UserRound size={17} /><span>{user?.displayName || '登录 / 注册'}</span>
            </Button>
            {user && <Button isIconOnly variant="ghost" aria-label="退出登录" onPress={onLogout}><LogOut size={17} /></Button>}
          </div>
        </div>
      </header>
      <main className="duel-width duel-main">
        {page.key !== 'lobby' && (
          <div className="duel-page-title">
            <h1><page.icon size={25} />{page.title}<small>{page.en}</small></h1>
            <Button variant="primary" onPress={() => onPanel('create')}><Plus size={17} />创建房间</Button>
          </div>
        )}
        {children}
      </main>
      {page.key !== 'lobby' && (
        <footer className="duel-width duel-footer">
          <span>YGOProSharp</span>
          <button type="button" onClick={() => onPanel('guides')}><BookOpen size={15} />联机指南</button>
          <button type="button" onClick={() => onPanel('events')}><Radio size={15} />大厅动态</button>
        </footer>
      )}
    </div>
  );
}

export function PortalPanel({ title, icon: Icon, wide, onClose, children }: {
  title: string; icon: LucideIcon; wide?: boolean; onClose: () => void; children: ReactNode;
}) {
  return (
    <Modal.Backdrop isOpen onOpenChange={open => { if (!open) onClose(); }} className="portal-theme">
      <Modal.Container placement="auto" scroll="inside" size="lg">
        <Modal.Dialog className={wide ? 'duel-dialog sm:max-w-4xl' : 'duel-dialog sm:max-w-xl'}>
          <Modal.CloseTrigger aria-label="关闭面板" />
          <Modal.Header>
            <Modal.Heading className="flex items-center gap-2 text-lg font-bold">
              <Icon size={21} className="text-accent" />{title}
            </Modal.Heading>
          </Modal.Header>
          <Modal.Body>{children}</Modal.Body>
        </Modal.Dialog>
      </Modal.Container>
    </Modal.Backdrop>
  );
}

export function LobbyEvents({ logs }: { logs: ConsoleLogEntry[] }) {
  return (
    <ol className="divide-y divide-separator text-sm">
      {logs.length === 0 && <li className="text-muted py-6 text-center">暂无大厅动态</li>}
      {logs.map(log => (
        <li key={log.id} className="flex items-baseline gap-2 py-3">
          <time className="font-mono text-xs text-muted">{log.time}</time>
          <ChevronRight className="text-accent shrink-0" size={13} />
          <div className="break-all"><span className="mr-2 text-muted text-xs">{log.source}</span>{log.message}</div>
        </li>
      ))}
    </ol>
  );
}
