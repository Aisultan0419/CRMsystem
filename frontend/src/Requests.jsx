import { useEffect, useRef, useState } from 'react'
import useResponsivePageSize from './useResponsivePageSize'
import { listRequests, listRequestBranches, requestStatuses, requestError } from './api/requests'
import RequestStatus from './RequestStatus'
import { useManagement } from './ManagementLayout'
import { Avatar, FilterPicker, FilterTabs, Icon, ListState, Pagination, RefreshButton, SearchField } from './Ui'
import './requests.css'

const statusTabs = [
  ['', 'Все заявки'], ['0', 'Новые'], ['1', 'На рассмотрении'], ['6', 'Ждут ответа'],
  ['7', 'Запланированы'], ['2', 'В работе'], ['5', 'Закрыты'], ['3', 'Решены удалённо'], ['4', 'Отклонены'],
]

const rowDate = new Intl.DateTimeFormat('ru-RU', { day: '2-digit', month: '2-digit', year: 'numeric' })
const rowTime = new Intl.DateTimeFormat('ru-RU', { hour: '2-digit', minute: '2-digit' })

function RequestRow({ request, returnQuery }) {
  const { id, number, customerName, customerPhone, vehicleMake, vehicleModel, branch, status, createdAt } = request
  const created = new Date(createdAt)
  return <a className="request-row" href={`/staff/requests/${id}?${returnQuery}`}>
    <span className="request-number"><span className="sr-only">Заявка </span>№{number}</span>
    <div className="person-cell">
      <Avatar name={customerName} />
      <div><strong>{customerName}</strong><small>{customerPhone}</small></div>
    </div>
    <div className="request-car">
      <span>{vehicleMake} {vehicleModel}</span>
      <small>{branch.name}</small>
    </div>
    <span className="request-branch">{branch.name}</span>
    <RequestStatus status={status} compact />
    <time dateTime={createdAt}><span className="sr-only">Создана </span>
      {rowDate.format(created)} <span>{rowTime.format(created)}</span>
    </time>
    <Icon name="next" size={16} />
  </a>
}

function initialQuery() {
  const params = new URLSearchParams(window.location.search)
  const page = Number(params.get('page'))
  return {
    page: Number.isInteger(page) && page > 0 && page <= 21474836 ? page : 1,
    search: (params.get('search') || '').slice(0, 200),
    status: Object.hasOwn(requestStatuses, params.get('status')) ? params.get('status') : '',
    branchId: /^[\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12}$/i.test(params.get('branchId') || '') ? params.get('branchId') : '',
  }
}

export default function Requests() {
  const { branchId: workingBranchId, branches: workingBranches, error: workingBranchError } = useManagement()
  const [query, setQuery] = useState(() => ({ ...initialQuery(), pageSize: 0 }))
  const [filterInitialized, setFilterInitialized] = useState(() => new URLSearchParams(window.location.search).has('branchId'))
  useResponsivePageSize(setQuery)
  const queryRef = useRef(query)
  queryRef.current = query
  const [data, setData] = useState(null)
  const [branches, setBranches] = useState([])
  const [branchFailure, setBranchFailure] = useState(null)
  const [error, setError] = useState(null)
  const [revision, setRevision] = useState(0)

  useEffect(() => {
    if (filterInitialized || (!workingBranches && !workingBranchError)) return
    setQuery(current => ({ ...current, branchId: workingBranchId, page: 1 }))
    setFilterInitialized(true)
  }, [filterInitialized, workingBranches, workingBranchError, workingBranchId])

  useEffect(() => {
    const controller = new AbortController()
    setBranchFailure(null)
    listRequestBranches(controller.signal).then(result => {
      if (!controller.signal.aborted) setBranches(result)
    }).catch(failure => {
      if (!controller.signal.aborted) setBranchFailure(failure)
    })
    return () => controller.abort()
  }, [revision])

  useEffect(() => {
    if (!filterInitialized) return
    const controller = new AbortController()
    setData(null)
    setError(null)
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== '' || key === 'branchId') params.set(key, value) })
    window.history.replaceState(null, '', '/staff/requests?' + params)
    const timer = setTimeout(() => {
      listRequests(query, controller.signal).then(result => {
        if (controller.signal.aborted) return
        const last = Math.max(1, result.totalPages)
        if (query.page > last) setQuery(current => current === queryRef.current
          ? { ...current, page: last } : current)
        else setData(result)
      }).catch(failure => { if (!controller.signal.aborted) setError(failure) })
    }, 350)
    return () => { clearTimeout(timer); controller.abort() }
  }, [query, revision, filterInitialized])

  function filter(key, value) {
    if (key === 'branchId') setFilterInitialized(true)
    setQuery(current => ({ ...current, [key]: value, page: 1 }))
  }
  const returnQuery = new URLSearchParams(query).toString()

  return <main className="workspace requests">
    <header className="page-header">
      <h1>Заявки {data && <span className="count">{data.totalCount}</span>}</h1>
      <RefreshButton disabled={!data && !error} onClick={() => setRevision(value => value + 1)} />
    </header>
    <section className="records" aria-label="Список заявок">
      <FilterTabs label="Статус" options={statusTabs} selected={query.status} onSelect={value => filter('status', value)} />
      <div className="filters request-filters">
        <SearchField label="Клиент, телефон или авто" maxLength={200}
          aria-description="Клиент, телефон, марка или модель"
          value={query.search} onChange={event => filter('search', event.target.value)} />
        <FilterPicker label="Статус" value={query.status} onChange={event => filter('status', event.target.value)}>
          <option value="">Все статусы</option>
          {Object.entries(requestStatuses).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
        </FilterPicker>
        <FilterPicker label="Филиал" icon="location" value={query.branchId} onChange={event => filter('branchId', event.target.value)}>
          <option value="">Все филиалы</option>
          {query.branchId && !branches.some(branch => branch.id === query.branchId) && <option value={query.branchId}>Выбранный филиал</option>}
          {branches.map(branch => <option value={branch.id} key={branch.id}>{branch.name}</option>)}
        </FilterPicker>
      </div>
      {branchFailure && <div role="alert"><p className="login-error">Не удалось загрузить фильтр филиалов. {requestError(branchFailure)}</p>
        <button className="secondary" onClick={() => setRevision(value => value + 1)}>Повторить</button></div>}
      <div className="paginated-list" aria-busy={!data && !error}>
        {error ? <div role="alert"><p className="login-error">{requestError(error)}</p>
          <button className="secondary" onClick={() => setRevision(value => value + 1)}>Повторить</button></div>
          : !data ? <ListState loading>Загрузка заявок…</ListState>
            : !data.items.length ? <ListState>{query.search || query.status !== '' || query.branchId
              ? 'По выбранным условиям заявки не найдены.' : 'Заявок пока нет.'}</ListState>
              : <div className="request-list">
                <div className="request-columns column-head" aria-hidden="true">
                  <span>Заявка</span><span>Клиент</span><span>Автомобиль</span>
                  <span className="request-branch">Филиал</span><span>Статус</span><span>Создана</span>
                </div>
                {data.items.map(request => <RequestRow key={request.id} request={request} returnQuery={returnQuery} />)}
              </div>}
      </div>
      <Pagination data={data} label="Всего заявок" onPage={page => setQuery({ ...query, page })} />
    </section>
  </main>
}
