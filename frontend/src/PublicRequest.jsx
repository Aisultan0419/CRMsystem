import { useEffect, useRef, useState } from 'react'
import { apiRequest } from './api/client'
import './publicRequest.css'

const fields = [
  ['customerName', 'Ваше имя', 200], ['customerPhone', 'Телефон', 60],
  ['vehicleMake', 'Марка автомобиля', 200], ['vehicleModel', 'Модель автомобиля', 200],
  ['description', 'Описание проблемы', 5000],
]

export default function PublicRequest({ companyId }) {
  const url = '/api/public/services/' + encodeURIComponent(companyId)
  const [service, setService] = useState(null)
  const [photos, setPhotos] = useState([])
  const [errors, setErrors] = useState({})
  const [busy, setBusy] = useState(false)
  const sending = useRef(false)
  const [id, setId] = useState(null)

  useEffect(() => {
    const controller = new AbortController()
    apiRequest(url, { signal: controller.signal }).then(setService).catch(e => {
      if (!controller.signal.aborted) setErrors({ form: e.status === 404 ? 'Автосервис не найден.' : 'Не удалось загрузить форму.' })
    })
    return () => controller.abort()
  }, [url])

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
    const data = new FormData(event.currentTarget)
    const invalid = {}
    for (const [name] of fields) if (!data.get(name)?.trim()) invalid[name] = 'Заполните поле.'
    if (!data.get('branchId')) invalid.branchId = 'Выберите филиал.'
    setErrors(invalid)
    if (Object.keys(invalid).length) return
    for (const file of photos) data.append('photos', file)
    sending.current = true
    setBusy(true)
    try {
      const result = await apiRequest(url + '/requests', { method: 'POST', body: data })
      setId(result.id)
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

  const error = key => errors[key] && <small role="alert">{errors[key]}</small>
  return <main className="request-page">
    <p>{service?.name}</p>
    <h1>{id ? 'Заявка принята' : 'Заявка в автосервис'}</h1>
    {error('form')}
    {id ? <p role="status">Номер заявки: <strong>{id}</strong></p>
      : !service ? !errors.form && <p>Загружаем филиалы…</p>
      : !service.branches.length ? <p>Сейчас нет филиалов, принимающих заявки.</p>
      : <form onSubmit={submit} noValidate><fieldset disabled={busy}>
        <label>Филиал<select name="branchId" required defaultValue="">
          <option value="" disabled>Выберите филиал</option>
          {service.branches.map(b => <option value={b.id} key={b.id}>{b.name} · {b.address}</option>)}
        </select>{error('branchId')}</label>
        {fields.map(([name, label, maxLength]) => <label key={name}>{label}
          {name === 'description' ? <textarea name={name} maxLength={maxLength} rows={4} required />
            : <input name={name} type={name === 'customerPhone' ? 'tel' : 'text'} maxLength={maxLength} required />}
          {error(name)}</label>)}
        <label>Фотографии (необязательно)
          <span>JPEG, PNG, WebP, HEIC, AVIF, GIF, TIFF или BMP, до {service.maxPhotos} шт., до {service.maxPhotoBytes / 1048576} МБ каждая</span>
          <input type="file" multiple accept="image/jpeg,image/png,image/webp,image/heic,image/heif,image/avif,image/gif,image/tiff,image/bmp,.heic,.heif" onChange={selectPhotos} />
          {error('photos')}</label>
        {photos.map((file, i) => <div className="request-file" key={i}>
          {file.name}<button type="button" onClick={() => { setPhotos(photos.filter((_, j) => i !== j)); setErrors({ ...errors, photos: '' }) }}>Убрать</button>
        </div>)}
        <button type="submit" disabled={busy}>{busy ? 'Отправляем…' : 'Отправить заявку'}</button>
      </fieldset></form>}
  </main>
}
