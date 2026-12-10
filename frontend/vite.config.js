import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'
import tailwindcss from '@tailwindcss/vite'

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd(), '')
  const apiUrl = env.VITE_API_URL?.trim()
  let target
  try {
    target = new URL(apiUrl)
  } catch {
    // The API client displays a configuration error for an invalid URL.
  }

  return {
    plugins: [react(), tailwindcss()],
    server: {
      proxy: target ? {
        '/__crm_api': {
          target: apiUrl.replace(/\/+$/, ''),
          changeOrigin: true,
          secure: !['localhost', '127.0.0.1', '[::1]'].includes(target.hostname),
          rewrite: path => path.replace(/^\/__crm_api/, ''),
          configure(proxy) {
            proxy.on('proxyRes', (response, request) => {
              // The development proxy terminates the browser's cookie connection.
              // Local HTTP needs a cookie without Secure, while HTTPS keeps it.
              if (!request.socket.encrypted && response.headers['set-cookie']) {
                response.headers['set-cookie'] = response.headers['set-cookie']
                  .map(cookie => cookie.replace(/;\s*Secure\b/gi, ''))
              }
            })
          },
        },
      } : undefined,
    },
  }
})
