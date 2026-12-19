import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react'
import { apiRequest } from './api/client'
import { branchError, listBranches } from './api/branches'
import './management.css'
import { InstallApp } from './Pwa'
import { Boxlane, Icon } from './Ui'
import { roles } from './api/employees'

const ManagementContext = createContext(null)
export const useManagement = () => useContext(ManagementContext)

const sections = [
  ['Рабочее место', [['requests', 'Заявки'], ['dashboard', 'Рабочая панель']]],
  ['Управление', [['branches', 'Филиалы'], ['employees', 'Сотрудники']]],
  ['Аккаунт', [['profile', 'Мой профиль']]],
]

function Navigation({ path, role, managesEmployees }) {
  const roleName = role === 'Owner' ? 'Владелец' : roles[role] || 'Сотрудник'
  return <>
    <nav className="section-links" aria-label="Разделы управления">
      {sections.map(([heading, links]) =>
        <div key={heading}>
          <p>{heading}</p>
          {links.map(([id, name]) => id === 'employees' && !managesEmployees ? null :
            <a key={id} href={'/staff/' + id} aria-current={path === '/' + id ? 'page' : undefined}
              aria-label={name} title={name}>
              <Icon name={id} size={19} /><span>{name}</span>
            </a>)}
        </div>)}
    </nav>
    <InstallApp />
    <a className="account-link" href="/staff/login" aria-label={roleName + ' · На страницу входа'}
      title={roleName + ' · На страницу входа'}>
      <span className="account-icon"><Icon name="person" size={18} /></span>
      <span><strong>{roleName}</strong><small>На страницу входа</small></span>
      <Icon name="open" size={15} />
    </a>
  </>
}

function WorkspaceShell({ path, role, managesEmployees, children }) {
  const drawer = useRef(null)
  const [open, setOpen] = useState(false)
  const [compact, setCompact] = useState(() => {
    try { return localStorage.getItem('boxlane:compact') === 'true' } catch { return false }
  })

  function toggleSidebar() {
    setCompact(value => !value)
    try { localStorage.setItem('boxlane:compact', String(!compact)) } catch { /* Local state still works. */ }
  }

  const nav = <Navigation path={path} role={role} managesEmployees={managesEmployees} />
  const toggleLabel = compact ? 'Развернуть меню' : 'Свернуть меню'
  return <div className={compact ? 'management compact' : 'management'}>
    <a className="skip-link" href="#workspace">К содержимому</a>
    <aside className="sidebar">
      <div className="sidebar-heading">
        <Boxlane compact={compact} />
        <button type="button" className="quiet icon-button" aria-label={toggleLabel} title={toggleLabel}
          aria-expanded={!compact} onClick={toggleSidebar}>
          <Icon name={compact ? 'expand' : 'collapse'} size={18} />
        </button>
      </div>
      {nav}
    </aside>
    <div className="management-content">
      <div className="mobile-bar">
        <Boxlane />
        <button className="quiet" aria-haspopup="dialog" aria-expanded={open}
          onClick={() => { drawer.current.showModal(); setOpen(true) }}>
          <Icon name="menu" size={20} />Меню
        </button>
      </div>
      <div id="workspace" tabIndex={-1}>{children}</div>
    </div>
    <dialog className="menu-drawer" ref={drawer} aria-label="Меню" onClose={() => setOpen(false)}>
      <div className="sidebar-heading"><Boxlane />
        <button className="quiet icon-button" aria-label="Закрыть меню" onClick={() => drawer.current.close()}>
          <Icon name="close" size={21} />
        </button>
      </div>
      {nav}
    </dialog>
  </div>
}

export default function ManagementLayout({ path, children }) {
  const [user, setUser] = useState(null)
  const [sessionError, setSessionError] = useState(null)
  const [branches, setBranches] = useState(null)
  const [error, setError] = useState(null)
  const [revision, setRevision] = useState(0)
  const refreshBranches = useCallback(() => setRevision(n => n + 1), [])
  const [branchId, setBranchId] = useState('')
  const storageKey = user && `work-branch:${user.companyId}:${user.userId}`
  const owner = user?.role === 'Owner'
  const managesEmployees = owner || user?.role === 'Manager'
  useEffect(() => {
    let current = true
    apiRequest('/api/auth/me').then(result => { if (current) setUser(result) })
      .catch(e => { if (current) setSessionError(e) })
    return () => { current = false }
  }, [])
  useEffect(() => {
    if (!storageKey) return
    let current = true
    setError(null)
    listBranches().then(items => {
      if (!current) return
      let saved
      try { saved = localStorage.getItem(storageKey) } catch { /* Storage may be unavailable. */ }
      setBranches(items)
      setBranchId(previous => items.length === 1 ? items[0].id :
        items.find(b => b.id === previous || b.id === saved)?.id || '')
    }).catch(e => { if (current) setError(e) })
    return () => { current = false }
  }, [storageKey, revision])
  useEffect(() => {
    if (!storageKey || !branches) return
    try {
      if (branchId) localStorage.setItem(storageKey, branchId)
      else localStorage.removeItem(storageKey)
    } catch { /* Keep the choice for this visit. */ }
  }, [branches, branchId, storageKey])
  useEffect(() => {
    if (user && path === '/employees' && !managesEmployees) window.location.replace('/staff/requests')
  }, [path, user, managesEmployees])
  if (sessionError) return <main className="panel session-state"><p role="alert" className="login-error">{branchError(sessionError)}</p><button className="secondary" onClick={() => location.reload()}>Повторить</button></main>
  if (!user || (path === '/employees' && !managesEmployees)) return <p className="session-state" role="status">Загрузка…</p>
  return <ManagementContext.Provider value={{ owner, role: user.role, companyId: user.companyId, branches, branchId, setBranchId, error, refreshBranches }}>
    <WorkspaceShell path={path} role={user.role} managesEmployees={managesEmployees}>{children}</WorkspaceShell>
  </ManagementContext.Provider>
}
