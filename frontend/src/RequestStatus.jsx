import { requestStatuses } from './api/requests'

export default function RequestStatus({ status }) {
  return <span className={'badge request-status status-' + status}>{requestStatuses[status] ?? 'Неизвестный статус'}</span>
}
