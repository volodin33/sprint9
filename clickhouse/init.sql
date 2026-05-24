CREATE DATABASE IF NOT EXISTS reports;

CREATE TABLE IF NOT EXISTS reports.user_prosthesis_report
(
    user_id          String,
    report_date      Date,
    prosthesis_id    String,
    prosthesis_model String,
    purchase_date    Date,
    avg_response_ms  Float64,
    total_movements  UInt64,
    battery_cycles   UInt32,
    error_count      UInt32,
    etl_updated_at   DateTime DEFAULT now()
)
ENGINE = MergeTree()
PARTITION BY toYYYYMM(report_date)
ORDER BY (user_id, report_date)
SETTINGS index_granularity = 8192;

CREATE TABLE IF NOT EXISTS reports.etl_runs
(
    run_id        String,
    started_at    DateTime,
    finished_at   DateTime,
    processed_date Date,
    status        String,
    rows_loaded   UInt64 DEFAULT 0
)
ENGINE = MergeTree()
ORDER BY (finished_at, processed_date);
