import { useEffect, useRef, useState } from 'react'
import { roles, saveEmployee, deactivateEmployee, activateEmployee, errorMessage } from './api/employees'

import { useManagement } from './ManagementLayout'

export default function EmployeeDialog({ mode, employee, onClose, onSaved }) {
  const { owner } = useManagement()
  const dialog = useRef(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const removing = mode === 'deactivate'
  const activating = mode === 'activate'
  const changingStatus = removing || activating
  const statusAction = activating ? 'Активировать' : 'Деактивировать'
  const creating = mode === 'create'
  const title = changingStatus ? statusAction + ' сотрудника?' : creating ? 'Новый сотрудник' : 'Редактирование сотрудника'

  useEffect(() => {
    const element = dialog.current
    element.showModal()
    return () => element.close()
  }, [])

  async function submit(event) {
    event.preventDefault()
    if (busy) return
    const fields = Object.fromEntries(new FormData(event.currentTarget))
    if (!changingStatus) {
      fields.fullName = fields.fullName.trim()
      fields.email = fields.email.trim()
      if (!fields.fullName || (creating && !fields.password.trim())) {
        setError('Заполните обязательные поля. Значение из одних пробелов недопустимо.')
        return
      }
    }
    setError('')
    setBusy(true)
    try {
      if (activating) await activateEmployee(employee.id)
      else if (removing) await deactivateEmployee(employee.id)
      else await saveEmployee(employee?.id, fields)
      const messages = {
        activate: 'Сотрудник активирован.',
        deactivate: 'Сотрудник деактивирован.',
        create: 'Сотрудник создан.',
        edit: 'Изменения сохранены.',
      }
      onSaved(messages[mode])
    } catch (failure) {
      setError(errorMessage(failure))
      setBusy(false)
    }
  }

  return <dialog ref={dialog} aria-labelledby="dialog-title" onCancel={event => { event.preventDefault(); if (!busy) onClose() }}>
    <h2 id="dialog-title">{title}</h2>
    <form onSubmit={submit}><fieldset disabled={busy}>
      {changingStatus ? <p>Сотрудник <strong>{employee.fullName}</strong> {activating ? 'снова сможет входить в систему.' : 'потеряет доступ к системе.'}</p> : <>
        <label>ФИО<input name="fullName" required defaultValue={employee?.fullName} /></label>
        <label>Email<input name="email" type="email" required defaultValue={employee?.email} /></label>
        <label>Роль<select name="role" defaultValue={employee?.role}>
          {Object.entries(roles).filter(([role]) => owner || role !== 'Manager').map(([key, value]) => <option key={key} value={key}>{value}</option>)}
        </select></label>
        {creating && <label>Пароль<input name="password" type="password" autoComplete="new-password" required /></label>}
      </>}
      {error && <p role="alert" className="login-error">{error}</p>}
      <div className="actions"><button type="button" className="secondary" onClick={onClose}>Отмена</button>
        <button>{busy ? 'Отправка…' : changingStatus ? statusAction : 'Сохранить'}</button></div>
    </fieldset></form>
  </dialog>
}
