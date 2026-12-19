import { apiConfigurationError, apiRequest } from './client'

export const requestStatuses = {
  0: 'Новая', 1: 'На рассмотрении', 2: 'В работе',
  3: 'Решена удалённо', 4: 'Отклонена', 5: 'Закрыта',
  6: 'Ожидает решения клиента', 7: 'Запланирована',
}

export function listRequests(query, signal) {
  const params = new URLSearchParams()
  Object.entries(query).forEach(([key, value]) => {
    if (value !== '') params.set(key, value)
  })
  return apiRequest('/api/requests?' + params, { signal })
}

export const getRequest = (id, signal) => apiRequest('/api/requests/' + id, { signal })
export const reissueClientLink = (id, version) => apiRequest('/api/requests/' + id + '/client-link/reissue', {
  method: 'POST', body: JSON.stringify({ version }),
})
export const listRequestBranches = signal => apiRequest('/api/requests/branches', { signal })
export const requestDate = value => new Date(value).toLocaleString('ru-RU', { dateStyle: 'medium', timeStyle: 'short' })

export const getWorkflow = (id, signal) => apiRequest('/api/requests/' + id + '/workflow', { signal })
export const changeRequest = (id, action, body, signal) => apiRequest('/api/requests/' + id + '/' + action, {
  method: action === 'assignment' ? 'PUT' : 'POST', body: body ? JSON.stringify(body) : undefined, signal,
})

export function requestError(error) {
  if (error.status === 403) return 'Нет доступа к заявкам. Обратитесь к администратору.'
  if (error.status === 404) return 'Заявка не найдена или недоступна.'
  return apiConfigurationError || error.detail || (error.status
    ? 'Не удалось загрузить заявки. Попробуйте ещё раз.'
    : 'Не удалось связаться с сервером. Проверьте подключение.')
}

