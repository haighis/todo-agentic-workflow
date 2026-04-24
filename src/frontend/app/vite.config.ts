import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import { VitePWA } from 'vite-plugin-pwa'

import { violetDevAgentSseProxy } from './vite-dev-agent-proxy'

const agentDevPort = Number(process.env.VIOLET_AGENT_PORT ?? process.env.AGENT_PORT ?? '8090')

// https://vite.dev/config/
export default defineConfig({
  // Same-origin dev: browser talks to :5173 only; these paths forward to the API
  // so session cookies and OAuth callbacks stay on one origin (see README / env.ts).
  server: {
    proxy: {
      // 127.0.0.1 avoids Windows resolving `localhost` to ::1 when Kestrel binds IPv4 only.
      '/api': { target: 'http://127.0.0.1:5080', changeOrigin: false },
      '/auth': { target: 'http://127.0.0.1:5080', changeOrigin: false },
      '/signin-auth0': { target: 'http://127.0.0.1:5080', changeOrigin: false },
      '/internal': { target: 'http://127.0.0.1:5080', changeOrigin: false },
    },
  },
  plugins: [
    violetDevAgentSseProxy(agentDevPort),
    vue(),
    VitePWA({
      registerType: 'autoUpdate',
      injectRegister: 'auto',
      includeAssets: ['favicon.svg'],
      manifest: {
        name: 'Violet',
        short_name: 'Violet',
        description: 'A personal task manager that talks with you.',
        theme_color: '#7c3aed',
        background_color: '#faf8f4',
        display: 'standalone',
        start_url: '/',
        icons: [
          { src: 'pwa-192x192.png', sizes: '192x192', type: 'image/png' },
          { src: 'pwa-512x512.png', sizes: '512x512', type: 'image/png' },
          {
            src: 'pwa-512x512.png',
            sizes: '512x512',
            type: 'image/png',
            purpose: 'any maskable',
          },
        ],
      },
      // Offline mutations are disabled per ADR-003 — just precache the shell.
      workbox: { runtimeCaching: [] },
    }),
  ],
})
