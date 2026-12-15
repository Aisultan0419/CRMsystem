import { useRef } from 'react'
import './publicRequest.css'
import { Icon } from './Ui'

export function BranchContact({ branch }) {
  return (
    <address className="client-contact">
      <strong>{branch.name}</strong>
      <p>{branch.address}</p>
      {branch.phone && <a href={'tel:' + branch.phone.replace(/[^\d+]/g, '')}><Icon name="phone" size={15} />{branch.phone}</a>}
    </address>
  )
}

export function ClientSite({ company, title, description, children }) {
  const main = useRef(null)
  const brand = company?.trim() || 'Автосервис'
  const initial = brand.match(/[\p{L}\p{N}]/u)?.[0] || 'А'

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
        <header className="client-heading">
          <h1>{title}</h1>
          {description && <p>{description}</p>}
        </header>
        {children}
      </main>
    </div>
  )
}
