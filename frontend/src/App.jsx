import PasswordRecovery from './PasswordRecovery'
import { useEffect, useRef, useState } from 'react'
import ClientTracking from './ClientTracking'
import ClientNewRequest from './ClientNewRequest.jsx'
import { login, SessionVerificationError } from './api/auth'
import { ApiError, apiConfigurationError } from './api/client'

import Employees from './Employees'
import Profile from './Profile'
import Branches from './Branches'
import BranchProfile from './BranchProfile'
import ManagementLayout from './ManagementLayout'
import Dashboard from './Dashboard'
import Requests from './Requests'
import RequestDetails from './RequestDetails'
import { InstallApp, PwaStart } from './Pwa'
import MyRequests from './MyRequests'
import { Boxlane, Icon } from './Ui'

export default function App() {
  const pathname = window.location.pathname
  const path = pathname.replace(/^\/(?:staff|client)(?=\/|$)/, '').replace(/\/$/, '')
  if (pathname === '/staff/') return <PwaStart />
  if (pathname === '/client/') return <ClientNewRequest />
  const tracking = path.match(/^\/services\/([\da-f-]+)\/requests\/([\da-f-]+)$/i)
  const request = path.match(/^\/services\/([^/]+)\/request$/i)
  if (pathname.startsWith('/client/')) {
    if (tracking) return <ClientTracking companyId={tracking[1]} requestId={tracking[2]} />
    if (request) return <ClientNewRequest companyId={request[1]} />
    if (path === '/my-requests') return <MyRequests />
    return <ClientNewRequest />
  }
  if (path === '/forgot-password') return <PasswordRecovery />
  const requestDetails = path.match(/^\/requests\/([\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12})$/i)
  if (requestDetails) return <ManagementLayout path="/requests"><RequestDetails requestId={requestDetails[1]} /></ManagementLayout>
  if (path === '/dashboard') return <ManagementLayout path={path}><Dashboard /></ManagementLayout>
  if (path === '/profile') return <ManagementLayout path={path}><Profile /></ManagementLayout>
  if (path === '/requests') return <ManagementLayout path={path}><Requests /></ManagementLayout>
  const profile = path.match(/^\/branches\/([\da-f]{8}-(?:[\da-f]{4}-){3}[\da-f]{12})$/i)
  if (profile) return <ManagementLayout path="/branches"><BranchProfile branchId={profile[1]} /></ManagementLayout>
  if (path !== '/employees' && path !== '/branches') return <Login />
  return <ManagementLayout path={path}>{path === '/branches' ? <Branches /> : <Employees />}</ManagementLayout>
}

function Login() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [visible, setVisible] = useState(false)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const submitting = useRef(false)
  useEffect(() => {
    const existingScript = document.querySelector('script[data-motion-script]')
    if (existingScript) return

    const script = document.createElement('script')
    script.src = '/assets/motion/motion.js'
    script.dataset.motionScript = 'true'
    script.onerror = () => document.documentElement.classList.add('m-enter-done')
    document.body.appendChild(script)
  }, [])

  async function handleSubmit(event) {
    event.preventDefault()
    if (submitting.current || apiConfigurationError) return
    submitting.current = true
    setLoading(true)
    setError('')
    try {
      await login(email.trim(), password)
      setPassword('')
      window.location.replace('/staff/requests')
    } catch (error) {
      setError(error instanceof SessionVerificationError ? error.message : error instanceof ApiError
        ? error.status === 401
          ? 'Неверный email или пароль. Проверьте данные и попробуйте ещё раз.'
          : error.status === 403
            ? 'Запрос входа заблокирован. Обновите страницу. Если ошибка повторяется, проверьте настройки доступа frontend к API.'
          : error.status === 429
            ? 'Слишком много попыток входа. Подождите минуту и попробуйте снова.'
          : 'Не удалось войти. Попробуйте ещё раз позже.'
        : 'Не удалось связаться с сервером. Проверьте подключение и попробуйте ещё раз.')
    } finally {
      submitting.current = false
      setLoading(false)
    }
  }

  return (
    <>
      <a className="skip-link" href="#email">К форме входа</a>
      <main className="login-page">
        <section className="hero hero--split" data-enter="" aria-labelledby="login-title">
          <div className="wrap">
            <div className="hero-text login-split">
              <div className="login-card">
                <Boxlane />
                <h1 id="login-title" data-enter-whole="">Вход в систему</h1>
                <p className="login-description">Используйте рабочую учётную запись автосервиса.</p>
                <form onSubmit={handleSubmit} aria-busy={loading}>
                  <span role="status" className="sr-only">{loading ? 'Входим в систему…' : ''}</span>
                  <div>
                    <label htmlFor="email">Электронная почта</label>
                    <div className="login-input">
                      <Icon name="mail" />
                      <input id="email" name="email" type="email" autoComplete="username"
                        placeholder="name@company.ru" required value={email}
                        onChange={event => setEmail(event.target.value)} disabled={loading}
                        aria-describedby={error ? 'login-error' : undefined} />
                    </div>
                  </div>
                  <div>
                    <label htmlFor="password">Пароль</label>
                    <div className="login-input">
                      <Icon name="password" />
                      <input id="password" name="password" type={visible ? 'text' : 'password'} autoComplete="current-password"
                        placeholder="Введите пароль" required value={password}
                        onChange={event => setPassword(event.target.value)} disabled={loading}
                        aria-describedby={error ? 'login-error' : undefined} />
                      <button className="quiet icon-button" type="button" onClick={() => setVisible(value => !value)}
                        aria-label={visible ? 'Скрыть пароль' : 'Показать пароль'} disabled={loading}>
                        <Icon name={visible ? 'hide' : 'show'} size={18} />
                      </button>
                    </div>
                  </div>
                  {(apiConfigurationError || error) && (
                    <p id="login-error" className="login-error" role="alert">{apiConfigurationError || error}</p>
                  )}
                  <button className="btn login-submit" type="submit" disabled={loading || Boolean(apiConfigurationError)}>
                    {loading && <span className="spinner" aria-hidden="true" />}
                    {loading ? 'Входим…' : 'Войти'}
                    {!loading && <Icon name="forward" />}
                  </button>
                </form>
                <a className="recovery-action" href="/staff/forgot-password">Забыли пароль?</a>
                <InstallApp />
              </div>
              <div className="hero__media login-bay">
                <img src="/login-workshop.webp" alt="" width="1122" height="1402" fetchPriority="high" />
              </div>
            </div>
          </div>
        </section>
      </main>
    </>
  )
}
