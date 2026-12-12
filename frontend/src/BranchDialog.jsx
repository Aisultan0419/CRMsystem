import { useEffect, useRef, useState } from 'react'
import { branchError, saveBranch, deleteBranch } from './api/branches'

const titles = { create: 'Новый филиал', edit: 'Редактирование филиала', delete: 'Удалить филиал?' }

export default function BranchDialog({ mode, branch, onClose, onSaved }) {
  const dialog = useRef(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const deleting = mode === 'delete'
  useEffect(() => {
    const element = dialog.current
    element.showModal()
    return () => element.close()
  }, [])

  async function submit(event) {
    event.preventDefault()
    if (busy) return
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
        await saveBranch(branch?.id, { name, address, phone: data.get('phone').trim() || null,
          ...(mode === 'create' && { serviceBayCount: Number(data.get('bayCount')) }) })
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
      {deleting ? <p>Филиал «{branch.name}» исчезнет из списка активных филиалов.</p> : <>
        {mode === 'create' && <label>Количество боксов<input name="bayCount" type="number" min="0" max="1000" required defaultValue="0" /></label>}
        <label>Название<input name="name" required defaultValue={branch?.name} /></label>
        <label>Адрес<input name="address" required defaultValue={branch?.address} /></label>
        <label>Телефон (необязательно)<input name="phone" type="tel" defaultValue={branch?.phone || ''} /></label>
      </>}
      {error && <p className="login-error" role="alert">{error}</p>}
      <div className="actions"><button type="button" className="secondary" onClick={onClose}>Отмена</button>
        <button>{busy ? 'Отправка…' : deleting ? 'Удалить' : 'Сохранить'}</button></div>
    </fieldset></form>
  </dialog>
}
