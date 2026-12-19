import { useEffect, useState } from 'react'
import { getRequest, getWorkflow, changeRequest, requestDate, requestError } from './api/requests'
import RequestWorkflow from './RequestWorkflow'
import RequestStatus from './RequestStatus'
import RequestPhotoGallery from './RequestPhotoGallery'
import RequestClientLink from './RequestClientLink'
import { useManagement } from './ManagementLayout'
import { Avatar, Icon, RefreshButton } from './Ui'
import './requests.css'

export default function RequestDetails({ requestId }) {
  const { companyId, role } = useManagement()
  const [data, setData] = useState(null)
  const [error, setError] = useState(null)
  const [revision, setRevision] = useState(0)
  useEffect(() => {
    const controller = new AbortController()
    setError(null)
    const signal = controller.signal
    async function load() {
      const [result, initial] = await Promise.all([getRequest(requestId, signal), getWorkflow(requestId, signal)])
      let workflow = initial
      if (workflow.status === 0 && !signal.aborted) {
        await changeRequest(requestId, 'review', null, signal)
        workflow = await getWorkflow(requestId, signal)
      }
      return { ...result, status: workflow.status, workflow }
    }
    load().then(result => {
      if (!signal.aborted) setData(result)
    }).catch(failure => {
      if (!controller.signal.aborted) setError(failure)
    })
    return () => controller.abort()
  }, [requestId, revision])

  // Refresh signed URLs before they expire, including while the gallery is open.
  useEffect(() => {
    if (!data?.photos.length) return
    const timer = setTimeout(() => setRevision(value => value + 1),
      Math.max(1000, new Date(data.photosExpireAt).getTime() - Date.now() - 60000))
    return () => clearTimeout(timer)
  }, [data])

  return <main className="workspace request-details">
    <a className="back-link" href={'/staff/requests' + window.location.search}><Icon name="back" />К списку заявок</a>
    {(!data || error) && <header className="page-header"><h1>Заявка{data && ` № ${data.number}`}</h1>{data && <RequestStatus status={data.status} />}</header>}
    {error ? <section className="directory" role="alert"><p className="login-error">{requestError(error)}</p>
      {error.status !== 404 && error.status !== 403 && <button className="secondary" onClick={() => setRevision(value => value + 1)}>Повторить</button>}
    </section> : !data ? <p role="status">Загрузка заявки…</p> : <RequestWorkflow request={data} onRefresh={async () => {
      const workflow = await getWorkflow(requestId)
      setData(current => current && current.id === requestId ? { ...current, status: workflow.status, workflow } : current)
    }}>{({ historyButton, assignmentBlock, operations, workSummary }) => <>
      <header className="page-header">
        <div><div className="request-heading"><h1>Заявка № {data.number}</h1><RequestStatus status={data.status} /></div>
          <p className="request-meta">Создана <time dateTime={data.createdAt}>{requestDate(data.createdAt)}</time></p>
        </div>
        <div className="actions">
          <RefreshButton onClick={() => window.location.reload()} title="Обновить страницу заявки" />
          {historyButton}
          {['Owner', 'Manager'].includes(role) && <RequestClientLink key={data.id} request={data} companyId={companyId}
            onReissued={version => setData(current => current && current.id === requestId
              ? { ...current, clientLinkVersion: version } : current)} />}
        </div>
      </header>
      <div className="request-sheet">
        <article className="request-content">
          <header className="vehicle-heading">
            <span className="vehicle-icon"><Icon name="car" size={24} /></span>
            <div><h2>Автомобиль</h2><strong>{data.vehicleMake} {data.vehicleModel}</strong></div>
          </header>
          {workSummary}
          <section className="request-description"><h2>Описание проблемы</h2><p>{data.description}</p></section>
          <section className="request-photos">
            <h2>Фотографии <span className="count">{data.photos.length}</span></h2>
            <RequestPhotoGallery photos={data.photos} onRefresh={() => setRevision(value => value + 1)} />
          </section>
          {operations}
        </article>
        <aside className="request-summary">
          <section>
            <h2><Icon name="person" />Клиент</h2>
            <div className="person-cell">
              <Avatar name={data.customerName} />
              <div>
                <strong>{data.customerName}</strong>
                <a href={'tel:' + data.customerPhone.replace(/[^\d+]/g, '')}>{data.customerPhone}</a>
              </div>
            </div>
          </section>
          {assignmentBlock}
          <section>
            <h2><Icon name="location" />Филиал</h2>
            <strong>{data.branch.name}</strong>
            <p>{data.branchAddress}</p>
            {data.branchPhone ? <a href={'tel:' + data.branchPhone.replace(/[^\d+]/g, '')}>{data.branchPhone}</a> : <p>Телефон не указан</p>}
          </section>
        </aside>
      </div>
    </>}</RequestWorkflow>}
  </main>
}
