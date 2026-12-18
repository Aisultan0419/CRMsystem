import { useEffect, useRef, useState } from 'react'
import { apiRequest } from './api/client'
import { roles } from './api/employees'
import { useManagement } from './ManagementLayout'
import { Avatar, Icon, Modal } from './Ui'
import './profile.css'

function PasswordDialog({ onDismiss }) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [visible, setVisible] = useState({})
  async function submit(event) {
    event.preventDefault()
    const values = Object.fromEntries(new FormData(event.currentTarget))
    if (values.newPassword !== values.confirmPassword) return setError('Пароли не совпадают.')
    setBusy(true)
    setError('')
    try {
      await apiRequest('/api/profile/password', { method: 'POST', body: JSON.stringify(values) })
      window.location.replace('/staff/login')
    } catch (e) {
      setError(e.detail || 'Не удалось сменить пароль. Попробуйте ещё раз.')
      setBusy(false)
    }
  }
  return <Modal aria-labelledby="profile-password-title" busy={busy} onDismiss={onDismiss}>
    <h2 id="profile-password-title">Смена пароля</h2>
    <form onSubmit={submit}><fieldset disabled={busy}>
      {[
        ['currentPassword', 'Текущий пароль', 'current-password'],
        ['newPassword', 'Новый пароль', 'new-password'],
        ['confirmPassword', 'Подтверждение нового пароля', 'new-password'],
      ].map(([name, label, autoComplete]) => <label key={name}>{label}
        <span className="profile-password-input">
          <input name={name} type={visible[name] ? 'text' : 'password'} autoComplete={autoComplete}
            minLength={name === 'currentPassword' ? undefined : 12} maxLength={name === 'currentPassword' ? 1024 : 128} required />
          <button type="button" className="quiet icon-button" aria-label={visible[name] ? 'Скрыть пароль' : 'Показать пароль'}
            title={visible[name] ? 'Скрыть пароль' : 'Показать пароль'}
            onClick={() => setVisible(current => ({ ...current, [name]: !current[name] }))}>
            <Icon name={visible[name] ? 'hide' : 'show'} size={18} />
          </button>
        </span>
      </label>)}
      <small>Новый пароль: от 12 до 128 символов. После смены все сеансы будут завершены.</small>
      {error && <p role="alert" className="login-error">{error}</p>}
      <div className="actions">
        <button type="button" className="secondary" onClick={onDismiss}>Отмена</button>
        <button>{busy ? 'Сохраняем…' : 'Сохранить новый пароль'}</button>
      </div>
    </fieldset></form>
  </Modal>
}

export default function Profile() {
  const { companyId, branches, branchId, error: branchError } = useManagement()
  const [company, setCompany] = useState(null)
  const [profile, setProfile] = useState(null)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)
  const [revision, setRevision] = useState(0)
  const [showPassword, setShowPassword] = useState(false)
  const avatarInput = useRef(null)
  const [showAvatar, setShowAvatar] = useState(false)
  const workBranch = branches?.find(branch => branch.id === branchId)
  const showWork = company?.id === companyId && Boolean(company?.name && branches?.length && !branchError)
  const roleName = profile?.role === 'Owner' ? 'Владелец' : roles[profile?.role] || 'Сотрудник'
  const rolePermissions = {
    Owner: 'У вас полный доступ к управлению филиалами, сотрудниками и всеми заявками компании.',
    Manager: 'Вы можете управлять сотрудниками и заявками в рамках назначенных прав.',
    ServiceAdvisor: 'Вы можете работать с заявками и предложениями автосервиса.',
    Technician: 'Вы можете просматривать назначенные заявки и отмечать ход работ.',
  }
  useEffect(() => {
    if (!companyId) return
    const controller = new AbortController()
    apiRequest('/api/public/services/' + encodeURIComponent(companyId), { signal: controller.signal })
      .then(service => {
        if (!controller.signal.aborted) setCompany({ id: companyId, name: service?.name })
      }).catch(() => {})
    return () => controller.abort()
  }, [companyId])
  useEffect(() => {
    const controller = new AbortController()
    apiRequest('/api/profile', { signal: controller.signal }).then(setProfile).catch(() => {
      if (!controller.signal.aborted) setError('Не удалось загрузить профиль.')
    })
    return () => controller.abort()
  }, [revision])
  async function updateAvatar(file) {
    const body = file ? new FormData() : undefined
    if (file) body.append('avatar', file)
    setBusy(true)
    setError('')
    try {
      await apiRequest('/api/profile/avatar', { method: file ? 'PUT' : 'DELETE', body })
      setProfile(await apiRequest('/api/profile'))
    } catch (e) { setError(e.detail || 'Не удалось обновить аватар. Обновите профиль и повторите попытку.') }
    finally { setBusy(false) }
  }
  return <main className="workspace profile-page">
    <header className="page-header"><h1>Мой профиль</h1></header>
    {error && <div role="alert"><p className="login-error">{error}</p><button className="secondary"
      onClick={() => { setError(''); setRevision(n => n + 1) }}>Обновить профиль</button></div>}
    {!profile ? !error && <p role="status">Загружаем профиль…</p> : <div className="profile-stack">
      <section className="panel profile-panel" aria-labelledby="profile-personal-title">
        <h2 id="profile-personal-title">Личные данные</h2>
        <div className="profile-identity">
          <div className="profile-avatar-wrap">
            {profile.avatarUrl
              ? <button type="button" className="quiet profile-avatar" aria-label="Просмотреть фото профиля"
                  onClick={() => setShowAvatar(true)}>
                  <Avatar name={profile.fullName} src={profile.avatarUrl} />
                </button>
              : <Avatar name={profile.fullName} />}
            <button type="button" className="quiet profile-avatar-edit" disabled={busy}
              aria-label={profile.avatarUrl ? 'Заменить аватар' : 'Загрузить аватар'}
              title={profile.avatarUrl ? 'Заменить аватар' : 'Загрузить аватар'}
              onClick={() => avatarInput.current.click()}>
              <Icon name={profile.avatarUrl ? 'edit' : 'add'} size={13} />
            </button>
          </div>
          <input ref={avatarInput} type="file" accept="image/*" hidden disabled={busy} onChange={e => {
            const file = e.target.files[0]
            e.target.value = ''
            if (file) updateAvatar(file)
          }} />
          <div className="profile-info">
            <div className="profile-name-line"><h3>{profile.fullName}</h3><span className="badge">{roleName}</span></div>
            <dl className="profile-details">
              <div><dt>Email для входа</dt><dd>{profile.email}</dd></div>
              <div><dt>Роль</dt><dd>{roleName}</dd></div>
            </dl>
            {profile.avatarUrl && <button type="button" className="quiet danger profile-remove-avatar"
              disabled={busy} onClick={() => updateAvatar(null)}>Удалить аватар</button>}
          </div>
        </div>
      </section>
      <section className="panel profile-panel" aria-labelledby="profile-work-title">
        <h2 id="profile-work-title">Рабочее пространство</h2>
        <dl className="profile-details profile-work-details">
          <div><dt>Компания</dt><dd>{showWork ? company.name : 'Нет данных'}</dd></div>
          <div><dt>Рабочий филиал</dt><dd>{showWork ? workBranch?.name || 'Не выбран' : 'Нет данных'}</dd></div>
        </dl>
        <p className="profile-callout">{rolePermissions[profile.role] || 'У вас есть доступ к рабочему пространству компании в соответствии с вашей ролью.'}</p>
      </section>
      <section className="panel profile-panel" aria-labelledby="profile-security-title">
        <h2 id="profile-security-title">Безопасность и сессия</h2>
        <div className="profile-security-actions">
          <button type="button" className="secondary" aria-haspopup="dialog" onClick={() => setShowPassword(true)}>
            <Icon name="password" />Сменить пароль
          </button>
          <button type="button" className="secondary" onClick={() => window.location.assign('/staff/login')}>
            <Icon name="logout" />Выйти из аккаунта
          </button>
        </div>
      </section>
      {showPassword && <PasswordDialog onDismiss={() => setShowPassword(false)} />}
      {showAvatar && profile.avatarUrl && <Modal aria-label="Фото профиля" onDismiss={() => setShowAvatar(false)}>
        <img className="profile-avatar-preview" src={profile.avatarUrl} alt={'Фото профиля — ' + profile.fullName} />
      </Modal>}
    </div>}
  </main>
}
