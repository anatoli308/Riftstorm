# Riftstorm account service. Built and started by docker-compose.yaml.
FROM python:3.13-slim

ENV PYTHONDONTWRITEBYTECODE=1 \
    PYTHONUNBUFFERED=1

WORKDIR /app

COPY requirements.txt .
RUN pip install --no-cache-dir -r requirements.txt

COPY riftstorm_auth ./riftstorm_auth

# The SQLite file lives in /data (a volume); the service never runs as root.
RUN useradd --system --uid 10001 --no-create-home riftstorm \
    && mkdir /data \
    && chown riftstorm:riftstorm /data
USER riftstorm

ENV RIFTSTORM_AUTH_DB=/data/riftstorm_accounts.sqlite3
VOLUME /data
EXPOSE 8010

CMD ["python", "-m", "riftstorm_auth"]
