/**
 * Lighthouse CI (plan-008 T45). Audits the public `/dev/home` landing so no auth
 * cookie is required in CI; scores still reflect PWA + accessibility baselines.
 *
 * Thresholds mirror `features.md`: PWA-minded bar + WCAG-heavy accessibility.
 * Performance is softer on a cold `vite preview` bundle — warn, not fail.
 */
module.exports = {
  ci: {
    collect: {
      startServerCommand: 'npm run preview:e2e',
      startServerReadyPattern: '4173',
      url: ['http://127.0.0.1:4173/dev/home'],
      numberOfRuns: 1,
      settings: {
        preset: 'desktop',
      },
    },
    assert: {
      assertions: {
        'categories:pwa': ['error', { minScore: 0.9 }],
        'categories:accessibility': ['error', { minScore: 0.95 }],
        'categories:performance': ['warn', { minScore: 0.8 }],
        'categories:best-practices': ['warn', { minScore: 0.9 }],
      },
    },
    upload: {
      target: 'temporary-public-storage',
    },
  },
}
