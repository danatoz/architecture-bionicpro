from datetime import datetime, timedelta
from airflow import DAG
from airflow.operators.python import PythonOperator
from airflow.operators.dummy import DummyOperator
import json
import os
import random

default_args = {
    "owner": "bionicpro",
    "depends_on_past": False,
    "email_on_failure": False,
    "retries": 1,
    "retry_delay": timedelta(minutes=5),
}

DAG_ID = "bionicpro_report_etl"
CLICKHOUSE_HOST = os.getenv("CLICKHOUSE_HOST", "clickhouse")
CLICKHOUSE_PORT = int(os.getenv("CLICKHOUSE_PORT", "8123"))


def generate_telemetry(**context):
    import clickhouse_connect

    ds = context["ds"]
    execution_date = datetime.strptime(ds, "%Y-%m-%d").date()
    client = clickhouse_connect.get_client(
        host=CLICKHOUSE_HOST, port=CLICKHOUSE_PORT
    )

    users = ["user1", "user2", "prothetic1", "prothetic2", "prothetic3", "john.doe"]
    try:
        result = client.query(
            "SELECT DISTINCT user_id FROM reports_mart.customers_cdc FINAL"
        )
        if result and result.result_rows:
            users = [row[0] for row in result.result_rows]
    except Exception:
        pass

    for user_id in users:
        usage_hours = min(random.uniform(5, 24), 24)
        signal_strength = round(random.uniform(0.7, 0.97), 4)
        movements = int(usage_hours * 800 + random.uniform(0, 500))
        battery = int(usage_hours / 0.35)
        errors = random.randint(0, 12)

        movement_json = json.dumps({
            "grip": int(movements * 0.34),
            "lift": int(movements * 0.25),
            "rotate": int(movements * 0.19),
            "flex": int(movements * 0.22),
        })

        row_data = [
            execution_date,
            user_id,
            float(round(usage_hours, 2)),
            signal_strength,
            movements,
            movement_json,
            battery,
            execution_date,
            "3.2.1",
            errors,
        ]
        client.insert(
            "reports_mart.sensor_telemetry",
            [row_data],
            column_names=["report_date", "user_id", "total_usage_hours", "avg_signal_strength",
                          "total_movements", "movement_breakdown", "battery_cycles",
                          "last_calibration_date", "sensor_config_version", "data_errors"],
        )
        print(f"Telemetry for {user_id} on {execution_date}: {usage_hours:.1f}h, {movements} moves")

    context["ti"].xcom_push(key="execution_date", value=ds)
    print(f"Telemetry generation complete for {ds}")


def invalidate_s3_cache(**context):
    import minio

    ti = context["ti"]
    execution_date = ti.xcom_pull(
        key="execution_date", task_ids="generate_telemetry"
    )

    client = minio.Minio(
        os.getenv("MINIO_ENDPOINT", "minio:9000"),
        access_key=os.getenv("MINIO_ACCESS_KEY", "minioadmin"),
        secret_key=os.getenv("MINIO_SECRET_KEY", "minioadmin"),
        secure=False,
    )
    bucket = os.getenv("MINIO_BUCKET", "reports-bucket")

    try:
        objects = client.list_objects(bucket, prefix="", recursive=True)
        count = 0
        for obj in objects:
            if execution_date in obj.object_name:
                client.remove_object(bucket, obj.object_name)
                count += 1
        print(f"Invalidated {count} S3 objects for {execution_date}")

        marker_key = "_meta/latest_etl_version.txt"
        client.put_object(
            bucket,
            marker_key,
            data=execution_date.encode(),
            length=len(execution_date),
            content_type="text/plain",
        )
        print(f"Updated ETL version marker to {execution_date}")
    except Exception as e:
        print(f"S3 invalidation skipped: {e}")


with DAG(
    DAG_ID,
    default_args=default_args,
    description="Telemetry → ClickHouse SensorTelemetry → MV builds mart from CDC + telemetry",
    schedule="0 2 * * *",
    start_date=datetime(2026, 6, 1),
    catchup=False,
    tags=["bionicpro", "etl", "reports"],
) as dag:

    start = DummyOperator(task_id="start")

    generate = PythonOperator(
        task_id="generate_telemetry",
        python_callable=generate_telemetry,
        provide_context=True,
    )

    invalidate_cache = PythonOperator(
        task_id="invalidate_s3_cache",
        python_callable=invalidate_s3_cache,
        provide_context=True,
    )

    end = DummyOperator(task_id="end")

    start >> generate >> invalidate_cache >> end
