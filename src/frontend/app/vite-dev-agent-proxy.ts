/**
 * Dev-only: POST /api/v1/conversations/:id/messages is implemented by the Python
 * agent (SSE), not the .NET API — same split as Traefik in docker-compose.
 */
import http from 'node:http'
import type { Plugin } from 'vite'

const MESSAGE_PATH =
  /^\/api\/v1\/conversations\/[0-9a-fA-F-]{36}\/messages(?:\/)?(?:\?.*)?$/

export function violetDevAgentSseProxy(agentPort: number): Plugin {
  return {
    name: 'violet-dev-agent-sse',
    enforce: 'pre',
    configureServer(server) {
      server.middlewares.use((req, res, next) => {
        if (req.method !== 'POST') {
          next()
          return
        }
        const pathOnly = (req.url ?? '').split('?')[0]
        if (!MESSAGE_PATH.test(pathOnly)) {
          next()
          return
        }

        const proxyReq = http.request(
          {
            hostname: '127.0.0.1',
            port: agentPort,
            path: req.url,
            method: req.method,
            headers: { ...req.headers, host: `127.0.0.1:${agentPort}` },
          },
          (proxyRes) => {
            res.writeHead(proxyRes.statusCode ?? 502, proxyRes.headers)
            proxyRes.pipe(res)
          },
        )
        proxyReq.on('error', () => {
          if (!res.headersSent) {
            res.statusCode = 502
            res.setHeader('Content-Type', 'text/plain; charset=utf-8')
            res.end(
              `Agent proxy failed (is uvicorn on :${agentPort}? POST ${req.url}).\n`,
            )
          }
        })
        req.pipe(proxyReq)
      })
    },
  }
}
