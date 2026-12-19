import { useRef, useState } from 'react'
import { reissueClientLink, requestError } from './api/requests'
import { trackingPath } from './savedRequests'
import { Icon, Modal } from './Ui'

export default function RequestClientLink({ request, companyId, onReissued }) {
  const [open, setOpen] = useState(false)
  const [busy, setBusy] = useState(false)
  const [link, setLink] = useState('')
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const submitting = useRef(false)

  function dismiss() {
    if (submitting.current) return
    setOpen(false)
    setLink('')
    setError('')
    setNotice('')
  }

  async function reissue(event) {
    event.preventDefault()
    if (submitting.current) return
    submitting.current = true
    setBusy(true)
    setError('')
    try {
      const result = await reissueClientLink(request.id, request.clientLinkVersion)
      setLink(location.origin + trackingPath({ companyId, requestId: request.id, token: result.token }))
      onReissued(result.version)
    } catch (failure) {
      setError(failure.status === 409 ? 'Ссылка или заявка уже изменились. Закройте окно и обновите заявку перед повторной попыткой.'
        : failure.status ? requestError(failure)
          : 'Не удалось получить новую ссылку. Перевыпуск мог завершиться на сервере. Обновите заявку перед повторной попыткой.')
    } finally { submitting.current = false; setBusy(false) }
  }

  async function copy() {
    try { await navigator.clipboard.writeText(link); setNotice('Ссылка скопирована') }
    catch { setNotice('Не удалось скопировать автоматически. Выделите ссылку в поле и скопируйте вручную.') }
  }

  return <>
    <button type="button" className="secondary" aria-haspopup="dialog" onClick={() => setOpen(true)}>
      <Icon name="refresh" />Перевыпустить ссылку
    </button>
    {open && <Modal className="request-action-dialog" aria-labelledby="client-link-title" busy={busy} onDismiss={dismiss}>
      <h2 id="client-link-title">{link ? 'Новая ссылка на заявку' : 'Перевыпустить ссылку?'}</h2>
      <p className="request-dialog-context">Заявка № {request.number}</p>
      {link ? <>
        <p role="status">Ссылка перевыпущена. Старая ссылка больше не работает.</p>
        <p>Сохраните новую ссылку и передайте клиенту. После закрытия окна она не будет отображаться повторно.</p>
        <label>Новая секретная ссылка<textarea readOnly value={link} autoComplete="off" spellCheck={false}
          onFocus={event => event.target.select()} /></label>
        <p role="status">{notice}</p>
        <div className="actions"><button type="button" onClick={copy}><Icon name="copy" />Скопировать ссылку</button>
          <button type="button" className="secondary" onClick={dismiss}>Закрыть</button></div>
      </> : <form onSubmit={reissue}>
        <p>Старая ссылка перестанет работать сразу после перевыпуска. Клиенту потребуется новая ссылка, в том числе для ранее сохранённой заявки.</p>
        {error && <p role="alert" className="login-error">{error}</p>}
        <div className="actions"><button type="button" className="secondary" disabled={busy} autoFocus onClick={dismiss}>Отмена</button>
          <button type="submit" disabled={busy || !request.clientLinkVersion}>{busy ? 'Перевыпускаем…' : 'Перевыпустить ссылку'}</button></div>
      </form>}
    </Modal>}
  </>
}
