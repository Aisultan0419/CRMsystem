import { useEffect, useState } from 'react'
import { getRequest, getWorkflow, changeRequest, requestDate, requestError } from './api/requests'
import RequestWorkflow from './RequestWorkflow'
import RequestStatus from './RequestStatus'
import RequestPhotoGallery from './RequestPhotoGallery'
import './employees.css'
import './requests.css'

export default function RequestDetails({ requestId }) {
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

  return <main className="employees requests request-details">
    <a className="request-back" href={'/requests' + window.location.search}>← К списку заявок</a>
    {(!data || error) && <header><h1>Заявка{data && ` № ${data.number}`}</h1>{data && <RequestStatus status={data.status} />}</header>}
    {error ? <section className="directory" role="alert"><p className="login-error">{requestError(error)}</p>
      {error.status !== 404 && error.status !== 403 && <button className="secondary" onClick={() => setRevision(value => value + 1)}>Повторить</button>}
    </section> : !data ? <p role="status">Загрузка заявки…</p> : <RequestWorkflow request={data} onRefresh={async () => {
      const workflow = await getWorkflow(requestId)
      setData(current => current && current.id === requestId ? { ...current, status: workflow.status, workflow } : current)
    }}>{({ historyButton, assignmentBlock, operations, workSummary }) => <>
      <header><div className="request-heading"><h1>Заявка № {data.number}</h1><RequestStatus status={data.status} /></div>{historyButton}</header>
      <p className="request-meta">Создана <time dateTime={data.createdAt}>{requestDate(data.createdAt)}</time></p>
      <section className="directory request-sheet">
        <div className="request-summary">
          <div><h2>Автомобиль</h2>
            <dl className="request-vehicle-fields">
              <div><dt>Марка</dt><dd>{data.vehicleMake}</dd></div>
              <div><dt>Модель</dt><dd>{data.vehicleModel}</dd></div>
            </dl>
          </div>
          <div><span className="request-eyebrow">Клиент</span><strong>{data.customerName}</strong><a className="request-phone" href={'tel:' + data.customerPhone.replace(/[^\d+]/g, '')}>{data.customerPhone}</a></div>
          <div className="request-branch"><span className="request-eyebrow">Филиал</span><strong>{data.branch.name}</strong><p>{data.branchAddress}</p>{data.branchPhone ? <a href={'tel:' + data.branchPhone.replace(/[^\d+]/g, '')}>{data.branchPhone}</a> : <p>Телефон не указан</p>}</div>
          {assignmentBlock}
        </div>
        {workSummary}
        <div className="request-content">
          <section className="request-description"><h2>Описание проблемы</h2><div className="request-description-scroll" tabIndex={0} role="region" aria-label="Описание проблемы"><p>{data.description}</p></div></section>
          <section className="request-photos"><h2>Фотографии <span className="request-count">{data.photos.length}</span></h2>
            <RequestPhotoGallery photos={data.photos} onRefresh={() => setRevision(value => value + 1)} />
          </section>
        </div>
        {operations}
      </section>

    </>}</RequestWorkflow>}
  </main>
}
