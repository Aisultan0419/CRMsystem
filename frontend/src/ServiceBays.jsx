import { useState } from 'react'
import { useManagement } from './ManagementLayout'
import { branchError, changeServiceBays } from './api/branches'
import { Icon, Modal } from './Ui'

export default function ServiceBays({ branchId, bays, onSaved }) {
  const { owner } = useManagement()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [editing, setEditing] = useState(null)
  const [deleting, setDeleting] = useState(null)

  async function save(changes, message) {
    if (busy) return
    setBusy(true)
    setError('')
    try {
      await changeServiceBays(branchId, changes)
      onSaved(message)
    } catch (failure) {
      setError(branchError(failure))
    } finally {
      setBusy(false)
    }
  }

  function add(event) {
    event.preventDefault()
    const count = Number(new FormData(event.currentTarget).get('count'))
    save(Array.from({ length: count }, () => ({})), 'Боксы добавлены.')
  }

  function rename(event, bay) {
    event.preventDefault()
    const number = Number(new FormData(event.currentTarget).get('number'))
    save([{ id: bay.id, number }], 'Номер бокса сохранён.')
  }

  return <section className="bay-settings" aria-labelledby="bays-title" aria-busy={busy}>
    <header className="bay-heading">
      <h2 id="bays-title">Боксы <span className="count">{bays.length}</span></h2>
      {owner && <form className="bay-add" onSubmit={add}>
        <label>Количество новых боксов<input name="count" type="number" min="1" max="1000" defaultValue="1" required /></label>
        <button disabled={busy}><Icon name="add" />Добавить боксы</button>
      </form>}
    </header>
    {error && <p role="alert" className="login-error">{error}</p>}
    {busy && <p role="status">Сохранение…</p>}
    {bays.length === 0 ? <p>В филиале пока нет боксов.</p> :
      <div className="bay-list">{bays.map(bay => <article key={bay.id}>
        <h3 id={'bay-' + bay.id}><Icon name="bay" />Бокс № {bay.number}</h3>
        <span className={bay.isBusy ? 'badge busy' : 'badge active'}>{bay.isBusy ? 'Занят' : 'Свободен'}</span>
        {editing === bay.id ? <form onSubmit={event => rename(event, bay)}>
          <label>Новый номер<input name="number" type="number" min="1" max="2147483647" defaultValue={bay.number} required autoFocus /></label>
          <div className="actions">
            <button type="button" className="secondary" disabled={busy} onClick={() => setEditing(null)}>Отмена</button>
            <button disabled={busy}>Сохранить</button>
          </div>
        </form> : owner && <div className="actions row-actions">
          <button className="quiet" disabled={busy} aria-describedby={'bay-' + bay.id}
            onClick={() => setEditing(bay.id)}><Icon name="edit" size={15} />Изменить номер</button>
          <button className="quiet icon-button row-danger" disabled={busy || bay.isBusy} aria-describedby={'bay-' + bay.id}
            aria-label="Удалить" title={bay.isBusy ? 'Нельзя удалить занятый бокс' : 'Удалить'}
            aria-haspopup="dialog" onClick={() => setDeleting(bay)}><Icon name="remove" /></button>
        </div>}
      </article>)}</div>}
    {deleting && <Modal aria-labelledby="delete-bay-title" onDismiss={() => setDeleting(null)}>
      <h2 id="delete-bay-title">Удалить бокс № {deleting.number}?</h2>
      <div className="actions">
        <button className="secondary" onClick={() => setDeleting(null)}>Отмена</button>
        <button className="destructive" onClick={() => {
          setDeleting(null)
          save([{ id: deleting.id, delete: true }], 'Бокс удалён.')
        }}>Удалить</button>
      </div>
    </Modal>}
  </section>
}
