import { requestDate, requestStatuses } from './api/requests'

export function RequestInterval({ start, end }) {
  return start && end ? <p className="request-interval">
    <time dateTime={start}>{requestDate(start)}</time> — <time dateTime={end}>{requestDate(end)}</time>
  </p> : null
}

export default function RequestStatus({ status }) {
  return <span className={'badge request-status status-' + status}>{requestStatuses[status] ?? 'Неизвестный статус'}</span>
}
