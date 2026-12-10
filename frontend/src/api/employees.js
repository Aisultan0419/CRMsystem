import { apiRequest, ApiError, apiConfigurationError } from './client'

export const roles = { ServiceAdvisor: 'Мастер-приёмщик', Technician: 'Механик', Manager: 'Менеджер' }

export function listEmployees({ search, role, page, pageSize }) {
  const query = new URLSearchParams({ page, pageSize })
  if (search.trim()) query.set('search', search.trim())
  if (role) query.set('role', role)
  return apiRequest('/api/employees?' + query)
}

export function saveEmployee(id, fields) {
  return apiRequest('/api/employees' + (id ? '/' + id : ''), {
    method: id ? 'PUT' : 'POST', body: JSON.stringify(fields),
  })
}

export function deactivateEmployee(id) {
  return apiRequest('/api/employees/' + id, { method: 'DELETE' })
}

export function activateEmployee(id) {
  return apiRequest('/api/employees/' + id + '/activate', { method: 'POST' })
}

export function errorMessage(error) {
  if (apiConfigurationError) return apiConfigurationError
  if (!(error instanceof ApiError)) return 'Не удалось связаться с сервером. Проверьте подключение.'
  const messages = {
    401: 'Сессия истекла. Войдите снова.',
    403: 'Недостаточно прав для этого действия.',
    404: 'Сотрудник или выбранная роль недоступны. Обновите список или измените роль.',
    409: 'Этот email уже используется.',
  }
  return messages[error.status] || error.detail || 'Ошибка сервера. Повторите попытку позже.'
}
