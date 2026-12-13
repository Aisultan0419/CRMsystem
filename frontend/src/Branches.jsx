import { useManagement } from './ManagementLayout'
import { useState } from 'react'
import { branchError } from './api/branches'
import BranchDialog from './BranchDialog'

export default function Branches() {
  const { branches: items, owner, error, refreshBranches } = useManagement()
  const [dialog, setDialog] = useState(null)
  const [notice, setNotice] = useState('')


  function open(mode, branch) {
    setNotice('')
    setDialog({ mode, branch })
  }

  return <main className="employees">
    <header><h1>Филиалы</h1>{owner && items && <button onClick={() => open('create')}>Добавить филиал</button>}</header>
    {notice && <p role="status" className="notice">{notice}</p>}
    {error ? <section className="directory"><p className="login-error" role="alert">{branchError(error)}</p>
      {error.status !== 403 && <button className="secondary" onClick={() => refreshBranches()}>Повторить</button>}
    </section> : !items ? <p role="status">Загрузка филиалов…</p>
      : !items.length ? <p className="directory">Филиалов пока нет.</p>
      : <section className="branch-list" aria-label="Филиалы">{items.map(branch =>
        <article className="directory" key={branch.id}>
          <h2><a href={`/branches/${branch.id}`}>{branch.name}</a></h2><p>{branch.address}</p><p>{branch.phone || 'Телефон не указан'}</p>
          <small>{branch.isActive ? 'Активен' : 'Неактивен'}</small>
          {owner && <div className="actions">
            <button className="secondary" onClick={() => open('edit', branch)}>Изменить</button>
            <button className="secondary" onClick={() => open('delete', branch)}>Удалить</button>
          </div>}
        </article>)}</section>}
    {dialog && <BranchDialog {...dialog} onClose={() => setDialog(null)} onSaved={message => {
      setDialog(null)
      setNotice(message)
      refreshBranches()
    }} />}
  </main>
}
