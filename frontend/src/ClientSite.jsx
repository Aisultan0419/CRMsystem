import { useEffect, useRef, useState } from 'react'
import './publicRequest.css'
import { Icon } from './Ui'
import { InstallApp } from './Pwa'
import { clientManifest, loadService, savedServiceId } from './clientService'

export function BranchContact({ branch }) {
  return (
    <address className="client-contact">
      <strong>{branch.name}</strong>
      <p>{branch.address}</p>
      {branch.phone && <a href={'tel:' + branch.phone.replace(/[^\d+]/g, '')}><Icon name="phone" size={15} />{branch.phone}</a>}
    </address>
  )
}

export function ClientSite({ company, title, description, children, serviceContext, manifestReady = true }) {
  const main = useRef(null)
  const [restored, setRestored] = useState(null)
  const [checked, setChecked] = useState(false)
  const selected = serviceContext === undefined ? restored : serviceContext
  const ready = manifestReady && (serviceContext !== undefined || checked)
  useEffect(() => {
    if (serviceContext !== undefined) return
    const controller = new AbortController()
    let id
    try { id = savedServiceId() } catch { /* Recovery screen remains available without storage. */ }
    if (!id) { setChecked(true); return }
    loadService(id, controller.signal).then(service => {
      if (!controller.signal.aborted) setRestored({ id, name: service.name })
    }).catch(() => { if (!controller.signal.aborted) setRestored(null) })
      .finally(() => { if (!controller.signal.aborted) setChecked(true) })
    return () => controller.abort()
  }, [serviceContext])
  useEffect(() => {
    // Wait for API validation before advertising a company-specific installation.
    let manifest = document.querySelector('link[rel="manifest"]')
    if (!ready) { manifest?.remove(); return }
    if (!manifest) {
      manifest = document.createElement('link')
      manifest.rel = 'manifest'
      document.head.appendChild(manifest)
    }
    manifest.href = clientManifest(selected?.id)
  }, [ready, selected?.id])
  const brand = company?.trim() || selected?.name || 'Boxlane'
  const initial = brand.match(/[\p{L}\p{N}]/u)?.[0] || 'А'
  const pathname = location.pathname
  const newRequest = pathname === '/client/' || /\/request\/?$/.test(pathname)

  return (
    <div className="client-site">
      {/* Tracking links keep their access token in the URL fragment. */}
      <button className="skip-link" type="button" onClick={() => main.current.focus()}>К содержимому</button>
      <header className="client-mast">
        <div className="client-wrap client-brand">
          <span className="client-brand-mark" aria-hidden="true">{initial.toUpperCase()}</span>
          <span>{brand}</span>
        </div>
      </header>
      <main className="client-wrap client-main" ref={main} tabIndex={-1}>
        <div className="client-app-navigation">
          <nav aria-label="Клиентское приложение">
            <a href="/client/" aria-current={newRequest ? 'page' : undefined}>Новая заявка</a>
            <a href="/client/my-requests" aria-current={pathname === '/client/my-requests' ? 'page' : undefined}>Мои заявки</a>
          </nav>
          {ready && <InstallApp clientServiceName={selected?.name} />}
        </div>
        <header className="client-heading">
          <h1>{title}</h1>
          {description && <p>{description}</p>}
        </header>
        {children}
      </main>
    </div>
  )
}
