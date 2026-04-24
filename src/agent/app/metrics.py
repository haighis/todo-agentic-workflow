"""Prometheus metric registration.

Histograms use buckets tuned for sub-second first-token measurement and
for full-turn latency sitting under five seconds (per ADR cost/latency
budgets).
"""

from __future__ import annotations

from prometheus_client import Counter, Histogram

LLM_FIRST_TOKEN_SECONDS = Histogram(
    "llm_first_token_seconds",
    "Seconds between turn start and the first streamed token from the LLM.",
    buckets=(0.1, 0.25, 0.5, 0.75, 1.0, 1.25, 1.5, 2.0, 3.0, 5.0, 10.0),
)

LLM_TOTAL_SECONDS = Histogram(
    "llm_total_seconds",
    "Seconds for a complete turn from request to final assistant message.",
    buckets=(0.5, 1.0, 2.0, 3.0, 5.0, 7.5, 10.0, 15.0, 30.0, 60.0),
)

LLM_INPUT_TOKENS_TOTAL = Counter(
    "llm_input_tokens_total",
    "Cumulative input tokens charged across all turns.",
)

LLM_OUTPUT_TOKENS_TOTAL = Counter(
    "llm_output_tokens_total",
    "Cumulative output tokens emitted across all turns.",
)

LLM_COST_USD_TOTAL = Counter(
    "llm_cost_usd_total",
    "Cumulative USD cost reported by the upstream provider.",
)

TOOL_CALLS_TOTAL = Counter(
    "tool_calls_total",
    "Number of tool invocations.",
    labelnames=("name",),
)

TOOL_ERRORS_TOTAL = Counter(
    "tool_errors_total",
    "Number of tool invocations that surfaced an error to the model.",
    labelnames=("name", "code"),
)


__all__ = [
    "LLM_COST_USD_TOTAL",
    "LLM_FIRST_TOKEN_SECONDS",
    "LLM_INPUT_TOKENS_TOTAL",
    "LLM_OUTPUT_TOKENS_TOTAL",
    "LLM_TOTAL_SECONDS",
    "TOOL_CALLS_TOTAL",
    "TOOL_ERRORS_TOTAL",
]
