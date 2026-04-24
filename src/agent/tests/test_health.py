"""Smoke tests for the Sprint 0 agent sidecar scaffold."""

from __future__ import annotations

from fastapi.testclient import TestClient

from app.main import app


def test_health_returns_ok() -> None:
    with TestClient(app) as client:
        response = client.get("/health")
    assert response.status_code == 200
    assert response.json() == {"status": "ok"}


def test_metrics_returns_prometheus_payload() -> None:
    with TestClient(app) as client:
        response = client.get("/metrics")
    assert response.status_code == 200
    body = response.text
    # Default registry always emits at least one metric line (e.g. python_info).
    metric_lines = [
        line for line in body.splitlines() if line and not line.startswith("#")
    ]
    assert metric_lines, f"expected at least one metric line, got body: {body!r}"
