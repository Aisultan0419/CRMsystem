import { useEffect, useRef, useState } from 'react'

export default function RequestPhotoGallery({ photos, onRefresh }) {
  const dialog = useRef(null)
  const [selected, setSelected] = useState(null)
  const [zoom, setZoom] = useState(1)
  const [failedUrl, setFailedUrl] = useState(null)
  const stage = useRef(null)
  const photo = selected === null ? null : photos[selected]

  useEffect(() => {
    if (selected === null) return
    dialog.current.showModal()
  }, [selected])

  useEffect(() => {
    stage.current?.scrollTo(0, 0)
  }, [selected, zoom])

  function select(index) { setZoom(1); setSelected(index) }
  function close() { dialog.current.close(); setSelected(null) }

  if (!photos.length) return <p>Фотографии не прикреплены.</p>
  return <>
    <p className="request-photo-hint">Нажмите на фотографию, чтобы рассмотреть повреждения.</p>
    <div className="request-photo-grid">{photos.map((item, index) =>
      <button className="request-thumbnail" key={item.id} onClick={() => select(index)} aria-label={`Открыть фотографию ${index + 1}`}>
        <img src={item.url} alt={`Фотография повреждений ${index + 1}`} loading="lazy" />
      </button>)}</div>
    <dialog className="request-photo-dialog" ref={dialog} aria-label="Просмотр фотографии" onClose={() => setSelected(null)}
      onClick={event => { if (event.target === dialog.current) close() }}
      onKeyDown={event => {
        if (event.key === 'ArrowLeft' && selected > 0) { event.preventDefault(); select(selected - 1) }
        if (event.key === 'ArrowRight' && selected < photos.length - 1) { event.preventDefault(); select(selected + 1) }
      }}>
      {photo && <div className="request-photo-viewer">
        <div className="request-photo-toolbar">
          <span>Фото {selected + 1} из {photos.length} · {Math.round(zoom * 100)}%</span>
          <div className="actions">
            <button className="secondary" aria-label="Уменьшить" disabled={zoom <= 1} onClick={() => setZoom(value => Math.max(1, value - 0.5))}>−</button>
            <button className="secondary" aria-label="Увеличить" disabled={zoom >= 4} onClick={() => setZoom(value => Math.min(4, value + 0.5))}>+</button>
            <button className="secondary" onClick={() => setZoom(1)}>Сбросить</button>
            <button autoFocus onClick={close}>Закрыть</button>
          </div>
        </div>
        <div className="request-photo-stage" ref={stage}>
          {failedUrl === photo.url ? <div role="alert"><p>Не удалось загрузить фото. Обновите ссылки и попробуйте ещё раз.</p>
            <button className="secondary" onClick={onRefresh}>Обновить фотографии</button></div>
            : <img src={photo.url} alt={`Фотография повреждений ${selected + 1}`}
              style={zoom > 1 ? { width: `${zoom * 100}%`, maxWidth: 'none', maxHeight: 'none' } : undefined}
              onError={() => setFailedUrl(photo.url)} />}
        </div>
        <div className="request-photo-toolbar">
          <button className="secondary" disabled={selected === 0} onClick={() => select(selected - 1)}>← Предыдущее</button>
          <span>При увеличении прокручивайте изображение для осмотра деталей.</span>
          <button className="secondary" disabled={selected === photos.length - 1} onClick={() => select(selected + 1)}>Следующее →</button>
        </div>
      </div>}
    </dialog>
  </>
}
