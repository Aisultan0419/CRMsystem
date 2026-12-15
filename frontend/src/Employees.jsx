import { useEffect, useRef, useState } from 'react'
import useResponsivePageSize from './useResponsivePageSize'
import EmployeeDialog from './EmployeeDialog'
import { listEmployees, roles, errorMessage } from './api/employees'
import { Icon, Pagination } from './Ui'
import './employees.css'

import { useManagement } from './ManagementLayout'

export default function Employees() {
  const { owner } = useManagement()
  const [query, setQuery] = useState({ page: 1, pageSize: 0, search: '', role: '' })
  useResponsivePageSize(setQuery)
  const queryRef = useRef(query)
  queryRef.current = query
  const [revision, setRevision] = useState(0)
  const [data, setData] = useState(null)
  const [error, setError] = useState(null)
  const [dialog, setDialog] = useState(null)
  const [notice, setNotice] = useState('')
  useEffect(() => {
    let current = true
    setData(null)
    setError(null)
    // Wait for input to settle before starting an API request.
    const timer = setTimeout(() => {
      listEmployees(query).then(result => {
        if (!current) return
        const last = Math.max(1, result.totalPages)
        if (query.page > last) setQuery(current => current === queryRef.current
          ? { ...current, page: last } : current)
        else setData(result)
      }).catch(failure => { if (current) setError(failure) })
    }, 350)
    return () => {
      clearTimeout(timer)
      current = false
    }
  }, [query, revision])

  function open(mode, employee) {
    setNotice('')
    setDialog({ mode, employee })
  }

  return <main className="workspace employees">
    <header className="page-header"><h1>Сотрудники</h1><div className="actions">
      <button className="quiet" onClick={() => window.location.assign('/')}>На страницу входа</button>
      <button disabled={!data} aria-haspopup="dialog" onClick={() => open('create')}><Icon name="add" />Добавить сотрудника</button>
    </div></header>
    <section className="directory records" aria-label="Список сотрудников">
      <div className="filters">
        <label className="search-field">Поиск<Icon name="search" /><input type="search" placeholder="Имя или email" value={query.search}
          onChange={e => setQuery({ ...query, search: e.target.value, page: 1 })} /></label>
        <label>Роль<select value={query.role} onChange={e => setQuery({ ...query, role: e.target.value, page: 1 })}>
          <option value="">Все роли</option>{Object.entries(roles).filter(([role]) => owner || role !== 'Manager').map(([id, label]) => <option key={id} value={id}>{label}</option>)}
        </select></label>
      </div>
      {notice && <p role="status" className="notice">{notice}</p>}
      <div className="paginated-list" aria-busy={!data && !error}>
      {error ? <div role="alert"><p className="login-error">{errorMessage(error)}</p>
        <button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button></div>
        : !data ? <p role="status">Загрузка сотрудников…</p>
        : !data.items.length ? <p role="status">{query.search || query.role ? 'По выбранным условиям сотрудники не найдены.' : 'Сотрудников пока нет.'}</p>
        : <table aria-label="Сотрудники"><thead><tr><th>Сотрудник</th><th>Роль</th><th>Статус</th><th>Действия</th></tr></thead>
          <tbody>{data.items.map(person => <tr key={person.id}>
            <td><strong id={'employee-' + person.id}>{person.fullName}</strong><small>{person.email}</small></td>
            <td>{roles[person.role]}</td><td><span className={'badge ' + (person.isActive ? 'active' : '')}>{person.isActive ? 'Активен' : 'Неактивен'}</span></td>
            <td><div className="actions">
              <button className="secondary" aria-describedby={'employee-' + person.id} aria-haspopup="dialog"
                onClick={() => open('edit', person)}>Изменить</button>
              <button className={person.isActive ? 'quiet danger' : 'secondary'} aria-describedby={'employee-' + person.id}
                aria-haspopup="dialog" onClick={() => open(person.isActive ? 'deactivate' : 'activate', person)}>
                {person.isActive ? 'Деактивировать' : 'Активировать'}
              </button>
            </div></td>
          </tr>)}</tbody></table>}
      </div>
      <Pagination data={data} label="Всего сотрудников" onPage={page => setQuery({ ...query, page })} />
    </section>
    {dialog && <EmployeeDialog {...dialog} onClose={() => setDialog(null)} onSaved={message => {
      setDialog(null)
      setNotice(message)
      setRevision(n => n + 1)
    }} />}
  </main>
}
