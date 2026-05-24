from __future__ import annotations

import uuid
import logging
from datetime import datetime, timedelta, date

from airflow import DAG
from airflow.operators.python import PythonOperator
from airflow.models import Variable

log = logging.getLogger(__name__)

DEFAULT_ARGS = {
    "owner": "bionicpro",
    "depends_on_past": False,
    "retries": 1,
    "retry_delay": timedelta(minutes=5),
}


def _get_pg_conn():
    import psycopg2
    import os
    dsn = os.environ.get(
        "POSTGRES_CONN",
        "postgresql+psycopg2://bionicpro:bionicpro_password@postgres:5432/bionicpro",
    )
    dsn = dsn.replace("postgresql+psycopg2://", "postgresql://")
    return psycopg2.connect(dsn)


def _get_ch_client():
    import clickhouse_connect
    import os
    host = os.environ.get("CLICKHOUSE_HOST", "clickhouse")
    port = int(os.environ.get("CLICKHOUSE_PORT", "8123"))
    db = os.environ.get("CLICKHOUSE_DB", "reports")
    return clickhouse_connect.get_client(host=host, port=port, database=db)


def extract_from_crm(ti, **context):
    target_date: date = context["data_interval_start"].date()
    log.info("Extracting CRM data for %s", target_date)

    with _get_pg_conn() as conn:
        with conn.cursor() as cur:
            cur.execute(
                """
                SELECT
                    t.user_id,
                    t.event_date,
                    p.prosthesis_id,
                    p.prosthesis_model,
                    p.purchase_date,
                    t.response_ms,
                    t.is_charge_cycle,
                    t.error_code
                FROM telemetry t
                JOIN prostheses p
                    ON t.prosthesis_id = p.prosthesis_id
                WHERE t.event_date = %s
                ORDER BY t.user_id, t.event_date
                """,
                (target_date,),
            )
            rows = cur.fetchall()

    log.info("Extracted %d raw rows from CRM for %s", len(rows), target_date)
    ti.xcom_push(key="raw_rows", value=[list(r) for r in rows])
    ti.xcom_push(key="target_date", value=str(target_date))


def transform(ti, **_):
    raw_rows = ti.xcom_pull(key="raw_rows", task_ids="extract_from_crm")
    target_date = ti.xcom_pull(key="target_date", task_ids="extract_from_crm")

    if not raw_rows:
        log.warning("No raw rows to transform for %s", target_date)
        ti.xcom_push(key="aggregated", value=[])
        return

    from collections import defaultdict

    groups: dict[tuple, dict] = defaultdict(lambda: {
        "prosthesis_model": "",
        "purchase_date": "",
        "response_ms_sum": 0.0,
        "count": 0,
        "battery_cycles": 0,
        "error_count": 0,
    })

    for user_id, event_date, prosthesis_id, prosthesis_model, purchase_date, response_ms, is_charge_cycle, error_code in raw_rows:
        key = (user_id, str(event_date), prosthesis_id)
        g = groups[key]
        g["prosthesis_model"] = prosthesis_model
        g["purchase_date"] = str(purchase_date)
        g["response_ms_sum"] += float(response_ms)
        g["count"] += 1
        g["battery_cycles"] += 1 if is_charge_cycle else 0
        g["error_count"] += 1 if error_code != 0 else 0

    aggregated = []
    for (user_id, event_date, prosthesis_id), g in groups.items():
        avg_ms = g["response_ms_sum"] / g["count"] if g["count"] > 0 else 0.0
        aggregated.append({
            "user_id": user_id,
            "report_date": event_date,
            "prosthesis_id": prosthesis_id,
            "prosthesis_model": g["prosthesis_model"],
            "purchase_date": g["purchase_date"],
            "avg_response_ms": round(avg_ms, 2),
            "total_movements": g["count"],
            "battery_cycles": g["battery_cycles"],
            "error_count": g["error_count"],
        })

    log.info("Transformed into %d aggregated rows", len(aggregated))
    ti.xcom_push(key="aggregated", value=aggregated)
    ti.xcom_push(key="target_date", value=target_date)


def load_to_clickhouse(ti, **_):
    aggregated = ti.xcom_pull(key="aggregated", task_ids="transform")
    target_date = ti.xcom_pull(key="target_date", task_ids="transform")

    if not aggregated:
        log.warning("Nothing to load for %s", target_date)
        ti.xcom_push(key="rows_loaded", value=0)
        return

    client = _get_ch_client()

    client.command(
        f"ALTER TABLE reports.user_prosthesis_report DELETE WHERE report_date = toDate('{target_date}')"
    )

    from datetime import date as date_type
    now = datetime.utcnow()
    rows = [
        [
            r["user_id"],
            date_type.fromisoformat(r["report_date"]),
            r["prosthesis_id"],
            r["prosthesis_model"],
            date_type.fromisoformat(r["purchase_date"]),
            r["avg_response_ms"],
            r["total_movements"],
            r["battery_cycles"],
            r["error_count"],
            now,
        ]
        for r in aggregated
    ]

    client.insert(
        "reports.user_prosthesis_report",
        rows,
        column_names=[
            "user_id", "report_date", "prosthesis_id", "prosthesis_model",
            "purchase_date", "avg_response_ms", "total_movements",
            "battery_cycles", "error_count", "etl_updated_at",
        ],
    )

    log.info("Loaded %d rows into ClickHouse for %s", len(rows), target_date)
    ti.xcom_push(key="rows_loaded", value=len(rows))


def validate(ti, **_):
    rows_loaded = ti.xcom_pull(key="rows_loaded", task_ids="load_to_clickhouse") or 0
    target_date = ti.xcom_pull(key="target_date", task_ids="transform")
    run_id = str(uuid.uuid4())
    now = datetime.utcnow()

    client = _get_ch_client()

    result = client.query(
        f"SELECT count() FROM reports.user_prosthesis_report WHERE report_date = toDate('{target_date}')"
    )
    actual_count = result.first_row[0] if result.first_row else 0

    log.info(
        "Validation: expected %d, actual in ClickHouse %d for %s",
        rows_loaded, actual_count, target_date,
    )

    status = "success" if actual_count >= rows_loaded else "failed"

    client.insert(
        "reports.etl_runs",
        [[run_id, now, now, target_date, status, actual_count]],
        column_names=["run_id", "started_at", "finished_at", "processed_date", "status", "rows_loaded"],
    )

    if status != "success":
        raise ValueError(
            f"Validation failed: expected {rows_loaded}, got {actual_count} in ClickHouse"
        )

    log.info("ETL run %s completed: status=%s, rows=%d", run_id, status, actual_count)


with DAG(
    dag_id="bionicpro_etl",
    description="CRM (PostgreSQL) → OLAP (ClickHouse) ETL для BionicPRO отчётов",
    default_args=DEFAULT_ARGS,
    start_date=datetime(2024, 1, 1),
    schedule_interval="0 2 * * *",
    catchup=False,
    tags=["bionicpro", "etl"],
) as dag:

    t1 = PythonOperator(task_id="extract_from_crm", python_callable=extract_from_crm)
    t2 = PythonOperator(task_id="transform",        python_callable=transform)
    t3 = PythonOperator(task_id="load_to_clickhouse", python_callable=load_to_clickhouse)
    t4 = PythonOperator(task_id="validate",         python_callable=validate)

    t1 >> t2 >> t3 >> t4
