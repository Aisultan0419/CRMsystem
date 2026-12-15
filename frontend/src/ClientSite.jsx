import './publicRequest.css'

export function BranchContact({ branch }) {
  return (
    <address className="client-contact">
      <strong>{branch.name}</strong>
      <p>{branch.address}</p>
      {branch.phone && <a href={'tel:' + branch.phone.replace(/[^\d+]/g, '')}>{branch.phone}</a>}
    </address>
  )
}

export function ClientSite({ company, title, description, children }) {
  const brand = company?.trim() || 'Автосервис'
  const initial = brand.match(/[\p{L}\p{N}]/u)?.[0] || 'А'

  return (
    <div className="client-site">
      <header className="client-mast">
        <div className="client-wrap client-brand">
          <span className="client-brand-mark" aria-hidden="true">{initial.toUpperCase()}</span>
          <span>{brand}</span>
        </div>
      </header>
      <main className="client-wrap client-main">
        <header className="client-heading">
          <h1>{title}</h1>
          {description && <p>{description}</p>}
        </header>
        {children}
      </main>
    </div>
  )
}
