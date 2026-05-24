CREATE TABLE IF NOT EXISTS reports.kafka_crm_raw
(
    payload String
)
ENGINE = Kafka
SETTINGS
    kafka_broker_list = 'kafka:29092',
    kafka_topic_list = 'bionicpro.public.telemetry',
    kafka_group_name = 'clickhouse-consumer-v2',
    kafka_format = 'LineAsString',
    kafka_num_consumers = 1;

CREATE TABLE IF NOT EXISTS reports.user_prosthesis_report_cdc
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
    updated_at       DateTime DEFAULT now()
)
ENGINE = ReplacingMergeTree(updated_at)
PARTITION BY toYYYYMM(report_date)
ORDER BY (user_id, report_date, prosthesis_id);

CREATE MATERIALIZED VIEW IF NOT EXISTS reports.mv_telemetry_to_report
TO reports.user_prosthesis_report_cdc
AS
SELECT
    JSONExtractString(payload, 'user_id')                       AS user_id,
    toDate(fromUnixTimestamp(
        toInt64(JSONExtractRaw(payload, 'event_date')) * 86400
    ))                                                           AS report_date,
    JSONExtractString(payload, 'prosthesis_id')                 AS prosthesis_id,
    ''                                                           AS prosthesis_model,
    toDate('1970-01-01')                                         AS purchase_date,
    JSONExtractFloat(payload, 'response_ms')                    AS avg_response_ms,
    1                                                            AS total_movements,
    toUInt32(JSONExtractBool(payload, 'is_charge_cycle') ? 1 : 0) AS battery_cycles,
    toUInt32(JSONExtractInt(payload, 'error_code') != 0 ? 1 : 0)  AS error_count,
    now()                                                        AS updated_at
FROM reports.kafka_crm_raw
WHERE JSONExtractString(payload, 'user_id') != '';
