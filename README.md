# BionicPRO — Архитектура системы отчётности по бионическим протезам

Система сбора, обработки и отображения отчётов по телеметрии бионических протезов с разграничением доступа и кешированием через S3 + CDN.

---

## Содержание

- [Архитектура](#архитектура)
- [Состав сервисов](#состав-сервисов)
- [Запуск](#запуск)
- [Task 1: Идентификация и аутентификация](#task-1-идентификация-и-аутентификация)
- [Task 2: Витрина данных и ETL](#task-2-витрина-данных-и-etl)
- [Task 3: S3-хранилище и CDN](#task-3-s3-хранилище-и-cdn)
- [Task 4: Change Data Capture (CDC)](#task-4-change-data-capture-cdc)
- [Port mapping](#port-mapping)

---

## Архитектура

[C4 модель](BionicPRO_C4_model.drawio.xml)

Система построена по микросервисной архитектуре. Данные поступают из CRM PostgreSQL через Debezium CDC в Kafka, обогащаются телеметрией от Airflow и попадают в ClickHouse-витрину. API-сервис отдаёт отчёты через S3-кеш и CDN.

**Ключевые технологии**: .NET 8, FastAPI, ClickHouse, Kafka, Debezium, Minio S3, Airflow, Keycloak, PostgreSQL, React.

---

## Состав сервисов

| Сервис | Технология | Порт | Назначение |
|--------|-----------|------|-----------|
| `keycloak` | Keycloak 21.1 | 8080 | Identity Provider (OIDC) |
| `keycloak_db` | PostgreSQL 14 | 5433 | БД Keycloak |
| `openldap` | OpenLDAP | 389 | LDAP для сотрудников загранучреждений |
| `bionicpro-auth` | ASP.NET Core 8 | 5000 | Аутентификация (PKCE, Yandex ID, сессии) |
| `reports-api` | FastAPI (Python) | 8000 | API отчётов |
| `clickhouse` | ClickHouse 24.3 | 8123 | OLAP-витрина |
| `minio` | Minio S3 | 9000 | Объектное хранилище отчётов |
| `nginx-cdn` | Nginx | 8081 | Reverse proxy с кешированием (эмуляция CDN) |
| `crm-db` | PostgreSQL 14 | 5434 | CRM (источник данных, WAL logical replication) |
| `kafka` | Kafka 7.6.0 | 9092 | Брокер сообщений для CDC |
| `zookeeper` | ZooKeeper 7.6.0 | 2181 | Координация Kafka |
| `debezium-connect` | Debezium 2.5 | 8083 | CDC-коннектор |
| `airflow` | Airflow 2.8.0 | 8085 | ETL (телеметрия + инвалидация кеша) |
| `frontend` | React + Nginx | 3000 | SPA |

---

## Запуск

```bash
docker compose up --build -d
```

После первого запуска дождаться инициализации всех сервисов (1-2 минуты). Проверить статус:

```bash
docker compose ps
```

### Пользователи для входа

| Логин | Пароль | Тип |
|-------|--------|-----|
| `user1` | `user1` | Внутренний (Keycloak) |
| `prothetic1` | `prothetic1` | Внутренний (Keycloak) |
| `john.doe` | `password` | LDAP (загранучреждение) |

### Доступ к интерфейсам

| Интерфейс | URL |
|-----------|-----|
| Frontend | http://localhost:3000 |
| Airflow | http://localhost:8085 (admin/admin) |
| Minio Console | http://localhost:9001 (minioadmin/minioadmin) |
| Keycloak Admin | http://localhost:8080 (admin/admin) |

---

## Task 1: Идентификация и аутентификация

- **Keycloak** — Identity Provider (realm `reports-realm`)
  - Публичный клиент `reports-frontend` (PKCE S256)
  - Bearer-only клиент `reports-api`
  - LDAP-федерация для сотрудников загранучреждений
- **bionicpro-auth** — .NET 8 сервис:
  - Сессионная аутентификация через cookie `bionicpro.session`
  - Вход через Keycloak (OIDC) и Yandex ID (OAuth 2.0)
  - Валидация сессии для API-сервисов
- **Frontend** — React SPA:
  - Выбор способа входа (BionicPRO / Yandex)
  - Отображение отчётов с CDN-ссылками на скачивание

---

## Task 2: Витрина данных и ETL

- **ClickHouse** (`clickhouse/init/01_mart_schema.sql`):
  - Таблица `prosthetic_reports_mart` — витрина отчётов (MergeTree, партиционирование по месяцам)
  - Seed-данные для демонстрации
- **ClickHouse CDC schema** (`clickhouse/init/02_cdc_schema.sql`):
  - `customers_cdc`, `orders_cdc` — CDC-таблицы (ReplacingMergeTree)
  - `sensor_telemetry` — телеметрия
  - `reports_mart_mv` — MaterializedView: объединяет телеметрию + CDC
- **Airflow DAG** (`airflow/dags/report_etl_dag.py`):
  - `generate_telemetry` — генерация синтетической телеметрии
  - `invalidate_s3_cache` — инвалидация устаревших отчётов в S3

---

## Task 3: S3-хранилище и CDN

- **Minio** — S3-совместимое объектное хранилище
  - Бакет `reports-bucket` с анонимным чтением
  - Ключ: `{username}/{report_date}.json`
- **Nginx CDN** (`nginx-cdn/nginx.conf`):
  - Reverse proxy: `http://localhost:8081/reports/*` → Minio
  - Кеш: 10MB keys, 1GB max, 48h inactive TTL
  - `proxy_cache_valid 200 24h`, stale-кеш при ошибках
  - `X-Cache-Status: HIT/MISS`
- **Reports API** (`reports-api/main.py`):
  1. Проверяет наличие отчёта в S3 (`stat_object`)
  2. Если есть — возвращает CDN-ссылку
  3. Если нет — генерирует, сохраняет в S3 и возвращает CDN-ссылку

---

## Task 4: Change Data Capture (CDC)

- **CRM PostgreSQL** — WAL logical replication (`wal_level=logical`)
- **Debezium** — коннектор `PostgresConnector` для таблиц `customers`, `orders`
  - `plugin.name: pgoutput`, `snapshot.mode: initial`
  - Топики: `crm.public.customers`, `crm.public.orders`
- **Kafka** — брокер для CDC-событий
- **ClickHouse KafkaEngine** — потребление топиков через `JSONAsString`
- **MaterializedView**:
  - `kafka_customers_mv` / `kafka_orders_mv` — парсинг Debezium-сообщений в CDC-таблицы
  - `reports_mart_mv` — объединение телеметрии и CDC в витрину

### Pipeline данных

```
CRM PostgreSQL → Debezium → Kafka → ClickHouse KafkaEngine → CDC tables
                                                                    ↓
Airflow (telemetry) → sensor_telemetry → MV → prosthetic_reports_mart
                                              ↓
                                        Reports API → S3 (Minio) → Nginx CDN → Frontend
```

---

## Port mapping

| Порт (хост) | Сервис |
|-------------|--------|
| 3000 | Frontend (React + Nginx) |
| 389 | OpenLDAP |
| 5000 | bionicpro-auth |
| 5433 | Keycloak DB (PostgreSQL) |
| 5434 | CRM DB (PostgreSQL) |
| 8000 | Reports API (FastAPI) |
| 8080 | Keycloak |
| 8081 | Nginx CDN |
| 8083 | Debezium Connect |
| 8085 | Airflow Webserver |
| 8123 | ClickHouse HTTP |
| 9000 | Minio S3 API |
| 9001 | Minio Console |
| 9092 | Kafka |
| 2181 | ZooKeeper |
