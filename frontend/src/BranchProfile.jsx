import { useEffect, useState } from 'react'
import { branchError, getBranch } from './api/branches'
import { useManagement } from './ManagementLayout'
import ServiceBays from './ServiceBays'
import BranchDialog from './BranchDialog'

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

  return <main className="employees branch-profile">
    <a href="/branches">← Все филиалы</a>
    <header><h1>{branch?.name || 'Профиль филиала'}</h1></header>
    {notice && <p role="status" className="notice">{notice}</p>}
    {error ? <section className="directory"><p className="login-error" role="alert">{branchError(error)}</p>
      {error.status !== 403 && error.status !== 404 && <button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button>}
    </section> : branch ? <><section className="directory">
      <dl className="branch-details">
        <dt>Адрес</dt><dd>{branch.address}</dd>
        <dt>Телефон</dt><dd>{branch.phone || 'Не указан'}</dd>
        <dt>Статус</dt><dd>{branch.isActive ? 'Активен' : 'Неактивен'}</dd>
      </dl>
      {owner && <button onClick={() => { setNotice(''); setEditing(true) }}>Изменить филиал</button>}
    </section><ServiceBays branchId={branchId} bays={branch.serviceBays} onSaved={message => {
      setNotice(message)
      setRevision(n => n + 1)
    }} /></> : <p role="status">Загрузка филиала…</p>}
    {editing && <BranchDialog mode="edit" branch={branch} onClose={() => setEditing(false)} onSaved={message => {
      refreshBranches()
      setEditing(false)
      setNotice(message)
      setRevision(n => n + 1)
    }} />}
  </main>
}
