import { useState } from 'react'
import PublicRequest from './PublicRequest'
import { ClientSite } from './ClientSite'
import { initialService, loadService, parseServiceLink, rememberService } from './clientService'

export default function ClientNewRequest({ companyId }) {
  const [selected] = useState(() => initialService(companyId))
  const [changing, setChanging] = useState(false)
  const [link, setLink] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function choose(event) {
    event.preventDefault()
    if (busy) return
    const id = parseServiceLink(link.trim())
    if (!id) return setError('Вставьте полную публичную ссылку автосервиса на форму записи. Секретная ссылка заявки здесь не подходит.')
    setBusy(true)
    setError('')
    try {
      await loadService(id)
      rememberService(id)
      // A full navigation clears the previous form, branch choice and photo attachments.
      location.assign('/client/services/' + id + '/request')
    } catch (failure) {
      setError(failure.status === 404 ? 'Автосервис по этой ссылке не найден. Проверьте ссылку у автосервиса.'
        : 'Не удалось проверить автосервис. Проверьте соединение и попробуйте снова.')
    } finally { setBusy(false) }
  }

  if (selected && !changing) return <PublicRequest key={selected} companyId={selected} onChangeService={() => setChanging(true)} />
  return <ClientSite title={changing ? 'Сменить автосервис' : 'Новая заявка'} serviceContext={null}
    description="Выберите автосервис по его публичной ссылке на запись.">
    <div className="client-layout">
      <article className="client-record"><section>
        <h2>{changing ? 'Другой автосервис' : 'Добавьте автосервис'}</h2>
        <p>Вставьте ссылку, которую вам передал автосервис. После выбора здесь можно будет создавать новые заявки.</p>
        {changing && <p>Ранее сохранённые заявки останутся в разделе «Мои заявки».</p>}
        <form className="client-form" onSubmit={choose}>
          <label>Публичная ссылка автосервиса<input type="url" required autoComplete="off" value={link} disabled={busy}
            onChange={event => setLink(event.target.value)} /></label>
          {error && <p className="client-error" role="alert">{error}</p>}
          <div className="client-actions"><button disabled={busy}>{busy ? 'Проверяем…' : 'Выбрать автосервис'}</button>
            {changing && <button className="secondary" type="button" disabled={busy} onClick={() => setChanging(false)}>Отмена</button>}</div>
        </form>
      </section></article>
      <aside className="client-sidebar"><section><h2>Где взять ссылку?</h2>
        <p>Попросите у автосервиса публичную ссылку на запись. Общего списка автосервисов в приложении нет.</p>
      </section></aside>
    </div>
  </ClientSite>
}
