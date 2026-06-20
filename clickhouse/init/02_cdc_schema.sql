-- ==========================================
-- Task 4: CDC via Debezium + KafkaEngine + MaterializedView
-- ==========================================

-- ==========================================
-- CDC Target Tables (populated by Debezium → Kafka → KafkaEngine → MV)
-- ==========================================

CREATE TABLE IF NOT EXISTS reports_mart.customers_cdc
(
    customer_id String,
    user_id String,
    username String,
    email String,
    prosthetic_id String,
    prosthetic_type String,
    region String,
    cdc_op String,
    cdc_ts DateTime
)
ENGINE = ReplacingMergeTree(cdc_ts)
ORDER BY (user_id);

CREATE TABLE IF NOT EXISTS reports_mart.orders_cdc
(
    order_id String,
    customer_id String,
    user_id String,
    order_date Date,
    warranty_end Date,
    amount Float64,
    cdc_op String,
    cdc_ts DateTime
)
ENGINE = ReplacingMergeTree(cdc_ts)
ORDER BY (customer_id, order_id);

-- ==========================================
-- KafkaEngine Tables (consume Debezium CDC topics)
-- ==========================================

CREATE TABLE IF NOT EXISTS reports_mart.kafka_customers
(
    raw String
)
ENGINE = Kafka('kafka:9092', 'crm.public.customers', 'clickhouse_cdc_group', 'JSONAsString')
SETTINGS kafka_thread_per_consumer = 0, kafka_num_consumers = 1;

CREATE TABLE IF NOT EXISTS reports_mart.kafka_orders
(
    raw String
)
ENGINE = Kafka('kafka:9092', 'crm.public.orders', 'clickhouse_cdc_group', 'JSONAsString')
SETTINGS kafka_thread_per_consumer = 0, kafka_num_consumers = 1;

-- ==========================================
-- MaterializedViews: KafkaEngine → CDC Target Tables
-- ==========================================

CREATE MATERIALIZED VIEW IF NOT EXISTS reports_mart.kafka_customers_mv
TO reports_mart.customers_cdc
AS SELECT
    JSONExtractString(raw, 'after', 'customer_id') AS customer_id,
    JSONExtractString(raw, 'after', 'user_id') AS user_id,
    JSONExtractString(raw, 'after', 'username') AS username,
    JSONExtractString(raw, 'after', 'email') AS email,
    JSONExtractString(raw, 'after', 'prosthetic_id') AS prosthetic_id,
    JSONExtractString(raw, 'after', 'prosthetic_type') AS prosthetic_type,
    JSONExtractString(raw, 'after', 'region') AS region,
    JSONExtractString(raw, 'op') AS cdc_op,
    toDateTime(toInt64(JSONExtractFloat(raw, 'ts_ms')) / 1000) AS cdc_ts
FROM reports_mart.kafka_customers
WHERE JSONExtractString(raw, 'op') != 'd';

CREATE MATERIALIZED VIEW IF NOT EXISTS reports_mart.kafka_orders_mv
TO reports_mart.orders_cdc
AS SELECT
    JSONExtractString(raw, 'after', 'order_id') AS order_id,
    JSONExtractString(raw, 'after', 'customer_id') AS customer_id,
    JSONExtractString(raw, 'after', 'user_id') AS user_id,
    toDate(JSONExtractString(raw, 'after', 'order_date')) AS order_date,
    toDate(JSONExtractString(raw, 'after', 'warranty_end')) AS warranty_end,
    JSONExtractFloat(raw, 'after', 'amount') AS amount,
    JSONExtractString(raw, 'op') AS cdc_op,
    toDateTime(toInt64(JSONExtractFloat(raw, 'ts_ms')) / 1000) AS cdc_ts
FROM reports_mart.kafka_orders
WHERE JSONExtractString(raw, 'op') != 'd';

-- ==========================================
-- Sensor Telemetry Table (populated by Airflow DAG)
-- ==========================================

CREATE TABLE IF NOT EXISTS reports_mart.sensor_telemetry
(
    report_date Date,
    user_id String,
    total_usage_hours Float64,
    avg_signal_strength Float64,
    total_movements UInt32,
    movement_breakdown String,
    battery_cycles UInt32,
    last_calibration_date Date,
    sensor_config_version String,
    data_errors UInt32
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(report_date)
ORDER BY (user_id, report_date);

-- ==========================================
-- MaterializedView: Sensor Telemetry + CDC → Reports Mart
-- Автоматически строит витрину при вставке телеметрии
-- ==========================================

CREATE MATERIALIZED VIEW IF NOT EXISTS reports_mart.reports_mart_mv
TO reports_mart.prosthetic_reports_mart
AS SELECT
    t.report_date AS report_date,
    t.user_id AS user_id,
    coalesce(c.username, '') AS username,
    coalesce(c.email, '') AS email,
    coalesce(c.prosthetic_id, '') AS prosthetic_id,
    coalesce(c.prosthetic_type, '') AS prosthetic_type,
    t.total_usage_hours AS total_usage_hours,
    t.avg_signal_strength AS avg_signal_strength,
    t.total_movements AS total_movements,
    t.movement_breakdown AS movement_breakdown,
    t.battery_cycles AS battery_cycles,
    t.last_calibration_date AS last_calibration_date,
    t.sensor_config_version AS sensor_config_version,
    t.data_errors AS data_errors,
    coalesce(o.order_id, '') AS crm_order_id,
    coalesce(o.order_date, toDate('1970-01-01')) AS crm_order_date,
    coalesce(o.warranty_end, toDate('1970-01-01')) AS crm_warranty_end,
    coalesce(c.region, '') AS crm_region
FROM reports_mart.sensor_telemetry AS t
LEFT JOIN reports_mart.customers_cdc AS c ON t.user_id = c.user_id
LEFT JOIN reports_mart.orders_cdc AS o ON t.user_id = o.user_id;
