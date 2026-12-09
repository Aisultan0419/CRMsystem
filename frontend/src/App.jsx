import { useRef, useState } from 'react'
import { login } from './api/auth'
import { ApiError, apiConfigurationError } from './api/client'

export default function App() {
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [signedIn, setSignedIn] = useState(false)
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
      setSignedIn(true)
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
        {signedIn ? (
          <div role="status" className="login-success">
            <span className="success-mark" aria-hidden="true">✓</span>
            <h1 id="login-title">Вы вошли в систему</h1>
            <p className="login-description">Авторизация прошла успешно. Страница кабинета пока недоступна.</p>
          </div>
        ) : (
          <>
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
          </>
        )}
      </section>
    </main>
  )
}
