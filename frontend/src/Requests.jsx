import { useEffect, useRef, useState } from 'react'
import useResponsivePageSize from './useResponsivePageSize'
import { listRequests, listRequestBranches, requestStatuses, requestDate, requestError } from './api/requests'
import RequestStatus from './RequestStatus'
import { useManagement } from './ManagementLayout'
import './employees.css'
import './requests.css'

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
    window.history.replaceState(null, '', '/requests?' + params)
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

  return <main className="employees requests">
    <header><h1>Заявки</h1><button type="button" className="secondary request-refresh" disabled={!data && !error}
      onClick={() => setRevision(value => value + 1)}>
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true" focusable="false">
        <path d="M20 7a9 9 0 1 0 1 9M20 3v5h-5" />
      </svg>
      Обновить
    </button></header>
    <section className="directory" aria-label="Список заявок">
      <div className="filters request-filters">
        <label>Поиск<input type="search" placeholder="Клиент, телефон, марка или модель" maxLength={200}
          value={query.search} onChange={event => filter('search', event.target.value)} /></label>
        <label>Статус<select value={query.status} onChange={event => filter('status', event.target.value)}>
          <option value="">Все статусы</option>
          {Object.entries(requestStatuses).map(([id, name]) => <option value={id} key={id}>{name}</option>)}
        </select></label>
        <label>Филиал<select value={query.branchId} onChange={event => filter('branchId', event.target.value)}>
          <option value="">Все филиалы</option>
          {query.branchId && !branches.some(branch => branch.id === query.branchId) && <option value={query.branchId}>Выбранный филиал</option>}
          {branches.map(branch => <option value={branch.id} key={branch.id}>{branch.name}</option>)}
        </select></label>
      </div>
      {branchFailure && <div role="alert"><p className="login-error">Не удалось загрузить фильтр филиалов. {requestError(branchFailure)}</p>
        <button className="secondary" onClick={() => setRevision(value => value + 1)}>Повторить</button></div>}
      <div className="paginated-list" aria-busy={!data && !error}>
        {error ? <div role="alert"><p className="login-error">{requestError(error)}</p>
          <button className="secondary" onClick={() => setRevision(value => value + 1)}>Повторить</button></div>
          : !data ? <p role="status">Загрузка заявок…</p>
            : !data.items.length ? <p role="status">{query.search || query.status !== '' || query.branchId
              ? 'По выбранным условиям заявки не найдены.' : 'Заявок пока нет.'}</p>
              : <div className="request-list">{data.items.map(request =>
                <a className="request-row" key={request.id} href={`/requests/${request.id}?${returnQuery}`}>
                  <div><small>Заявка № {request.number}</small><strong>{request.customerName}</strong><small>{request.customerPhone}</small></div>
                  <div>
                    <dl className="request-vehicle-fields">
                      <div><dt>Марка</dt><dd>{request.vehicleMake}</dd></div>
                      <div><dt>Модель</dt><dd>{request.vehicleModel}</dd></div>
                    </dl>
                    <small>{request.branch.name}</small>
                  </div>
                  <RequestStatus status={request.status} />
                  <time dateTime={request.createdAt}>{requestDate(request.createdAt)}</time>
                </a>)}</div>}
      </div>
      <footer>
        <span>Всего заявок — {data?.totalCount ?? '…'}</span>
        <nav aria-label="Страницы заявок">
          <button className="secondary" disabled={!data || data.page <= 1} onClick={() => setQuery({ ...query, page: data.page - 1 })}>Назад</button>
          <span>{data ? `${data.page} из ${Math.max(1, data.totalPages)}` : '…'}</span>
          <button className="secondary" disabled={!data || data.page >= data.totalPages} onClick={() => setQuery({ ...query, page: data.page + 1 })}>Далее</button>
        </nav>
      </footer>
    </section>
  </main>
}
