import { useEffect, useRef, useState } from 'react'
import { apiRequest } from './api/client'
import { requestDate } from './api/requests'
import { BranchContact, ClientSite } from './ClientSite'
import RequestPhotoGallery from './RequestPhotoGallery'
import RequestStatus, { RequestInterval } from './RequestStatus'
import { Icon, RefreshButton } from './Ui'
import './requests.css'
import { saveRequest } from './savedRequests'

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
    <section className="client-link-panel">
      <h2><Icon name="requests" />Ссылка на заявку</h2>
      <p>Сохраните ссылку, чтобы вернуться к заявке и ответить автосервису.</p>
      <div className="client-actions">
        <a href="/client/my-requests">Мои заявки</a>
        <button className="secondary" onClick={copy}>
          <Icon name={notice === 'Ссылка скопирована' ? 'check' : 'copy'} size={16} />Скопировать ссылку
        </button>
      </div>
      <small role="status">{notice}</small>
    </section>
  )
}

function ClientHistory({ history, number }) {
  const dialog = useRef(null)

  return (
    <>
      <button type="button" className="secondary"
        aria-haspopup="dialog" onClick={() => dialog.current.showModal()}>
        <Icon name="history" />История заявки
      </button>
      <dialog ref={dialog} className="client-history-dialog" aria-labelledby="client-history-title"
        onClick={event => { if (event.target === dialog.current) dialog.current.close() }}>
        <h2 id="client-history-title">История заявки <span className="count">{history.length}</span></h2>
        <button type="button" className="quiet icon-button modal-close" aria-label="Закрыть"
          autoFocus onClick={() => dialog.current.close()}><Icon name="close" size={19} /></button>
        <p className="request-dialog-context">Заявка № {number}</p>
        {history.length ? <ol className="request-timeline">{history.map((event, i) =>
          <li key={i}>
            <RequestStatus status={event.status} />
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
  const [storageFailed, setStorageFailed] = useState(false)
  const saved = useRef(null)
  const [revision, setRevision] = useState(0)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [replyError, setReplyError] = useState('')
  const refresh = () => setRevision(n => n + 1)

  useEffect(() => {
    if (!valid) return
    const controller = new AbortController()
    let timer
    apiRequest(url, { headers: { Authorization: 'Bearer ' + token }, cache: 'no-store', signal: controller.signal })
      .then(result => {
        if (controller.signal.aborted) return
        if (saved.current !== token) {
          const ok = saveRequest({ companyId, requestId, token })
          setStorageFailed(!ok)
          if (ok) saved.current = token
        }
        setData(result)
        setError('')
        timer = setTimeout(refresh, Math.min(60000, Math.max(1000, Date.parse(result.photosExpireAt) - Date.now() - 60000)))
      }).catch(e => {
        if (!controller.signal.aborted) {
          setData(null)
          setError(e.status === 404 ? 'Заявка по этой ссылке недоступна. Возможно, ссылка перевыпущена. Попросите у автосервиса новую ссылку.' : 'Не удалось загрузить заявку.')
        }
      })
    return () => { controller.abort(); clearTimeout(timer) }
  }, [url, token, valid, revision, companyId, requestId])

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
        <div className="panel client-state">
          <p role={error ? 'alert' : 'status'}>{!valid ? 'Откройте полную секретную ссылку на заявку.' : error || 'Загружаем заявку…'}</p>
          {valid && error && <button className="secondary" onClick={refresh}>Повторить</button>}
          <a href="/client/my-requests">Мои заявки</a>
        </div>
      ) : (
        <div className="client-layout">
          <article className="client-record">
            <section className="client-current">
              <div className="client-current-heading">
                <RequestStatus status={data.status} />
                <div className="actions">
                  <RefreshButton disabled={busy} onClick={() => window.location.reload()} title="Обновить страницу заявки" />
                  <ClientHistory history={data.history} number={data.number} />
                </div>
              </div>
              <p>{guidance[data.status]}</p>
            </section>
            {replyError && <p className="client-error" role="alert">{replyError}</p>}
            {data.proposal && <section className={data.status === 6 ? 'client-offer' : ''}>
              <h2><Icon name="notes" />{data.status === 6 ? 'Предложение автосервиса' : data.status === 4 ? 'Последнее предложение' : 'Согласованные работы'}</h2>
              <strong>{types[data.proposal.type]}</strong>
              <p className="client-message">{data.proposal.message}</p>
              <RequestInterval start={data.start} end={data.end} />
              {data.status === 6 && <form className="client-form" key={data.proposal.id} onSubmit={respond}>
                <fieldset disabled={busy}>
                  <label>Сообщение автосервису <span>· необязательно</span>
                    <textarea name="message" maxLength={5000} rows={2} />
                  </label>
                  <div className="client-actions">
                    <button value="accept"><Icon name="check" />Подтвердить</button>
                    <button className="secondary danger" value="decline">Отклонить</button>
                  </div>
                </fieldset>
              </form>}
            </section>}
            <section>
              <h2><Icon name="car" />Автомобиль</h2>
              <dl className="client-vehicle-fields">
                <div><dt>Марка</dt><dd>{data.vehicleMake}</dd></div>
                <div><dt>Модель</dt><dd>{data.vehicleModel}</dd></div>
              </dl>
              <p className="client-message">{data.description}</p>
              {data.photos.length > 0 && <RequestPhotoGallery photos={data.photos} onRefresh={refresh} />}
            </section>
          </article>
          <aside className="client-sidebar">
            <SecretLink />
            {storageFailed && <p role="status">Не удалось сохранить заявку на устройстве. Скопируйте ссылку.</p>}
            <section><h2><Icon name="location" />Филиал</h2><BranchContact branch={data.branch} /></section>
            {(data.bay != null || data.employees.length > 0) && <section className="client-assignment">
              <h2><Icon name="bay" />Бокс и специалисты</h2>
              <p>{data.bay == null ? 'Бокс пока не назначен' : 'Бокс № ' + data.bay}</p>
              {data.employees.length ? <ul>{data.employees.map((name, i) => <li key={i}>{name}</li>)}</ul> : <p>Сотрудники пока не назначены</p>}
            </section>}
          </aside>
        </div>
      )}
    </ClientSite>
  )
}
