CREATE DATABASE IF NOT EXISTS reports_mart;

CREATE TABLE IF NOT EXISTS reports_mart.prosthetic_reports_mart
(
    report_date Date,
    user_id String,
    username String,
    email String,
    prosthetic_id String,
    prosthetic_type String,
    total_usage_hours Float64,
    avg_signal_strength Float64,
    total_movements UInt32,
    movement_breakdown String,
    battery_cycles UInt32,
    last_calibration_date Date,
    sensor_config_version String,
    data_errors UInt32,
    crm_order_id String,
    crm_order_date Date,
    crm_warranty_end Date,
    crm_region String
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(report_date)
ORDER BY (user_id, report_date);

INSERT INTO reports_mart.prosthetic_reports_mart SELECT '2026-06-01', 'user1', 'user1', 'user1@example.com', 'PRO-001', 'Bionic Arm v3', 12.5, 0.87, 15420, '{"grip":5200,"lift":3800,"rotate":2900,"flex":3520}', 45, '2026-05-15', '3.2.1', 3, 'ORD-1001', '2026-01-15', '2027-01-15', 'Russia';
INSERT INTO reports_mart.prosthetic_reports_mart SELECT '2026-06-01', 'user2', 'user2', 'user2@example.com', 'PRO-002', 'Bionic Leg v2', 8.3, 0.72, 8900, '{"walk":4200,"stand":2500,"sit":1200,"stair":1000}', 28, '2026-04-20', '2.8.0', 7, 'ORD-1002', '2025-11-20', '2026-11-20', 'Russia';
INSERT INTO reports_mart.prosthetic_reports_mart SELECT '2026-06-01', 'prothetic1', 'prothetic1', 'prothetic1@example.com', 'PRO-003', 'Bionic Arm v3 Pro', 15.7, 0.94, 18700, '{"grip":6200,"lift":4500,"rotate":3500,"flex":4500}', 52, '2026-03-10', '3.2.1', 1, 'ORD-1003', '2026-02-10', '2027-02-10', 'Russia';
INSERT INTO reports_mart.prosthetic_reports_mart SELECT '2026-06-01', 'prothetic2', 'prothetic2', 'prothetic2@example.com', 'PRO-004', 'Bionic Hand v1', 6.1, 0.65, 4200, '{"grip":1800,"lift":900,"rotate":700,"flex":800}', 18, '2026-05-01', '1.5.0', 12, 'ORD-1004', '2026-04-01', '2027-04-01', 'Russia';
INSERT INTO reports_mart.prosthetic_reports_mart SELECT '2026-06-01', 'prothetic3', 'prothetic3', 'prothetic3@example.com', 'PRO-005', 'Bionic Arm v3', 10.2, 0.81, 12100, '{"grip":4100,"lift":3000,"rotate":2300,"flex":2700}', 35, '2026-02-28', '3.2.1', 5, 'ORD-1005', '2025-12-28', '2026-12-28', 'Kazakhstan';
INSERT INTO reports_mart.prosthetic_reports_mart SELECT '2026-06-02', 'user1', 'user1', 'user1@example.com', 'PRO-001', 'Bionic Arm v3', 14.1, 0.89, 16200, '{"grip":5400,"lift":4000,"rotate":3100,"flex":3700}', 47, '2026-05-15', '3.2.1', 2, 'ORD-1001', '2026-01-15', '2027-01-15', 'Russia';
INSERT INTO reports_mart.prosthetic_reports_mart SELECT '2026-06-02', 'prothetic1', 'prothetic1', 'prothetic1@example.com', 'PRO-003', 'Bionic Arm v3 Pro', 16.8, 0.96, 20100, '{"grip":6700,"lift":4900,"rotate":3800,"flex":4700}', 55, '2026-03-10', '3.2.1', 0, 'ORD-1003', '2026-02-10', '2027-02-10', 'Russia';
INSERT INTO reports_mart.prosthetic_reports_mart SELECT '2026-06-02', 'john.doe', 'john.doe', 'john.doe@foreign.example.com', 'PRO-006', 'Bionic Arm v3', 9.8, 0.79, 11300, '{"grip":3800,"lift":2800,"rotate":2100,"flex":2600}', 32, '2026-04-05', '3.1.0', 4, 'ORD-1006', '2026-03-05', '2027-03-05', 'Kazakhstan';
