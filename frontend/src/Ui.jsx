import { useLayoutEffect, useRef } from 'react'

export function Boxlane() {
  return <span className="boxlane">
    <img src="/boxlane-192.png" alt="" width="32" height="32" />
    Boxlane
  </span>
}

const paths = {
  requests: 'M8 5H5v16h14V5h-3 M9 3h6v4H9z M9 12h6 M9 16h4',
  branches: 'M3 21h18 M5 21V5l10-2v18 M15 9h4v12 M9 9h2 M9 13h2 M9 21v-4h2v4',
  dashboard: 'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h7v7h-7z',
  employees: 'M15 20v-2a4 4 0 0 0-4-4H7a4 4 0 0 0-4 4v2 M13 7a4 4 0 1 1-8 0 4 4 0 1 1 8 0 M17 4a3.5 3.5 0 0 1 0 7 M18 14a4 4 0 0 1 3 4v2',
  menu: 'M3 6h18 M3 12h18 M3 18h18',
  close: 'M6 6l12 12 M18 6 6 18',
  refresh: 'M20 10a8 8 0 1 0-.7 6 M20 4v6h-6',
  history: 'M4 10a8 8 0 1 1 .7 6 M4 4v6h6 M12 8v5l3 2',
  back: 'M20 12H4 M11 5l-7 7 7 7',
  next: 'M9 5l7 7-7 7',
  add: 'M5 12h14 M12 5v14',
  search: 'M17 10a7 7 0 1 1-14 0 7 7 0 1 1 14 0 M15 15l6 6',
}

export function Icon({ name }) {
  return <svg className="icon" width="18" height="18" viewBox="0 0 24 24" fill="none"
    stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
    <path d={paths[name]} />
  </svg>
}

export function RefreshButton(props) {
  return <button type="button" className="secondary" {...props}><Icon name="refresh" />Обновить</button>
}

export function Modal({ busy, onDismiss, children, ...props }) {
  const dialog = useRef(null)
  useLayoutEffect(() => {
    const element = dialog.current
    element.showModal()
    // Close before React removes the dialog so the browser restores keyboard focus.
    return () => element.close()
  }, [])

  return <dialog ref={dialog} {...props} onCancel={event => {
    event.preventDefault()
    if (!busy) onDismiss()
  }}>{children}</dialog>
}

export function Pagination({ data, label, onPage }) {
  return <footer className="pagination">
    <span>{label} — {data?.totalCount ?? '…'}</span>
    <nav aria-label="Страницы списка">
      <button className="secondary" disabled={!data || data.page <= 1}
        onClick={() => onPage(data.page - 1)}>Назад</button>
      <span aria-live="polite">{data ? `${data.page} из ${Math.max(1, data.totalPages)}` : '…'}</span>
      <button className="secondary" disabled={!data || data.page >= data.totalPages}
        onClick={() => onPage(data.page + 1)}>Далее</button>
    </nav>
  </footer>
}
