import { createContext, useCallback, useContext, useEffect, useRef, useState } from 'react'
import { apiRequest } from './api/client'
import { branchError, listBranches } from './api/branches'
import './management.css'
import { InstallApp } from './Pwa'
import { Boxlane, Icon } from './Ui'

const ManagementContext = createContext(null)
export const useManagement = () => useContext(ManagementContext)

function Navigation({ path, managesEmployees }) {
  const links = [['/requests', 'Заявки'], ['/branches', 'Филиалы'], ['/dashboard', 'Рабочая панель']]
  if (managesEmployees) links.push(['/employees', 'Сотрудники'])
  return <nav className="section-links" aria-label="Разделы управления">{links.map(([url, name]) =>
    <a key={url} href={url} aria-current={path === url ? 'page' : undefined}
      title={url === '/employees' ? 'Управление сотрудниками' : undefined}>
      <Icon name={url.slice(1)} />{name}
    </a>)}<InstallApp /></nav>
}

export default function ManagementLayout({ path, children }) {
  const drawer = useRef(null)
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
    if (user && path === '/employees' && !managesEmployees) window.location.replace('/requests')
  }, [path, user, managesEmployees])
  if (sessionError) return <main className="panel session-state"><p role="alert" className="login-error">{branchError(sessionError)}</p><button className="secondary" onClick={() => location.reload()}>Повторить</button></main>
  if (!user || (path === '/employees' && !managesEmployees)) return <p className="session-state" role="status">Загрузка…</p>
  const nav = <Navigation path={path} managesEmployees={managesEmployees} />
  return <ManagementContext.Provider value={{ owner, branches, branchId, setBranchId, error, refreshBranches }}>
    <div className="management">
      <a className="skip-link" href="#workspace">К содержимому</a>
      <aside className="sidebar"><Boxlane />{nav}</aside>
      <div className="management-content">
        <div className="mobile-bar">
          <Boxlane />
          <button className="secondary" aria-haspopup="dialog" onClick={() => drawer.current.showModal()}>
            <Icon name="menu" />Меню
          </button>
        </div>
        <div id="workspace" tabIndex={-1}>{children}</div>
      </div>
      <dialog className="menu-drawer" ref={drawer} aria-label="Меню">
        <div className="drawer-heading"><Boxlane />
          <button className="quiet" aria-label="Закрыть меню" onClick={() => drawer.current.close()}><Icon name="close" /></button>
        </div>
        {nav}
      </dialog>
    </div></ManagementContext.Provider>
}
