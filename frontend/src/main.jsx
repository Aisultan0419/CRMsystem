import React from 'react'
import { createRoot } from 'react-dom/client'
import './index.css'
import App from './App.jsx'
import { OfflineStatus } from './Pwa.jsx'

createRoot(document.getElementById('root')).render(
  <React.StrictMode>
    <App />
    <OfflineStatus />
  </React.StrictMode>,
)

if (import.meta.env.PROD && 'serviceWorker' in navigator) {
  navigator.serviceWorker.register('/sw.js', { updateViaCache: 'none' })
    .catch(error => console.warn('Boxlane: service worker registration failed', error))
}
