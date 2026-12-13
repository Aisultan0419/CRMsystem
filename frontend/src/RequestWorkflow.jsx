import { useEffect, useRef, useState } from 'react'
import { changeRequest, requestDate, requestError } from './api/requests'
import RequestStatus from './RequestStatus'

const types = ['Удалённое решение', 'Диагностика', 'Ремонт']
const actions = {
  1: [['proposal', 'Сформировать предложение'], ['reject', 'Отклонить заявку']],
  6: [['accept', 'Зафиксировать согласие'], ['decline', 'Зафиксировать отказ'], ['reject', 'Отклонить заявку']],
  7: [['start', 'Начать работу'], ['reject', 'Отклонить заявку']],
  2: [['complete', 'Завершить работу']],
}

function Interval({ start, end }) {
  return start && end ? <p>{requestDate(start)} — {requestDate(end)}</p> : null
}

function History({ events }) {
  return <section className="directory request-history"><h2>История заявки <span className="request-count">{events.length}</span></h2><div className="request-history-scroll" tabIndex={0} role="region" aria-label="История заявки"><ol className="request-timeline">
    {events.map(e => <li key={e.id}><RequestStatus status={e.status} />
      <small><time dateTime={e.createdAt}>{requestDate(e.createdAt)}</time> · {e.employeeName || 'Без сотрудника'}</small>
      {e.proposalType != null && <strong>{types[e.proposalType]}</strong>}
      <Interval start={e.plannedStartAt} end={e.plannedEndAt} />
      {e.message && <p>{e.message}</p>}</li>)}
  </ol></div></section>
}

export default function RequestWorkflow({ request, onRefresh, children }) {
  const dialog = useRef(null)
  const w = request.workflow
  const awaitingDeparture = w.status === 5 && w.holdsBay
  const [action, setAction] = useState('')
  const [type, setType] = useState(0)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const choices = (actions[w.status] || []).map(([key, label]) => [
    key, key === 'complete' ? (w.proposalType === 1 ? 'Завершить диагностику' : 'Завершить ремонт') : label,
  ])
  if ([1,6,7].includes(w.status)) choices.push(['assignment', 'Изменить назначения'])
  if (w.holdsBay) choices.push(['release-bay', 'Освободить бокс'])
  const primary = choices.find(([key]) => !['assignment', 'release-bay'].includes(key))
  const secondary = choices.filter(([key]) => key !== primary?.[0] && key !== 'assignment')
  const selected = [...choices, ['history', 'История заявки'], ['assignments-view', 'Назначения']].find(([key]) => key === action)
  const bay = w.bays.find(b => b.id === w.serviceBayId)
  const responding = action === 'accept' || action === 'decline'

  useEffect(() => {
    if (!selected) return
    const element = dialog.current
    element.showModal()
    return () => element.close()
  }, [Boolean(selected)])

  async function submit(event) {
    event.preventDefault()
    if (busy) return
    const form = event.currentTarget
    const values = new FormData(form)
    const message = values.get('message')?.trim()
    let body
    let path = action
    if (action === 'proposal') {
      const start = type ? new Date(values.get('start')) : null
      const end = type ? new Date(values.get('end')) : null
      if (start && end <= start) { setError('Окончание должно быть позже начала.'); return }
      body = { proposalType: type, message, plannedStartAt: start, plannedEndAt: end }
    } else if (responding) {
      path = 'proposal/respond'
      body = { accepted: action === 'accept', message }
    } else if (action === 'assignment') {
      body = { employeeIds: values.getAll('employees'), serviceBayId: values.get('bay') || null }
    } else if (action === 'reject') body = { reason: message }
    else if (action === 'complete') body = { message }
    setBusy(true)
    setError('')
    try {
      await changeRequest(request.id, path, body)
      setAction('')
      await onRefresh()
    } catch (failure) {
      setError(requestError(failure))
      if (failure.status === 409) await onRefresh().catch(refreshError => setError(requestError(refreshError)))
    } finally { setBusy(false) }
  }

  function openAction(key) { setError(''); setAction(key); setType(0) }

  const historyButton = <button type="button" className="secondary request-history-button" onClick={() => openAction('history')}>
    <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false">
      <path d="M3 11a9 9 0 1 1 2.6 7.4M3 4v7h7" />
      <path d="M12 7v5l3 2" />
    </svg>
    История заявки
  </button>
  const assignmentBlock = <button type="button" className="request-assignment-link" onClick={() => openAction('assignments-view')}>
    <span className="request-eyebrow">Назначения</span>
    <strong>{w.assigned.length === 1 ? w.assigned[0].name : `Сотрудники: ${w.assigned.length}`}</strong>
    <span>{bay ? `Бокс № ${bay.number}` : 'Бокс не назначен'}{w.holdsBay && ' · занят'}</span>
    {awaitingDeparture && <span className="request-awaiting-departure">Ожидает выезда</span>}
    <span className="request-assignment-hint">Посмотреть назначения →</span>
  </button>
  const operations = (primary || secondary.length > 0) && <div className="request-control-bar" role="group" aria-label="Операции над заявкой">
    <div className="request-main-actions">
      {primary && <button disabled={busy} onClick={() => openAction(primary[0])}>{primary[1]}</button>}
      {secondary.map(([key, label]) => <button type="button"
        className={key === 'release-bay' && awaitingDeparture ? 'request-release-highlight' : 'secondary'} key={key} disabled={busy}
        onClick={() => openAction(key)}>{label}</button>)}
    </div>
  </div>
  const workSummary = w.proposalType != null && <div className="request-work-summary"><strong>{types[w.proposalType]}</strong><Interval start={w.plannedStartAt} end={w.plannedEndAt} /></div>

  return <>
    {children({ historyButton, assignmentBlock, operations, workSummary })}
    {error && !selected && <p role="alert" className="login-error">{error}</p>}
      {selected && <dialog ref={dialog} className="request-action-dialog" aria-labelledby="request-action-title"
        onCancel={event => { event.preventDefault(); if (!busy) setAction('') }}>
        <h2 id="request-action-title">{selected[1]}</h2>
        <p className="request-dialog-context">Заявка № {request.number} · {request.customerName}</p>
        {action === 'history' ? <><History events={w.events} /><div className="actions"><button className="secondary" onClick={() => setAction('')}>Закрыть</button></div></>
        : action === 'assignments-view' ? <><dl className="request-assignment-details">
          <dt>Ответственные сотрудники</dt><dd>{w.assigned.length ? <ul className="request-assigned-list">{w.assigned.map(e => <li key={e.id}>{e.name}</li>)}</ul> : 'Не назначены'}</dd>
          <dt>Бокс</dt><dd>{bay ? '№ ' + bay.number : 'Не назначен'} {w.holdsBay && '· занят этой заявкой'}</dd>
        </dl><div className="actions"><button className="secondary" onClick={() => setAction('')}>Закрыть</button>
          {choices.some(([key]) => key === 'assignment') && <button onClick={() => openAction('assignment')}>Изменить назначения</button>}</div></>
        : <form key={action} onSubmit={submit}><fieldset disabled={busy}>
        {error && <p role="alert" className="login-error">{error}</p>}
        {['start', 'release-bay'].includes(action) && <p>{action === 'start' ? 'Подтвердите начало работы по заявке.' : 'Освободить бокс, занятый этой заявкой?'}</p>}
        {action === 'proposal' && <><label>Тип предложения<select value={type} onChange={e => setType(Number(e.target.value))}>
          {types.map((label,i) => <option key={label} value={i}>{label}</option>)}</select></label>
          {type !== 0 && <div className="request-info-grid"><label>Начало<input type="datetime-local" name="start" required /></label>
            <label>Окончание<input type="datetime-local" name="end" required /></label></div>}</>}
        {(responding || ['proposal','reject','complete'].includes(action)) && <label>{action === 'reject' ? 'Причина отклонения'
          : action === 'complete' ? 'Результат работ' : action === 'proposal' && !type ? 'Рекомендация' : 'Сообщение'}
          <textarea name="message" maxLength={5000} required={!responding && !(action === 'proposal' && type !== 0)} /></label>}
        {action === 'assignment' && <><fieldset><legend>Ответственные сотрудники</legend>
          {w.employees.map(e => <label className="employee-choice" key={e.id}><input type="checkbox" name="employees" value={e.id}
            defaultChecked={w.assigned.some(a => a.id === e.id)} /> {e.name}</label>)}</fieldset>
          <label>Бокс<select name="bay" defaultValue={w.serviceBayId || ''}><option value="">Не назначен</option>
            {w.bays.map(b => <option key={b.id} value={b.id}>№ {b.number}</option>)}</select></label></>}
        <div className="actions"><button type="submit">{busy ? 'Сохранение…' : 'Подтвердить'}</button>
          <button type="button" className="secondary" onClick={() => setAction('')}>Отмена</button></div>
      </fieldset></form>}</dialog>}

  </>
}
