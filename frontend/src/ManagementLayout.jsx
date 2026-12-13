import { useRef } from 'react'
import './management.css'

function Navigation({ path }) {
  return <nav aria-label="Разделы управления">
    {[['/requests', 'Заявки'], ['/employees', 'Управление сотрудниками'], ['/branches', 'Управление филиалами']].map(([url, name]) =>
      <a key={url} href={url} aria-current={path === url ? 'page' : undefined}>{name}</a>)}
  </nav>
}

export default function ManagementLayout({ path, children }) {
  const drawer = useRef(null)
  return <div className="management">
    <aside className="sidebar"><Navigation path={path} /></aside>
    <div className="management-content">
      <button className="menu-trigger" aria-haspopup="dialog" onClick={() => drawer.current.showModal()}>☰ Меню</button>
      {children}
    </div>
    <dialog className="menu-drawer" ref={drawer} aria-label="Меню" onClick={e => {
      if (e.target === drawer.current && e.clientX >= drawer.current.getBoundingClientRect().right) drawer.current.close()
    }}>
      <button onClick={() => drawer.current.close()}>Закрыть меню</button>
      <Navigation path={path} />
    </dialog>
  </div>
}
