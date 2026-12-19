import { useEffect, useRef, useState } from 'react'
import { apiRequest } from './api/client'
import { ClientSite, BranchContact } from './ClientSite'
import { Icon } from './Ui'
import { saveRequest } from './savedRequests'
import { loadService, rememberService } from './clientService'

const contactFields = [
  { name: 'customerName', label: 'Ваше имя', maxLength: 200, autoComplete: 'name' },
  { name: 'customerPhone', label: 'Телефон', maxLength: 60, type: 'tel', autoComplete: 'tel' },
]
const vehicleFields = [
  { name: 'vehicleMake', label: 'Марка', maxLength: 200, placeholder: 'Например, Toyota' },
  { name: 'vehicleModel', label: 'Модель', maxLength: 200, placeholder: 'Например, Camry' },
]
const requiredFields = [...contactFields.map(field => field.name), ...vehicleFields.map(field => field.name), 'description']

export default function PublicRequest({ companyId, onChangeService }) {
  const url = '/api/public/services/' + encodeURIComponent(companyId)
  const [service, setService] = useState(null)
  const [photos, setPhotos] = useState([])
  const [errors, setErrors] = useState({})
  const [busy, setBusy] = useState(false)
  const sending = useRef(false)
  const form = useRef(null)
  const submitted = useRef(false)
  const [branchId, setBranchId] = useState('')
  const [storageFailed, setStorageFailed] = useState(false)
  const [revision, setRevision] = useState(0)
  const [linkNotice, setLinkNotice] = useState('')

  useEffect(() => {
    const controller = new AbortController()
    setErrors({})
    loadService(companyId, controller.signal).then(result => {
      if (controller.signal.aborted) return
      setService(result)
      setStorageFailed(!rememberService(companyId))
    }).catch(e => {
      if (!controller.signal.aborted) setErrors({ form: e.status === 404 ? 'Автосервис не найден.' : 'Не удалось загрузить форму.' })
    })
    return () => controller.abort()
  }, [companyId, revision])

  useEffect(() => {
    if (!busy && submitted.current) {
      submitted.current = false
      form.current?.querySelector('[aria-invalid="true"]')?.focus()
    }
  }, [errors, busy])

  function selectPhotos(event) {
    const next = [...photos, ...event.target.files]
    event.target.value = ''
    let message = ''
    if (next.length > service.maxPhotos) message = 'Превышено количество фотографий.'
    else if (next.some(file => !file.size || file.size > service.maxPhotoBytes)) message = 'Проверьте размер фотографий.'
    else setPhotos(next)
    setErrors({ ...errors, photos: message })
  }

  async function submit(event) {
    event.preventDefault()
    if (sending.current) return
    submitted.current = true
    const data = new FormData(event.currentTarget)
    const invalid = {}
    for (const name of requiredFields) if (!data.get(name)?.trim()) invalid[name] = 'Заполните поле.'
    if (!data.get('branchId')) invalid.branchId = 'Выберите филиал.'
    setErrors(invalid)
    if (Object.keys(invalid).length) return
    for (const file of photos) data.append('photos', file)
    sending.current = true
    setBusy(true)
    try {
      const result = await apiRequest(url + '/requests', { method: 'POST', body: data })
      saveRequest({ companyId, requestId: result.id, token: result.token })
      window.location.assign('/client/services/' + companyId + '/requests/' + result.id + '#token=' + result.token)
    } catch (e) {
      if (e.fields) {
        const mapped = {}
        for (const [key, messages] of Object.entries(e.fields)) {
          const name = key.charAt(0).toLowerCase() + key.slice(1)
          mapped[name] = messages.join(' ')
        }
        setErrors(mapped)
      } else setErrors({ form: e.status === 429 ? 'Слишком много отправок. Попробуйте через минуту.' : 'Не удалось отправить заявку.' })
    } finally {
      sending.current = false
      setBusy(false)
    }
  }

  const error = key => errors[key] && <small id={key + '-error'} className="client-error" role="alert">{errors[key]}</small>
  const validation = key => ({
    'aria-invalid': errors[key] ? true : undefined,
    'aria-describedby': errors[key] ? key + '-error' : undefined,
  })
  const renderField = ({ name, label, type = 'text', ...attributes }) => (
    <label key={name}>{label}
      <input name={name} type={type} {...attributes} {...validation(name)} required />
      {error(name)}
    </label>
  )
  const branch = service?.branches.find(b => b.id === branchId)
  return (
    <ClientSite company={service?.name} title="Новая заявка" manifestReady={!!service}
      serviceContext={service ? { id: companyId, name: service.name } : null}
      description="Выберите филиал и опишите проблему с автомобилем.">
      <div className="client-service-choice">
        <p>{service ? <>Автосервис: <strong>{service.name}</strong></> : 'Проверяем выбранный автосервис'}</p>
        <div className="actions">
          {service && <button type="button" className="quiet" onClick={async () => {
            const link = location.origin + '/client/services/' + companyId + '/request'
            try { await navigator.clipboard.writeText(link); setLinkNotice('Публичная ссылка скопирована') }
            catch { setLinkNotice('Откройте публичную ссылку ниже и скопируйте адрес из строки браузера.') }
          }}>Скопировать ссылку автосервиса</button>}
          <button type="button" className="quiet" disabled={busy} onClick={onChangeService}>Сменить автосервис</button>
        </div>
      </div>
      {linkNotice && <p role="status">{linkNotice}{' '}<a href={'/client/services/' + companyId + '/request'}>Публичная ссылка автосервиса</a></p>}
      {storageFailed && <p role="status" className="client-error">Не удалось запомнить автосервис на устройстве. При следующем запуске может потребоваться его публичная ссылка.</p>}
      <div className="client-layout">
        <div className="client-intake">
          {!service ? errors.form ? <div>{error('form')}<button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button></div> : <p role="status">Загружаем филиалы…</p>
            : !service.branches.length ? <div><p>Сейчас нет филиалов, принимающих заявки.</p><button className="secondary" onClick={() => setRevision(n => n + 1)}>Повторить</button></div>
            : <form className="client-form" ref={form} onSubmit={submit} noValidate>
              <fieldset className="client-form-body" disabled={busy}>
                <div className="client-branch-field">
                  <label>Филиал
                    <select name="branchId" required value={branchId} {...validation('branchId')}
                      onChange={event => setBranchId(event.target.value)}>
                      <option value="" disabled>Выберите удобный филиал</option>
                      {service.branches.map(b => <option value={b.id} key={b.id}>{b.name} · {b.address}</option>)}
                    </select>
                    {error('branchId')}
                  </label>
                  {branch && <div className="client-inline-branch"><BranchContact branch={branch} /></div>}
                </div>
                <fieldset>
                  <legend><Icon name="person" size={18} />Ваши контакты</legend>
                  <div className="client-field-pair">{contactFields.map(renderField)}</div>
                </fieldset>
                <fieldset>
                  <legend><Icon name="car" size={18} />Автомобиль</legend>
                  <div className="client-field-pair">{vehicleFields.map(renderField)}</div>
                </fieldset>
                <label>Описание проблемы
                  <textarea name="description" maxLength={5000} rows={2} required {...validation('description')}
                    placeholder="Например, слышен стук при торможении" />
                  {error('description')}
                </label>
                <div className="client-upload">
                  <div className="client-upload-title">Фотографии <span>· необязательно</span></div>
                  <div className="upload-area">
                    <label className="file-picker">
                      <Icon name="upload" />Добавить фото
                      <input id="client-photos" type="file" multiple {...validation('photos')}
                        aria-describedby={errors.photos ? 'client-photo-hint photos-error' : 'client-photo-hint'}
                        accept="image/jpeg,image/png,image/webp,image/heic,image/heif,image/avif,image/gif,image/tiff,image/bmp,.heic,.heif"
                        onChange={selectPhotos} />
                    </label>
                    <div>
                      <small role="status">{photos.length > 0 && `Выбрано фото — ${photos.length}`}</small>
                      <small id="client-photo-hint">До {service.maxPhotos} фото, до {service.maxPhotoBytes / 1048576} МБ каждое. JPEG, PNG, WebP, HEIC, AVIF, GIF, TIFF или BMP.</small>
                    </div>
                  </div>
                  {error('photos')}
                  {photos.length > 0 && <ul className="client-files">{photos.map((file, i) =>
                    <li key={i}><span>{file.name}</span>
                      <button className="quiet danger" type="button"
                        aria-label={'Убрать файл ' + file.name}
                        onClick={() => { setPhotos(photos.filter((_, j) => i !== j)); setErrors({ ...errors, photos: '' }) }}>
                        Убрать
                      </button>
                    </li>
                  )}</ul>}
                </div>
                <div className="client-form-footer">
                  {error('form')}
                  <button type="submit" disabled={busy}>
                    {busy ? 'Отправляем…' : 'Отправить заявку'}<Icon name="forward" />
                  </button>
                  <p>После отправки откроется страница отслеживания.</p>
                </div>
              </fieldset>
            </form>}
        </div>
        <aside className="client-sidebar">
          <section className="client-branch-panel">
            <h2><Icon name="location" />Ваш филиал</h2>
            {branch ? <BranchContact branch={branch} /> : <p>Выберите филиал, чтобы увидеть его контакты.</p>}
          </section>
          <section className="client-steps">
            <h2>Что будет дальше</h2>
            <ol>
              <li><strong>Заявка поступит в филиал</strong><p>Специалист изучит описание и фотографии.</p></li>
              <li><strong>Сервис предложит решение</strong><p>Это может быть совет, диагностика или ремонт.</p></li>
              <li><strong>Вы ответите на предложение</strong><p>Откройте сохранённую ссылку, чтобы проверить статус и отправить ответ.</p></li>
            </ol>
          </section>
        </aside>
      </div>
    </ClientSite>
  )
}
