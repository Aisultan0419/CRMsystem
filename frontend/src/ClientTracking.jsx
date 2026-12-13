import { useEffect, useRef, useState } from 'react'
import { apiRequest } from './api/client'
import { requestDate, requestStatuses } from './api/requests'
import { BranchContact, ClientSite } from './ClientSite'
import RequestPhotoGallery from './RequestPhotoGallery'
import RequestStatus from './RequestStatus'
import './employees.css'
import './requests.css'

const types = ['Удалённое решение', 'Диагностика', 'Ремонт']
const guidance = [
  'Автосервис получил вашу заявку.', 'Сотрудник изучает описание проблемы.',
  'Автомобиль в работе.', 'Вопрос решён удалённо.', 'Автосервис отклонил заявку.',
  'Работы завершены.', 'Проверьте предложение и отправьте ответ.', 'Автосервис согласовал ваш визит.',
]

function SecretLink() {
  const [notice, setNotice] = useState('')
  async function copy() {
    try { await navigator.clipboard.writeText(window.location.href); setNotice('Ссылка скопирована') }
    catch { setNotice('Не удалось скопировать ссылку. Скопируйте адрес из строки браузера.') }
  }
  return (
    <section className="client-panel client-link-panel">
      <h2>Ссылка на заявку</h2>
      <p>Сохраните ссылку, чтобы вернуться к заявке и ответить автосервису.</p>
      <div className="client-actions">
        <button className="client-button client-button-secondary" onClick={copy}>Скопировать ссылку</button>
      </div>
      <small role="status">{notice}</small>
    </section>
  )
}

function ClientHistory({ history, number }) {
  const dialog = useRef(null)

  return (
    <>
      <button type="button" className="client-button client-button-secondary"
        aria-haspopup="dialog" onClick={() => dialog.current.showModal()}>
        История заявки
      </button>
      <dialog ref={dialog} className="client-history-dialog" aria-labelledby="client-history-title"
        onClick={event => { if (event.target === dialog.current) dialog.current.close() }}>
        <div className="client-history-heading">
          <h2 id="client-history-title">История заявки</h2>
          <button type="button" className="client-button client-button-secondary"
            autoFocus onClick={() => dialog.current.close()}>Закрыть</button>
        </div>
        <p className="client-history-context">Заявка № {number}</p>
        {history.length ? <ol className="client-history">{history.map((event, i) =>
          <li key={i}>
            <strong>{requestStatuses[event.status]}</strong>
            <small>{requestDate(event.at)}</small>
            <p className="client-message">{event.message}</p>
          </li>
        )}</ol> : <p>История заявки пока пуста.</p>}
      </dialog>
    </>
  )
}

export default function ClientTracking({ companyId, requestId }) {
  const token = new URLSearchParams(window.location.hash.slice(1)).get('token')
  const valid = /^[\w-]{43}$/.test(token || '')
  const url = '/api/public/services/' + companyId + '/requests/' + requestId
  const [data, setData] = useState(null)
  const [revision, setRevision] = useState(0)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [replyError, setReplyError] = useState('')
  const refresh = () => setRevision(n => n + 1)

  useEffect(() => {
    if (!valid) return
    const controller = new AbortController()
    let timer
    apiRequest(url, { headers: { Authorization: 'Bearer ' + token }, signal: controller.signal })
      .then(result => {
        if (controller.signal.aborted) return
        setData(result)
        setError('')
        timer = setTimeout(refresh, Math.min(60000, Math.max(1000, Date.parse(result.photosExpireAt) - Date.now() - 60000)))
      }).catch(e => {
        if (!controller.signal.aborted) setError(e.status === 404 ? 'Заявка по этой ссылке недоступна.' : 'Не удалось загрузить заявку.')
      })
    return () => { controller.abort(); clearTimeout(timer) }
  }, [url, token, valid, revision])

  async function respond(event) {
    event.preventDefault()
    if (busy) return
    const message = new FormData(event.currentTarget).get('message')
    const accepted = event.nativeEvent.submitter?.value === 'accept'
    setBusy(true)
    setReplyError('')
    try {
      await apiRequest(url + '/proposal/respond', { method: 'POST', headers: { Authorization: 'Bearer ' + token },
        body: JSON.stringify({ proposalId: data.proposal.id, accepted, message }) })
      setData(null)
    } catch (e) { setReplyError(e.detail || 'Не удалось отправить ответ.') }
    finally { setBusy(false); refresh() }
  }

  return (
    <ClientSite company={data?.company} title={data ? 'Заявка № ' + data.number : 'Ваша заявка'}
      description={data && 'Создана ' + requestDate(data.createdAt)}>
      {!valid || error || !data ? (
        <div className="client-panel client-state">
          <p role="status">{!valid ? 'Откройте полную секретную ссылку на заявку.' : error || 'Загружаем заявку…'}</p>
          {valid && error && <button className="client-button" onClick={refresh}>Повторить</button>}
        </div>
      ) : (
        <div className="client-layout">
          <article className="client-panel client-record">
            <section className="client-current">
              <div className="client-current-heading">
                <RequestStatus status={data.status} />
                <div className="client-current-actions">
                <button type="button" className="client-button client-button-secondary client-refresh"
                  disabled={busy} onClick={() => window.location.reload()} title="Обновить страницу заявки">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d="M20 7a9 9 0 1 0 1 9M20 3v5h-5" />
                  </svg>
                  Обновить
                </button>
                <ClientHistory history={data.history} number={data.number} />
                </div>
              </div>
              <p>{guidance[data.status]}</p>
            </section>
            {replyError && <p className="client-error" role="alert">{replyError}</p>}
            {data.proposal && <section className={data.status === 6 ? 'client-offer' : ''}>
              <h2>{data.status === 6 ? 'Предложение автосервиса' : data.status === 4 ? 'Последнее предложение' : 'Согласованные работы'}</h2>
              <strong>{types[data.proposal.type]}</strong>
              <p className="client-message">{data.proposal.message}</p>
              {data.start && data.end && <p>{requestDate(data.start)} — {requestDate(data.end)}</p>}
              {data.status === 6 && <form className="client-form" key={data.proposal.id} onSubmit={respond}>
                <fieldset disabled={busy}>
                  <label>Сообщение автосервису <span>· необязательно</span>
                    <textarea name="message" maxLength={5000} rows={2} />
                  </label>
                  <div className="client-actions">
                    <button className="client-button" value="accept">Подтвердить</button>
                    <button className="client-button client-button-secondary" value="decline">Отклонить</button>
                  </div>
                </fieldset>
              </form>}
            </section>}
            <section>
              <h2>Автомобиль</h2>
              <dl className="client-vehicle-fields">
                <div><dt>Марка</dt><dd>{data.vehicleMake}</dd></div>
                <div><dt>Модель</dt><dd>{data.vehicleModel}</dd></div>
              </dl>
              <p className="client-message">{data.description}</p>
              {data.photos.length > 0 && <div className="employees requests"><RequestPhotoGallery photos={data.photos} onRefresh={refresh} /></div>}
            </section>
          </article>
          <aside className="client-sidebar">
            <SecretLink />
            <section className="client-panel"><h2>Филиал</h2><BranchContact branch={data.branch} /></section>
            {(data.bay != null || data.employees.length > 0) && <section className="client-panel client-assignment">
              <h2>Бокс и специалисты</h2>
              <p>{data.bay == null ? 'Бокс пока не назначен' : 'Бокс № ' + data.bay}</p>
              {data.employees.length ? <ul>{data.employees.map((name, i) => <li key={i}>{name}</li>)}</ul> : <p>Сотрудники пока не назначены</p>}
            </section>}
          </aside>
        </div>
      )}
    </ClientSite>
  )
}
