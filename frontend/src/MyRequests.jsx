import { useEffect, useState } from 'react'
import { ClientSite } from './ClientSite'
import RequestStatus from './RequestStatus'
import { apiRequest } from './api/client'
import { parseTrackingLink, removeRequest, savedRequests, saveRequest, storageKey, trackingPath } from './savedRequests'
import './requests.css'

function readRequest({ companyId, requestId, token }, signal) {
  return apiRequest('/api/public/services/' + companyId + '/requests/' + requestId, {
    headers: { Authorization: 'Bearer ' + token }, cache: 'no-store', signal,
  })
}

function failure(error) {
  if ([401, 403, 404, 410].includes(error.status)) return 'Заявка недоступна. Возможно, ссылка неверна или перевыпущена. Попросите у автосервиса новую ссылку.'
  return navigator.onLine ? 'Не удалось получить данные. Попробуйте ещё раз.' : 'Нет интернета. Проверьте соединение.'
}

function SavedRow({ item, onRemove }) {
  const [data, setData] = useState(null)
  const [error, setError] = useState('')
  const [revision, setRevision] = useState(0)
  useEffect(() => {
    const controller = new AbortController()
    setData(null)
    setError('')
    readRequest(item, controller.signal).then(result => {
      if (!controller.signal.aborted) setData(result)
    }).catch(e => { if (!controller.signal.aborted) setError(failure(e)) })
    return () => controller.abort()
  }, [item.companyId, item.requestId, item.token, revision])
  return <section>
    <h2>{data ? 'Заявка № ' + data.number : 'Заявка · ' + item.requestId.slice(-8)}</h2>
    {data ? <><RequestStatus status={data.status} /><p>{data.company} · {data.vehicleMake} {data.vehicleModel}</p></>
      : <p role="status">{error || 'Загружаем заявку…'}</p>}
    <div className="client-actions">
      <a href={trackingPath(item)}>Открыть заявку</a>
      {error && <button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button>}
      <button className="quiet danger" onClick={() => onRemove(item)}>Убрать с устройства</button>
    </div>
  </section>
}

export default function MyRequests() {
  const [items, setItems] = useState(null)
  const [link, setLink] = useState('')
  const [busy, setBusy] = useState(false)
  const [notice, setNotice] = useState('')
  const [storageError, setStorageError] = useState(false)
  function sync() {
    try { setItems(savedRequests()); setStorageError(false) }
    catch { setStorageError(true) }
  }
  useEffect(() => {
    sync()
    const changed = event => { if (!event.key || event.key === storageKey) sync() }
    window.addEventListener('storage', changed)
    return () => window.removeEventListener('storage', changed)
  }, [])
  async function add(event) {
    event.preventDefault()
    const item = parseTrackingLink(link.trim())
    if (!item) return setNotice('Вставьте полную ссылку Boxlane с секретным кодом из адресной строки.')
    setBusy(true)
    setNotice('')
    try {
      await readRequest(item)
      if (!saveRequest(item)) return setNotice('Не удалось сохранить заявку на устройстве.')
      setLink('')
      sync()
      setNotice('Заявка сохранена.')
    } catch (e) { setNotice(failure(e)) }
    finally { setBusy(false) }
  }
  function remove(item) {
    try { removeRequest(item); sync(); setNotice('Заявка убрана с устройства.') }
    catch { setNotice('Не удалось убрать заявку.') }
  }
  return <ClientSite title="Мои заявки" description="Здесь хранятся ссылки на заявки, открытые на этом устройстве.">
    <div className="client-layout">
      <article className="client-record">
        {storageError ? <section role="alert">Хранилище устройства недоступно.</section>
          : items === null ? <section role="status">Загружаем список…</section>
          : items.length ? items.map(item => <SavedRow key={item.companyId + item.requestId} item={item} onRemove={remove} />)
          : <section><h2>Пока нет сохранённых заявок</h2><p>Создайте новую заявку в выбранный автосервис.</p>
            <a className="client-primary-link" href="/client/">Создать заявку</a></section>}
      </article>
      <aside className="client-sidebar"><section>
        <h2>Добавить по секретной ссылке</h2>
        <p>Если заявка создана в Safari или на другом устройстве, её можно добавить вручную.</p>
        <form className="client-form" onSubmit={add}>
          <label>Секретная ссылка<input type="password" autoComplete="off" required value={link} disabled={busy}
            onChange={event => setLink(event.target.value)} /></label>
          <button disabled={busy}>{busy ? 'Проверяем…' : 'Добавить'}</button>
        </form>
        <p role="status">{notice}</p>
        <p>На iPhone у Safari и установленного приложения могут быть отдельные списки. Скопируйте ссылку из Safari и вставьте её здесь.</p>
      </section></aside>
    </div>
  </ClientSite>
}
