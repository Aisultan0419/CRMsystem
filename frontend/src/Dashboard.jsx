import { useEffect, useState } from 'react'
import { useManagement } from './ManagementLayout'
import { branchError, getBranch } from './api/branches'
import './dashboard.css'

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
  if (error) return <section className="directory"><p role="alert">{branchError(error)}</p><button onClick={() => setRevision(n => n + 1)}>Повторить</button></section>
  if (!branch) return <p role="status">Загрузка боксов…</p>
  const bays = branch.serviceBays
  const busy = bays.filter(b => b.isBusy).length
  const waiting = bays.filter(b => b.request?.awaitingDeparture).length
  return <>
    <dl className="board-totals">{[['Всего боксов', bays.length, 'total'], ['Свободно', bays.length - busy, 'free'], ['Занято', busy, 'busy'], ['Ожидают выезда', waiting, 'waiting']].map(([label, value, state]) =>
      <div key={state} className={'board-total board-total--' + state}><dt>{label}</dt><dd>{value}</dd></div>)}</dl>
    {bays.length === 0 ? <p>В филиале пока нет боксов.</p> :
      <section className="board-grid" aria-label={'Состояние боксов · ' + branch.name}>{bays.map(bay =>
        <article className={'board-bay board-bay--' + (bay.request?.awaitingDeparture ? 'waiting' : bay.isBusy ? 'busy' : 'free')} key={bay.id}>
          <h3>Бокс №{bay.number}</h3>
          <span className="board-bay-status">
            {bay.request?.awaitingDeparture ? 'Ожидает выезда' : bay.isBusy ? 'Занят' : 'Свободен'}</span>
          {bay.request && <><dl className="board-vehicle">
            <div><dt>Марка</dt><dd>{bay.request.vehicleMake}</dd></div>
            <div><dt>Модель</dt><dd>{bay.request.vehicleModel}</dd></div>
          </dl>
            <a className="board-request" href={'/requests/' + bay.request.id}>Заявка №{bay.request.number}<span aria-hidden="true">↗</span></a></>}
        </article>)}</section>}
  </>
}

export default function Dashboard() {
  const { branchId, setBranchId, branches, error, refreshBranches } = useManagement()
  return <main className="employees dashboard"><header className="dashboard-header"><h1>Рабочая панель</h1>
    <label className="dashboard-branch-picker"><span>Рабочий филиал</span>
      <select value={branchId} disabled={!branches?.length || !!error} onChange={e => setBranchId(e.target.value)}>
        {!branchId && <option value="">{!branches ? 'Загрузка…' : branches.length ? 'Выберите филиал' : 'Нет активных филиалов'}</option>}
        {branches?.map(b => <option key={b.id} value={b.id}>{b.name}</option>)}
      </select>
    </label>
    </header>
    {error && <section className="directory"><p role="alert">{branchError(error)}</p><button className="secondary" onClick={refreshBranches}>Повторить</button></section>}
    {!error && (branchId ? <BranchBoard key={branchId} branchId={branchId} refreshBranches={refreshBranches} /> :
      <p>{!branches ? 'Загрузка филиалов…' : branches.length ? 'Выберите рабочий филиал выше.' : 'Нет активных филиалов.'}</p>)}
  </main>
}
