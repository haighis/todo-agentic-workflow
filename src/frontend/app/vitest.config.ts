import { defineConfig } from 'vitest/config'
import vue from '@vitejs/plugin-vue'

// Kept separate from vite.config.ts so `vue-tsc` doesn't choke on the `test` key
// when type-checking the Vite config.
export default defineConfig({
  plugins: [vue()],
  test: {
    environment: 'jsdom',
    globals: true,
    include: ['src/**/*.{test,spec}.ts', 'tests/compliance/**/*.test.ts'],
  },
})
