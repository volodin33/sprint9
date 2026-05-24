CREATE TABLE IF NOT EXISTS customers (
    user_id       TEXT PRIMARY KEY,
    full_name     TEXT NOT NULL,
    email         TEXT NOT NULL UNIQUE,
    created_at    TIMESTAMP DEFAULT now()
);

CREATE TABLE IF NOT EXISTS prostheses (
    prosthesis_id    TEXT PRIMARY KEY,
    user_id          TEXT NOT NULL REFERENCES customers(user_id),
    prosthesis_model TEXT NOT NULL,
    purchase_date    DATE NOT NULL
);

CREATE TABLE IF NOT EXISTS telemetry (
    id              BIGSERIAL PRIMARY KEY,
    user_id         TEXT NOT NULL,
    prosthesis_id   TEXT NOT NULL,
    event_date      DATE NOT NULL,
    response_ms     FLOAT NOT NULL,
    is_charge_cycle BOOLEAN NOT NULL DEFAULT FALSE,
    error_code      INT NOT NULL DEFAULT 0,
    recorded_at     TIMESTAMP DEFAULT now()
);

CREATE INDEX IF NOT EXISTS telemetry_user_date ON telemetry(user_id, event_date);

INSERT INTO customers (user_id, full_name, email) VALUES
    ('user-001', 'Иван Петров',   'ivan@example.com'),
    ('user-002', 'Мария Сидорова','maria@example.com')
ON CONFLICT DO NOTHING;

INSERT INTO prostheses (prosthesis_id, user_id, prosthesis_model, purchase_date) VALUES
    ('pros-001', 'user-001', 'BionicPRO X1', '2023-06-01'),
    ('pros-002', 'user-002', 'BionicPRO X2', '2023-09-15')
ON CONFLICT DO NOTHING;

INSERT INTO telemetry (user_id, prosthesis_id, event_date, response_ms, is_charge_cycle, error_code)
SELECT
    'user-001',
    'pros-001',
    (CURRENT_DATE - (n || ' days')::interval)::date,
    85 + random() * 30,
    (random() < 0.1),
    CASE WHEN random() < 0.05 THEN 1 ELSE 0 END
FROM generate_series(1, 60) AS n
ON CONFLICT DO NOTHING;

INSERT INTO telemetry (user_id, prosthesis_id, event_date, response_ms, is_charge_cycle, error_code)
SELECT
    'user-002',
    'pros-002',
    (CURRENT_DATE - (n || ' days')::interval)::date,
    90 + random() * 25,
    (random() < 0.12),
    CASE WHEN random() < 0.03 THEN 2 ELSE 0 END
FROM generate_series(1, 60) AS n
ON CONFLICT DO NOTHING;

CREATE USER debezium WITH REPLICATION LOGIN SUPERUSER PASSWORD 'debezium_password';
GRANT SELECT ON ALL TABLES IN SCHEMA public TO debezium;
ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT SELECT ON TABLES TO debezium;
GRANT CONNECT ON DATABASE bionicpro TO debezium;
