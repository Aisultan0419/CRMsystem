import { useLayoutEffect, useRef, useState } from 'react'
import {
  ArrowLeft, ArrowRight, ArrowUpRight, Ban, Building2, CalendarClock, CalendarDays,
  CarFront, Check, CheckCheck, ChevronLeft, ChevronRight, CircleDashed, CircleDot, CircleX,
  ClipboardList, Copy, Download, Eye, EyeOff, History, Inbox,
  LayoutDashboard, ListFilter, LockKeyhole, Mail, MapPin, Menu, MessageCircle, MonitorCheck,
  PanelLeftClose, PanelLeftOpen, Pencil, Phone, Plus, RefreshCw, Search, Trash2, Upload,
  LogOut, UserRound, UserRoundCheck, UserRoundCog, UsersRound, Warehouse, Wrench, X,
} from 'lucide-react'

export function Boxlane({ compact = false }) {
  return <span className="boxlane">
    <img src="/boxlane-192.png" alt={compact ? 'Boxlane' : ''} width="32" height="32" />
    {!compact && 'Boxlane'}
  </span>
}

const icons = {
  logout: LogOut,
  profile: UserRound,
  requests: Inbox, dashboard: LayoutDashboard, employees: UsersRound, branches: Building2,
  menu: Menu, close: X, refresh: RefreshCw, history: History, back: ArrowLeft, next: ChevronRight,
  previous: ChevronLeft, add: Plus, search: Search, collapse: PanelLeftClose, expand: PanelLeftOpen,
  forward: ArrowRight, open: ArrowUpRight, edit: Pencil, remove: Trash2, download: Download,
  filter: ListFilter, location: MapPin, phone: Phone, car: CarFront, person: UserRound,
  assignment: UserRoundCog, activate: UserRoundCheck, deactivate: Ban,
  bay: Warehouse, calendar: CalendarDays, notes: ClipboardList, copy: Copy, upload: Upload,
  mail: Mail, password: LockKeyhole, show: Eye, hide: EyeOff, check: Check,
  new: CircleDot, reviewing: CircleDashed, work: Wrench, remote: MonitorCheck,
  rejected: CircleX, closed: CheckCheck, awaiting: MessageCircle, planned: CalendarClock,
}

export function Icon({ name, size = 17 }) {
  const Glyph = icons[name]
  return <Glyph className="icon" size={size} strokeWidth={1.75} aria-hidden="true" />
}

export function Avatar({ name, src }) {
  const [failedUrl, setFailedUrl] = useState(null)
  const initials = name.trim().split(/\s+/).slice(0, 2).map(word => word[0]).join('').toUpperCase()
  const tone = ['slate', 'sand', 'sea', 'blue', 'clay'][name.charCodeAt(0) % 5]
  return <span className={'avatar ' + tone} aria-hidden="true">
    {src && src !== failedUrl ? <img src={src} alt="" onError={() => setFailedUrl(src)} /> : initials}
  </span>
}

export function RefreshButton(props) {
  return <button type="button" className="secondary refresh" {...props}><Icon name="refresh" />Обновить</button>
}

export function SearchField({ label, ...props }) {
  return <label className="search-field">
    <span className="sr-only">{label}</span><Icon name="search" />
    <input type="search" placeholder={label} {...props} />
  </label>
}

export function FilterPicker({ label, icon = 'filter', children, ...props }) {
  return <label className="filter-picker">
    <span className="sr-only">{label}</span><Icon name={icon} />
    <select {...props}>{children}</select>
  </label>
}

export function FilterTabs({ label, options, selected, onSelect }) {
  return <div className="filter-tabs" role="group" aria-label={label}>
    {options.map(([value, title]) =>
      <button key={value} type="button" className="quiet" aria-pressed={value === selected}
        onClick={() => { if (selected !== value) onSelect(value) }}>{title}</button>)}
  </div>
}

export function ListState({ loading, children }) {
  return <div className="list-state" role="status">
    {loading ? <span className="spinner" aria-hidden="true" /> : <Icon name="search" size={22} />}
    <p>{children}</p>
  </div>
}

export function Modal({ busy, onDismiss, children, ...props }) {
  const dialog = useRef(null)
  useLayoutEffect(() => {
    const element = dialog.current
    element.showModal()
    // Close before React removes the dialog so the browser restores keyboard focus.
    return () => element.close()
  }, [])

  return <dialog ref={dialog} {...props} onCancel={event => {
    event.preventDefault()
    if (!busy) onDismiss()
  }}>
    {children}
    <button className="quiet icon-button modal-close" type="button" aria-label="Закрыть"
      disabled={busy} onClick={onDismiss}><Icon name="close" size={19} /></button>
  </dialog>
}

export function Pagination({ data, label, onPage }) {
  return <footer className="pagination">
    <span>{label} <strong>{data?.totalCount ?? '…'}</strong></span>
    <nav aria-label="Страницы списка">
      <button className="secondary icon-button" aria-label="Назад" title="Назад"
        disabled={!data || data.page <= 1} onClick={() => onPage(data.page - 1)}><Icon name="previous" /></button>
      <span aria-live="polite">{data ? <><strong>{data.page}</strong> из {Math.max(1, data.totalPages)}</> : '…'}</span>
      <button className="secondary icon-button" aria-label="Далее" title="Далее"
        disabled={!data || data.page >= data.totalPages} onClick={() => onPage(data.page + 1)}><Icon name="next" /></button>
    </nav>
  </footer>
}
