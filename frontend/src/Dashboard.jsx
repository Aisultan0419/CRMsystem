import { useEffect, useState } from 'react'
import { useManagement } from './ManagementLayout'
import { branchError, getBranch } from './api/branches'
import './dashboard.css'
import { FilterPicker, Icon } from './Ui'

function BayMarker({ occupied }) {
  return <svg className="bay-marker" aria-hidden="true" width="54" height="84" viewBox="0 0 54 84" fill="none">
    <path d="M2 80V4h50v76" stroke="currentColor" strokeWidth="2" strokeLinecap="round" />
    {occupied ? <g>
      <path d="M12 22Q12 11 19 10Q27 8 35 10Q42 11 42 22V65Q42 74 36 75Q27 77 18 75Q12 74 12 65Z" fill="currentColor" />
      <path d="M15 26Q27 21 39 26L36 36Q27 33 18 36ZM18 56Q27 58 36 56L39 64Q27 67 15 64Z" fill="white" />
      <path d="M15 34L17 39V54L15 57ZM39 34L37 39V54L39 57Z" fill="white" />
      <path d="M9 33l4-2m32 2-4-2" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" />
      <path d="M16 16l4-3m18 3-4-3M16 71l5 1m17-1-5 1" stroke="white" strokeWidth="1.8" strokeLinecap="round" />
    </g> : <path d="m20 42 5 5 10-11" stroke="currentColor" strokeWidth="2.5" strokeLinecap="round" strokeLinejoin="round" />}
  </svg>
}

function Bay({ bay }) {
  const { request, number, isBusy } = bay
  const state = request?.awaitingDeparture ? 'waiting' : isBusy ? 'busy' : 'available'
  return <article className={'board-bay ' + state}>
    <BayMarker occupied={isBusy} />
    <div>
      <h3>Бокс № {number}</h3>
      <span className="bay-state">{request?.awaitingDeparture ? 'Ожидает выезда' : isBusy ? 'Занят' : 'Свободен'}</span>
      {request && <>
        <p className="board-vehicle">{request.vehicleMake} {request.vehicleModel}</p>
        <a className="board-request" href={'/staff/requests/' + request.id}>Заявка № {request.number}<Icon name="open" size={14} /></a>
      </>}
    </div>
  </article>
}

function BranchBoard({ branchId, refreshBranches }) {
  const [branch, setBranch] = useState(null)
  const [error, setError] = useState(null)
  const [revision, setRevision] = useState(0)
  useEffect(() => {
    let current = true
    let timer
    async function refresh() {
      try {
        const result = await getBranch(branchId)
        if (current) { setBranch(result); setError(null) }
      } catch (failure) {
        if (current) {
          setError(failure)
          if (failure.status === 404) refreshBranches()
        }
      }
      if (current) timer = setTimeout(refresh, 30000)
    }
    refresh()
    return () => { current = false; clearTimeout(timer) }
  }, [branchId, revision, refreshBranches])
  if (error) return <section className="directory"><p className="login-error" role="alert">{branchError(error)}</p><button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button></section>
  if (!branch) return <p role="status">Загрузка боксов…</p>
  const bays = branch.serviceBays
  const busy = bays.filter(b => b.isBusy).length
  const waiting = bays.filter(b => b.request?.awaitingDeparture).length
  return <>
    <section className="board-summary" aria-label="Загрузка филиала">
      <dl className="board-totals">
        <div><dt>Всего боксов</dt><dd>{bays.length}</dd></div>
        <div className="available"><dt>Свободно</dt><dd>{bays.length - busy}</dd></div>
        <div className="busy"><dt>Занято</dt><dd>{busy}</dd></div>
        <div className="waiting"><dt>Из них ждут выезда</dt><dd>{waiting}</dd></div>
      </dl>
      {bays.length > 0 && <div className="capacity" aria-hidden="true">
        {bays.length > busy && <span className="available" style={{ flexGrow: bays.length - busy }} />}
        {busy > waiting && <span className="busy" style={{ flexGrow: busy - waiting }} />}
        {waiting > 0 && <span className="waiting" style={{ flexGrow: waiting }} />}
      </div>}
    </section>
    <section aria-label={'Состояние боксов · ' + branch.name}>
      <header className="board-caption">
        <h2>Состояние боксов</h2>
        <span><Icon name="refresh" size={14} />Обновление каждые 30 секунд</span>
      </header>
      {bays.length === 0 ? <p>В филиале пока нет боксов.</p> :
        <div className="board-grid">{bays.map(bay => <Bay key={bay.id} bay={bay} />)}</div>}
    </section>
  </>
}

export default function Dashboard() {
  const { branchId, setBranchId, branches, error, refreshBranches } = useManagement()
  return <main className="workspace dashboard">
    <header className="page-header">
      <h1>Рабочая панель</h1>
      {branchId && <FilterPicker label="Рабочий филиал" icon="location" value={branchId}
        disabled={!branches?.length || !!error} onChange={e => setBranchId(e.target.value)}>
        {branches?.map(b => <option key={b.id} value={b.id}>{b.name}</option>)}
      </FilterPicker>}
    </header>
    {error ? <section className="directory"><p className="login-error" role="alert">{branchError(error)}</p>
      <button className="secondary" onClick={refreshBranches}>Повторить</button></section>
      : branchId ? <BranchBoard key={branchId} branchId={branchId} refreshBranches={refreshBranches} />
        : !branches?.length ? <p className="directory" role="status">{branches ? 'Нет активных филиалов.' : 'Загрузка филиалов…'}</p>
          : <section className="choose-branch">
            <h2>Выберите рабочий филиал</h2>
            {branches.map(branch => <button className="quiet" key={branch.id} onClick={() => setBranchId(branch.id)}>
              <span className="branch-icon"><Icon name="branches" /></span>
              <span><strong>{branch.name}</strong><small>{branch.address}</small></span>
              <Icon name="next" />
            </button>)}
          </section>}
  </main>
}
