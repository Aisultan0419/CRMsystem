import { useEffect, useState } from 'react'
import { branchError, listBranches } from './api/branches'
import BranchDialog from './BranchDialog'

export default function Branches() {
  const [items, setItems] = useState(null)
  const [error, setError] = useState(null)
  const [revision, setRevision] = useState(0)
  const [dialog, setDialog] = useState(null)
  const [notice, setNotice] = useState('')
  useEffect(() => {
    let current = true
    setItems(null)
    setError(null)
    listBranches().then(list => { if (current) setItems(list) })
      .catch(failure => { if (current) setError(failure) })
    return () => { current = false }
  }, [revision])

  function open(mode, branch) {
    setNotice('')
    setDialog({ mode, branch })
  }

  return <main className="employees">
    <header><h1>Филиалы</h1>{items && <button onClick={() => open('create')}>Добавить филиал</button>}</header>
    {notice && <p role="status" className="notice">{notice}</p>}
    {error ? <section className="directory"><p className="login-error" role="alert">{branchError(error)}</p>
      {error.status !== 403 && <button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button>}
    </section> : !items ? <p role="status">Загрузка филиалов…</p>
      : !items.length ? <p className="directory">Филиалов пока нет.</p>
      : <section className="branch-list" aria-label="Филиалы">{items.map(branch =>
        <article className="directory" key={branch.id}>
          <h2>{branch.name}</h2><p>{branch.address}</p><p>{branch.phone || 'Телефон не указан'}</p>
          <small>{branch.isActive ? 'Активен' : 'Неактивен'}</small>
          <div className="actions">
            <button className="secondary" onClick={() => open('view', branch)}>Открыть</button>
            <button className="secondary" onClick={() => open('edit', branch)}>Изменить</button>
            <button className="secondary" onClick={() => open('delete', branch)}>Удалить</button>
          </div>
        </article>)}</section>}
    {dialog && <BranchDialog {...dialog} onClose={() => setDialog(null)} onSaved={message => {
      setDialog(null)
      setNotice(message)
      setRevision(n => n + 1)
    }} />}
  </main>
}
