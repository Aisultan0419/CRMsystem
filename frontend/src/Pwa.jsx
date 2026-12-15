import { useEffect, useState } from 'react'
import { Icon } from './Ui'

let pendingInstall = null
window.addEventListener('beforeinstallprompt', event => {
  event.preventDefault()
  pendingInstall = event
  window.dispatchEvent(new Event('boxlane-install'))
})
window.addEventListener('appinstalled', () => {
  pendingInstall = null
  window.dispatchEvent(new Event('boxlane-install'))
})

export function InstallApp() {
  const [prompt, setPrompt] = useState(pendingInstall)
  const [instructions, setInstructions] = useState(false)
  useEffect(() => {
    const sync = () => setPrompt(pendingInstall)
    window.addEventListener('boxlane-install', sync)
    sync()
    return () => window.removeEventListener('boxlane-install', sync)
  }, [])
  const ios = /iPhone|iPad|iPod/.test(navigator.userAgent) ||
    (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1)
  if (!window.isSecureContext || (!prompt && !ios) || navigator.standalone ||
      matchMedia('(display-mode: standalone)').matches) return null

  function install() {
    if (!prompt) return setInstructions(value => !value)
    pendingInstall = null
    window.dispatchEvent(new Event('boxlane-install'))
    prompt.prompt().catch(() => {})
  }

  return <div className="pwa-install"><button className="quiet" type="button" onClick={install}
    aria-label="Установить Boxlane" title="Установить Boxlane"
    aria-expanded={!prompt ? instructions : undefined}><Icon name="download" /><span>Установить Boxlane</span></button>
    {instructions && <p role="status">В Safari откройте меню «Поделиться», выберите «На экран Домой» и нажмите «Добавить».</p>}
  </div>
}

export function OfflineStatus() {
  const [offline, setOffline] = useState(!navigator.onLine)
  useEffect(() => {
    const sync = () => setOffline(!navigator.onLine)
    window.addEventListener('online', sync)
    window.addEventListener('offline', sync)
    sync()
    return () => {
      window.removeEventListener('online', sync)
      window.removeEventListener('offline', sync)
    }
  }, [])
  return offline && <div className="pwa-offline" role="status">Нет интернета. Для сохранения изменений требуется подключение.</div>
}
