import { useEffect, useState } from 'react'
import { branchError, getBranch } from './api/branches'
import { useManagement } from './ManagementLayout'
import ServiceBays from './ServiceBays'
import BranchDialog from './BranchDialog'
import { Icon } from './Ui'

export default function BranchProfile({ branchId }) {
  const { owner, refreshBranches } = useManagement()
  const [branch, setBranch] = useState(null)
  const [error, setError] = useState(null)
  const [revision, setRevision] = useState(0)
  const [editing, setEditing] = useState(false)
  const [notice, setNotice] = useState('')

  useEffect(() => {
    let current = true
    setBranch(null)
    setError(null)
    getBranch(branchId).then(result => { if (current) setBranch(result) })
      .catch(failure => { if (current) setError(failure) })
    return () => { current = false }
  }, [branchId, revision])

  return <main className="workspace branch-profile">
    <a className="back-link" href="/staff/branches"><Icon name="back" />Все филиалы</a>
    <header className="page-header">
      <div className="branch-title">
        <h1>{branch?.name || 'Профиль филиала'}</h1>
        {branch && !error && <span className={branch.isActive ? 'badge active' : 'badge'}>{branch.isActive ? 'Активен' : 'Неактивен'}</span>}
      </div>
      {owner && branch && !error && <button className="secondary" aria-haspopup="dialog"
        onClick={() => { setNotice(''); setEditing(true) }}><Icon name="edit" size={15} />Изменить филиал</button>}
    </header>
    {notice && <p role="status" className="notice">{notice}</p>}
    {error ? <section className="directory"><p className="login-error" role="alert">{branchError(error)}</p>
      {error.status !== 403 && error.status !== 404 && <button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button>}
    </section> : branch ? <>
      <div className="branch-details">
        <p><Icon name="location" /><span className="sr-only">Адрес </span>{branch.address}</p>
        <p><Icon name="phone" /><span className="sr-only">Телефон </span>{branch.phone || 'Телефон не указан'}</p>
      </div>
      <ServiceBays branchId={branchId} bays={branch.serviceBays} onSaved={message => {
        setNotice(message)
        setRevision(n => n + 1)
      }} />
    </> : <p role="status">Загрузка филиала…</p>}
    {editing && <BranchDialog mode="edit" branch={branch} onClose={() => setEditing(false)} onSaved={message => {
      refreshBranches()
      setEditing(false)
      setNotice(message)
      setRevision(n => n + 1)
    }} />}
  </main>
}
