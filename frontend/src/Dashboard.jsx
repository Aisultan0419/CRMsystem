import { useEffect, useState } from 'react'
import { useManagement } from './ManagementLayout'
import { branchError, getBranch } from './api/branches'
import './dashboard.css'
import { Icon } from './Ui'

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
    <dl className="board-totals">{[['Всего боксов', bays.length], ['Свободно', bays.length - busy], ['Занято', busy], ['Ожидают выезда', waiting]].map(([label, value]) =>
      <div key={label}><dt>{label}</dt><dd>{value}</dd></div>)}</dl>
    {bays.length === 0 ? <p>В филиале пока нет боксов.</p> :
      <section className="board-grid" aria-label={'Состояние боксов · ' + branch.name}>{bays.map(bay =>
        <article className="panel board-bay" key={bay.id}>
          <header className="bay-heading">
            <h2>Бокс № {bay.number}</h2>
            <span className={'badge ' + (bay.request?.awaitingDeparture ? 'waiting' : bay.isBusy ? 'busy' : 'active')}>
              {bay.request?.awaitingDeparture ? 'Ожидает выезда' : bay.isBusy ? 'Занят' : 'Свободен'}
            </span>
          </header>
          {bay.request && <><dl className="board-vehicle">
            <div><dt>Марка</dt><dd>{bay.request.vehicleMake}</dd></div>
            <div><dt>Модель</dt><dd>{bay.request.vehicleModel}</dd></div>
          </dl>
            <a className="board-request" href={'/requests/' + bay.request.id}>Заявка № {bay.request.number}<Icon name="next" /></a></>}
        </article>)}</section>}
  </>
}

export default function Dashboard() {
  const { branchId, setBranchId, branches, error, refreshBranches } = useManagement()
  return <main className="workspace dashboard"><header className="page-header"><h1>Рабочая панель</h1>
    <label className="dashboard-branch-picker"><span>Рабочий филиал</span>
      <select value={branchId} disabled={!branches?.length || !!error} onChange={e => setBranchId(e.target.value)}>
        {!branchId && <option value="">{!branches ? 'Загрузка…' : branches.length ? 'Выберите филиал' : 'Нет активных филиалов'}</option>}
        {branches?.map(b => <option key={b.id} value={b.id}>{b.name}</option>)}
      </select>
    </label>
    </header>
    {error && <section className="directory"><p className="login-error" role="alert">{branchError(error)}</p><button className="secondary" onClick={refreshBranches}>Повторить</button></section>}
    {!error && (branchId ? <BranchBoard key={branchId} branchId={branchId} refreshBranches={refreshBranches} /> :
      <p className="directory" role="status">{!branches ? 'Загрузка филиалов…' : branches.length ? 'Выберите рабочий филиал выше.' : 'Нет активных филиалов.'}</p>)}
  </main>
}
