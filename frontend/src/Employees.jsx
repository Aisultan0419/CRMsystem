import { useEffect, useRef, useState } from 'react'
import useResponsivePageSize from './useResponsivePageSize'
import EmployeeDialog from './EmployeeDialog'
import { listEmployees, roles, errorMessage } from './api/employees'
import { Avatar, FilterPicker, FilterTabs, Icon, ListState, Pagination, SearchField } from './Ui'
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

  const roleOptions = [['', 'Все роли'], ...Object.entries(roles).filter(([role]) => owner || role !== 'Manager')]
  const selectRole = role => setQuery({ ...query, role, page: 1 })

  return <main className="workspace employees">
    <header className="page-header">
      <h1>Сотрудники {data && <span className="count">{data.totalCount}</span>}</h1>
      <button disabled={!data} aria-haspopup="dialog" onClick={() => open('create')}>
        <Icon name="add" />Добавить сотрудника
      </button>
    </header>
    <section className="records" aria-label="Список сотрудников">
      <FilterTabs label="Роль" options={roleOptions} selected={query.role} onSelect={selectRole} />
      <div className="filters">
        <SearchField label="Имя или email" value={query.search}
          onChange={e => setQuery({ ...query, search: e.target.value, page: 1 })} />
        <FilterPicker label="Роль" value={query.role} onChange={e => selectRole(e.target.value)}>
          {roleOptions.map(([id, label]) => <option key={id} value={id}>{label}</option>)}
        </FilterPicker>
      </div>
      {notice && <p role="status" className="notice">{notice}</p>}
      <div className="paginated-list" aria-busy={!data && !error}>
      {error ? <div role="alert"><p className="login-error">{errorMessage(error)}</p>
        <button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button></div>
        : !data ? <ListState loading>Загрузка сотрудников…</ListState>
        : !data.items.length ? <ListState>{query.search || query.role ? 'По выбранным условиям сотрудники не найдены.' : 'Сотрудников пока нет.'}</ListState>
        : <table aria-label="Сотрудники">
          <thead className="column-head">
            <tr><th>Сотрудник</th><th>Роль</th><th>Статус</th><th>Действия</th></tr>
          </thead>
          <tbody>{data.items.map(person => {
            const action = person.isActive ? 'Деактивировать' : 'Активировать'
            const personId = 'employee-' + person.id
            return <tr key={person.id}>
              <td>
                <div className="person-cell">
                  <Avatar name={person.fullName} src={person.avatarUrl} />
                  <div><strong id={personId}>{person.fullName}</strong><small>{person.email}</small></div>
                </div>
              </td>
              <td>{roles[person.role]}</td>
              <td><span className={'badge ' + (person.isActive ? 'active' : '')}>{person.isActive ? 'Активен' : 'Неактивен'}</span></td>
              <td><div className="actions row-actions">
                <button className="quiet edit-employee" aria-label="Изменить" title="Изменить"
                  aria-describedby={personId} aria-haspopup="dialog"
                  onClick={() => open('edit', person)}><Icon name="edit" size={15} /><span>Изменить</span></button>
                <button className={'quiet icon-button ' + (person.isActive ? 'row-danger' : 'row-activate')}
                  aria-label={action} title={action} aria-describedby={personId} aria-haspopup="dialog"
                  onClick={() => open(person.isActive ? 'deactivate' : 'activate', person)}>
                  <Icon name={person.isActive ? 'deactivate' : 'activate'} />
                </button>
              </div></td>
            </tr>
          })}</tbody>
        </table>}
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
