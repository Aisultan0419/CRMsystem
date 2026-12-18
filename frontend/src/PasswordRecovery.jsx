import { useEffect, useRef, useState } from 'react'
import { apiRequest, apiConfigurationError } from './api/client'
import { Boxlane, Icon } from './Ui'

export default function PasswordRecovery() {
  const [step, setStep] = useState('email')
  const [email, setEmail] = useState('')
  const [code, setCode] = useState('')
  const [password, setPassword] = useState('')
  const [confirmation, setConfirmation] = useState('')
  const [visible, setVisible] = useState(false)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  const [remaining, setRemaining] = useState(0)
  const deadline = useRef(0)
  const busy = useRef(false)
  useEffect(() => {
    const timer = setInterval(() => setRemaining(Math.max(0, Math.ceil((deadline.current - Date.now()) / 1000))), 500)
    return () => clearInterval(timer)
  }, [])
  async function submit(event, resend = false) {
    event?.preventDefault()
    if (busy.current) return
    if (step === 'reset' && !resend && password !== confirmation) { setError('Пароли не совпадают.'); return }
    busy.current = true; setLoading(true); setError(''); setNotice('')
    try {
      if (step === 'email' || resend) {
        const result = await apiRequest('/api/auth/password-recovery/request', { method: 'POST', redirectOnUnauthorized: false, body: JSON.stringify({ email: email.trim() }) })
        deadline.current = Date.now() + result.retryAfter * 1000
        setRemaining(result.retryAfter); setCode(''); setStep('reset'); setNotice(result.message)
      } else {
        await apiRequest('/api/auth/password-recovery/reset', { method: 'POST', redirectOnUnauthorized: false, body: JSON.stringify({ email: email.trim(), code, password }) })
        setPassword(''); setConfirmation(''); setCode(''); setStep('done')
      }
    } catch (failure) {
      setError(failure.status === 429 ? 'Слишком много запросов. Попробуйте позже.' : failure.detail || 'Не удалось выполнить запрос. Попробуйте ещё раз позже.')
    } finally { busy.current = false; setLoading(false) }
  }
  return <main className="login-page"><section className="hero hero--split" aria-labelledby="recovery-title"><div className="wrap"><div className="hero-text login-split"><div className="login-card">
    <Boxlane /><h1 id="recovery-title">{step === 'done' ? 'Пароль изменён' : 'Восстановление пароля'}</h1>
    <p className="login-description">{step === 'email' ? 'Укажите почту рабочей учётной записи. Мы отправим код восстановления.' : step === 'done' ? 'Войдите в Boxlane с новым паролем.' : `Введите код из письма на ${email} и задайте новый пароль. Код действует 10 минут.`}</p>
    {step !== 'done' && <form onSubmit={submit} aria-busy={loading}>
      {step === 'email' ? <div><label htmlFor="recovery-email">Электронная почта</label><div className="login-input"><Icon name="mail" /><input id="recovery-email" type="email" autoComplete="username" maxLength={254} required value={email} onChange={e => setEmail(e.target.value)} disabled={loading} /></div></div> : <>
        <div><label htmlFor="recovery-code">Код из письма</label><div className="login-input"><input id="recovery-code" inputMode="numeric" autoComplete="one-time-code" pattern="[0-9]{6}" maxLength={6} required value={code} onChange={e => setCode(e.target.value.replace(/\D/g, ''))} disabled={loading} /></div></div>
        {[['new-password', 'Новый пароль · от 12 до 128 символов', password, setPassword], ['confirm-password', 'Повторите пароль', confirmation, setConfirmation]].map(([id, label, value, setter]) => <div key={id}><label htmlFor={id}>{label}</label><div className="login-input"><Icon name="password" /><input id={id} type={visible ? 'text' : 'password'} autoComplete="new-password" minLength={12} maxLength={128} required value={value} onChange={e => setter(e.target.value)} disabled={loading} /><button className="quiet icon-button" type="button" aria-label={visible ? 'Скрыть пароль' : 'Показать пароль'} aria-pressed={visible} onClick={() => setVisible(v => !v)}><Icon name={visible ? 'hide' : 'show'} size={18} /></button></div></div>)}
      </>}
      {notice && <p role="status" className="login-description">{notice}</p>}
      {(error || apiConfigurationError) && <p className="login-error" role="alert">{error || apiConfigurationError}</p>}
      <button className="btn login-submit" disabled={loading || !!apiConfigurationError}>{loading ? 'Подождите…' : step === 'email' ? 'Получить код' : 'Сохранить пароль'}</button>
      {step === 'reset' && <><button className="quiet recovery-action" type="button" disabled={loading || remaining > 0} onClick={e => submit(e, true)}>{remaining > 0 ? `Повторить отправку через ${remaining} с` : 'Отправить код повторно'}</button><button className="quiet recovery-action" type="button" disabled={loading} onClick={() => { setStep('email'); setError(''); setNotice(''); setPassword(''); setConfirmation('') }}>Изменить email</button></>}
    </form>}
    <a className="recovery-action" href="/staff/login">{step === 'done' ? 'Перейти ко входу' : 'Вернуться ко входу'}</a>
  </div><div className="hero__media login-bay"><img src="/login-workshop.webp" alt="" width="1122" height="1402" /></div></div></div></section></main>
}
