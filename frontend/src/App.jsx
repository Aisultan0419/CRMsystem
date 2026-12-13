import { useRef, useState } from 'react'
import ClientTracking from './ClientTracking'
import PublicRequest from './PublicRequest.jsx'
import { login } from './api/auth'
import { ApiError, apiConfigurationError } from './api/client'

import Employees from './Employees'
import Branches from './Branches'
import BranchProfile from './BranchProfile'
import ManagementLayout from './ManagementLayout'
import Dashboard from './Dashboard'
import Requests from './Requests'
import RequestDetails from './RequestDetails'

export default function App() {
  const path = window.location.pathname.replace(/\/$/, '')
  const tracking = path.match(/^\/services\/([\da-f-]+)\/requests\/([\da-f-]+)$/i)
  if (tracking) return <ClientTracking companyId={tracking[1]} requestId={tracking[2]} />
  const request = path.match(/^\/services\/([^/]+)\/request$/i)
  if (request) return <PublicRequest companyId={request[1]} />
  const requestDetails = path.match(/^\/requests\/([\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12})$/i)
  if (requestDetails) return <ManagementLayout path="/requests"><RequestDetails requestId={requestDetails[1]} /></ManagementLayout>
  if (path === '/dashboard') return <ManagementLayout path={path}><Dashboard /></ManagementLayout>
  if (path === '/requests') return <ManagementLayout path={path}><Requests /></ManagementLayout>
  const profile = path.match(/^\/branches\/([\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12})$/i)
  if (profile) return <ManagementLayout path="/branches"><BranchProfile branchId={profile[1]} /></ManagementLayout>
  if (path !== '/employees' && path !== '/branches') return <Login />
  return <ManagementLayout path={path}>{path === '/branches' ? <Branches /> : <Employees />}</ManagementLayout>
}

function Login() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const submitting = useRef(false)

  async function handleSubmit(event) {
    event.preventDefault()
    if (submitting.current || apiConfigurationError) return
    submitting.current = true
    setLoading(true)
    setError('')
    try {
      await login(email.trim(), password)
      setPassword('')
      window.location.replace('/requests')
    } catch (error) {
      setError(error instanceof ApiError
        ? error.status === 401
          ? 'Неверный email или пароль. Проверьте данные и попробуйте ещё раз.'
          : 'Не удалось войти. Попробуйте ещё раз позже.'
        : 'Не удалось связаться с сервером. Проверьте подключение и попробуйте ещё раз.')
    } finally {
      submitting.current = false
      setLoading(false)
    }
  }

  return (
    <main className="login-page">
      <section className="login-card" aria-labelledby="login-title">
            <h1 id="login-title">Вход в систему</h1>
            <p className="login-description">Введите данные своей рабочей учётной записи.</p>
            <form onSubmit={handleSubmit} aria-busy={loading}>
              <div className="form-field">
                <label htmlFor="email">Email</label>
                <input id="email" name="email" type="email" autoComplete="username"
                  placeholder="name@company.ru" required value={email}
                  onChange={event => setEmail(event.target.value)} disabled={loading}
                  aria-describedby={error ? 'login-error' : undefined} />
              </div>
              <div className="form-field">
                <label htmlFor="password">Пароль</label>
                <input id="password" name="password" type="password" autoComplete="current-password"
                  placeholder="Введите пароль" required value={password}
                  onChange={event => setPassword(event.target.value)} disabled={loading}
                  aria-describedby={error ? 'login-error' : undefined} />
              </div>
              {(apiConfigurationError || error) && (
                <p id="login-error" className="login-error" role="alert">{apiConfigurationError || error}</p>
              )}
              <button type="submit" disabled={loading || Boolean(apiConfigurationError)}>
                {loading && <span className="spinner" aria-hidden="true" />}
                {loading ? 'Входим…' : 'Войти'}
              </button>
            </form>
      </section>
    </main>
  )
}
