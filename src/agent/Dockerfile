# syntax=docker/dockerfile:1.7

# -------- Stage 1: build venv with uv --------
FROM python:3.14-slim AS builder

ENV PIP_DISABLE_PIP_VERSION_CHECK=1 \
    PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

RUN pip install --no-cache-dir uv

WORKDIR /app

COPY pyproject.toml uv.lock ./

RUN uv sync --frozen --no-dev

# -------- Stage 2: slim runtime --------
FROM python:3.14-slim AS runtime

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1 \
    PATH="/app/.venv/bin:${PATH}"

RUN groupadd --system agent && useradd --system --gid agent --home /app agent

WORKDIR /app

COPY --from=builder /app/.venv /app/.venv
COPY app/ /app/app/
COPY vendor/ /app/vendor/

RUN chown -R agent:agent /app

EXPOSE 8080

USER agent

ENTRYPOINT ["/app/.venv/bin/uvicorn", "app.main:app", "--host", "0.0.0.0", "--port", "8080"]
