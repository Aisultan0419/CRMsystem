import { useManagement } from './ManagementLayout'
import { useState } from 'react'
import { branchError } from './api/branches'
import BranchDialog from './BranchDialog'
import { Icon } from './Ui'

export default function Branches() {
  const { branches: items, owner, error, refreshBranches } = useManagement()
  const [dialog, setDialog] = useState(null)
  const [notice, setNotice] = useState('')

  function open(mode, branch) {
    setNotice('')
    setDialog({ mode, branch })
  }

  return <main className="workspace branches">
    <header className="page-header"><h1>Филиалы {items && <span className="count">{items.length}</span>}</h1>{owner && items && <button aria-haspopup="dialog" onClick={() => open('create')}><Icon name="add" />Добавить филиал</button>}</header>
    {notice && <p role="status" className="notice">{notice}</p>}
    {error ? <section className="directory"><p className="login-error" role="alert">{branchError(error)}</p>
      {error.status !== 403 && <button className="secondary" onClick={() => refreshBranches()}>Повторить</button>}
    </section> : !items ? <p role="status">Загрузка филиалов…</p>
      : !items.length ? <p className="directory">Филиалов пока нет.</p>
      : <section className="branch-list" aria-label="Филиалы">
        <div className="branch-line column-head" aria-hidden="true">
          <span>Филиал</span><span>Адрес</span><span>Телефон</span><span>Статус</span>
          {owner && <span>Действия</span>}
        </div>
        {items.map(branch => <article className="branch-line" key={branch.id}>
          <h2 id={'branch-' + branch.id}>
            <a href={`/staff/branches/${branch.id}`}>
              <span className="branch-icon"><Icon name="branches" size={19} /></span>
              {branch.name}<Icon name="next" size={15} />
            </a>
          </h2>
          <p><Icon name="location" size={15} />{branch.address}</p>
          <p><Icon name="phone" size={15} />{branch.phone || 'Телефон не указан'}</p>
          <span className={branch.isActive ? 'badge active' : 'badge'}>{branch.isActive ? 'Активен' : 'Неактивен'}</span>
          {owner && <div className="actions row-actions">
            <button className="quiet" aria-describedby={'branch-' + branch.id} aria-haspopup="dialog"
              onClick={() => open('edit', branch)}><Icon name="edit" size={15} />Изменить</button>
            <button className="quiet icon-button row-danger" aria-label="Удалить" title="Удалить"
              aria-describedby={'branch-' + branch.id} aria-haspopup="dialog"
              onClick={() => open('delete', branch)}><Icon name="remove" /></button>
          </div>}
        </article>)}
      </section>}
    {dialog && <BranchDialog {...dialog} onClose={() => setDialog(null)} onSaved={message => {
      setDialog(null)
      setNotice(message)
      refreshBranches()
    }} />}
  </main>
}
