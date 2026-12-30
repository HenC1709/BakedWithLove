import { defineConfig, loadEnv } from 'vite'
import react from '@vitejs/plugin-react'

export default defineConfig(({ mode }) => {
  const tls = loadEnv(mode, '.', 'BWL_DEV_').BWL_DEV_TLS
  return {
    plugins: [react(), Boolean(tls) && {
      name: 'bwl-private-cookies',
      configureServer(server) {
        server.middlewares.use((request, _response, next) => {
          const { url, headers } = request as { url?: string; headers: { cookie?: string } }
          if (!url?.startsWith('/api/')) delete headers.cookie
          next()
        })
      },
    }],
    server: {
      host: '127.0.0.1',
      port: tls ? 5443 : 5173,
      strictPort: true,
      https: tls ? { cert: `${tls}/localhost.crt`, key: `${tls}/localhost.key` } : undefined,
      cors: tls ? false : undefined,
      proxy: {
        '/api': tls ? {
          target: 'https://127.0.0.1:5444',
          secure: true,
          bypass: request => {
            const url = request.url ?? ''
            if (request.method === 'GET' && /^\/api\/menu\/?(\?|$)/.test(url)) return
            return /^\/api\/(health|auth\/(antiforgery|login|session|logout))\/?(\?|$)/.test(url)
              ? undefined : false
          },
        } : 'http://127.0.0.1:5080',
      },
    },
  }
})
