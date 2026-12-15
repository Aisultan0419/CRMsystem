import { requestDate, requestStatuses } from './api/requests'
import { Icon } from './Ui'

const statusIcons = ['new', 'reviewing', 'work', 'remote', 'rejected', 'closed', 'awaiting', 'planned']

export function RequestInterval({ start, end }) {
  return start && end ? <p className="request-interval">
    <time dateTime={start}>{requestDate(start)}</time> — <time dateTime={end}>{requestDate(end)}</time>
  </p> : null
}

export default function RequestStatus({ status, compact }) {
  const short = compact && status === 6
  return <span className={'badge request-status status-' + status} title={short ? requestStatuses[status] : undefined}>
    {statusIcons[status] && <Icon name={statusIcons[status]} size={14} />}
    {short ? 'Ждёт ответа клиента' : requestStatuses[status] ?? 'Неизвестный статус'}
  </span>
}
