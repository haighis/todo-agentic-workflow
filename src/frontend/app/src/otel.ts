// OpenTelemetry Web SDK bootstrap (Phase 5, Sprint 1).
//
// Loaded at the very top of `main.ts` so the FetchInstrumentation is in
// place before any application code issues requests. In deployed stacks,
// `/otel/v1/traces` is usually Traefik-proxied to a collector. Plain
// `vite` dev has no such proxy, so the default browser exporter would
// target `http://localhost:5173/otel/...` and 404. Opt in with
// `VITE_OTEL_IN_DEV=1` and add a matching local collector / proxy, or
// set `VITE_OTEL_ENDPOINT` to an absolute URL.

import { ZoneContextManager } from '@opentelemetry/context-zone'
import { OTLPTraceExporter } from '@opentelemetry/exporter-trace-otlp-http'
import { FetchInstrumentation } from '@opentelemetry/instrumentation-fetch'
import { resourceFromAttributes } from '@opentelemetry/resources'
import { BatchSpanProcessor, WebTracerProvider } from '@opentelemetry/sdk-trace-web'
import { ATTR_SERVICE_NAME } from '@opentelemetry/semantic-conventions'

const meta = typeof import.meta !== 'undefined' ? (import.meta as ImportMeta) : undefined
const devOtel = meta?.env?.VITE_OTEL_IN_DEV === '1'
const skipOtel = meta?.env?.DEV === true && !devOtel

export const tracerProvider: WebTracerProvider | null = (() => {
  if (skipOtel) {
    return null
  }

  const endpointBase = meta?.env?.VITE_OTEL_ENDPOINT || '/otel'

  const exporter = new OTLPTraceExporter({
    url: `${endpointBase}/v1/traces`,
  })

  const provider = new WebTracerProvider({
    resource: resourceFromAttributes({
      [ATTR_SERVICE_NAME]: 'violet-web',
    }),
    spanProcessors: [new BatchSpanProcessor(exporter)],
  })

  provider.register({
    contextManager: new ZoneContextManager(),
  })

  new FetchInstrumentation({
    propagateTraceHeaderCorsUrls: [/.*/],
    clearTimingResources: true,
  }).setTracerProvider(provider)

  return provider
})()
