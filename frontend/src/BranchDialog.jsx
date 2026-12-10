import { useEffect, useRef, useState } from 'react'
import { branchError, getBranch, saveBranch, deleteBranch } from './api/branches'

const titles = { view: 'Филиал', create: 'Новый филиал', edit: 'Редактирование филиала', delete: 'Удалить филиал?' }

export default function BranchDialog({ mode, branch, onClose, onSaved }) {
  const dialog = useRef(null)
  const [detail, setDetail] = useState(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const viewing = mode === 'view'
  const deleting = mode === 'delete'
  useEffect(() => {
    const element = dialog.current
    element.showModal()
    let current = true
    if (viewing) getBranch(branch.id).then(result => { if (current) setDetail(result) })
      .catch(failure => { if (current) setError(branchError(failure)) })
    return () => { current = false; element.close() }
  }, [viewing, branch])

  async function submit(event) {
    event.preventDefault()
    if (busy || viewing) return
    const data = new FormData(event.currentTarget)
    setError('')
    setBusy(true)
    try {
      if (deleting) await deleteBranch(branch.id)
      else {
        const name = data.get('name').trim()
        const address = data.get('address').trim()
        if (!name || !address) {
          setError('Укажите название и адрес филиала.')
          return
        }
        await saveBranch(branch?.id, { name, address, phone: data.get('phone').trim() || null })
      }
      onSaved(deleting ? 'Филиал удалён.' : 'Филиал сохранён.')
    } catch (failure) {
      setError(branchError(failure))
    } finally {
      setBusy(false)
    }
  }

  return <dialog ref={dialog} aria-labelledby="branch-title" onCancel={e => { e.preventDefault(); if (!busy) onClose() }}>
    <h2 id="branch-title">{titles[mode]}</h2>
    <form onSubmit={submit}><fieldset disabled={busy}>
      {viewing ? detail ? <dl className="branch-details">
        <dt>Название</dt><dd>{detail.name}</dd><dt>Адрес</dt><dd>{detail.address}</dd>
        <dt>Телефон</dt><dd>{detail.phone || 'Не указан'}</dd><dt>Статус</dt><dd>{detail.isActive ? 'Активен' : 'Неактивен'}</dd>
      </dl> : !error && <p role="status">Загрузка филиала…</p>
      : deleting ? <p>Филиал «{branch.name}» исчезнет из списка активных филиалов.</p> : <>
        <label>Название<input name="name" required defaultValue={branch?.name} /></label>
        <label>Адрес<input name="address" required defaultValue={branch?.address} /></label>
        <label>Телефон (необязательно)<input name="phone" type="tel" defaultValue={branch?.phone || ''} /></label>
      </>}
      {error && <p className="login-error" role="alert">{error}</p>}
      <div className="actions"><button type="button" className="secondary" onClick={onClose}>{viewing ? 'Закрыть' : 'Отмена'}</button>
        {!viewing && <button>{busy ? 'Отправка…' : deleting ? 'Удалить' : 'Сохранить'}</button>}</div>
    </fieldset></form>
  </dialog>
}
