import { apiRequest } from './client'

export class SessionVerificationError extends Error {
  constructor() {
    super('Логин и пароль приняты, но сессия не подтверждена. Обновите страницу и попробуйте снова. Если ошибка повторяется, обратитесь к администратору.')
    this.name = 'SessionVerificationError'
  }
}

export async function login(email, password) {
  const result = await apiRequest('/api/auth/login', {
    method: 'POST',
    body: JSON.stringify({ email, password }),
  })
  try {
    const user = await apiRequest('/api/auth/me', { redirectOnUnauthorized: false, cache: 'no-store' })
    if (!user?.userId || !user.companyId || !user.role) throw new SessionVerificationError()
  } catch {
    // A successful password check does not guarantee that the browser accepted the cookie.
    throw new SessionVerificationError()
  }
  return result
}
