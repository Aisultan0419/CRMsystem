import { apiConfigurationError, apiRequest } from './client'

const path = '/api/branches'

export const listBranches = () => apiRequest(path)
export const getBranch = id => apiRequest(path + '/' + id)
export const deleteBranch = id => apiRequest(path + '/' + id, { method: 'DELETE' })
export function saveBranch(id, fields) {
  return apiRequest(id ? path + '/' + id : path, {
    method: id ? 'PUT' : 'POST',
    body: JSON.stringify(fields),
  })
}

export function branchError(error) {
  if (error.status === 403) return 'Управлять филиалами может только владелец компании.'
  if (error.status === 404) return 'Филиал удалён или недоступен.'
  return apiConfigurationError || error.detail || (error.status
    ? 'Не удалось выполнить запрос. Попробуйте ещё раз.'
    : 'Не удалось связаться с сервером. Проверьте подключение.')
}

export function changeServiceBays(branchId, changes) {
  return apiRequest(path + '/' + branchId + '/service-bays', {
    method: 'PATCH',
    body: JSON.stringify(changes),
  })
}
