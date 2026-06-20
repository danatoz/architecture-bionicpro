from fastapi import FastAPI, Request, HTTPException
from fastapi.responses import JSONResponse
from fastapi.middleware.cors import CORSMiddleware
import httpx
import os
import json
from datetime import datetime, date
from typing import Optional
import io

app = FastAPI(title="BionicPRO Reports API")

app.add_middleware(
    CORSMiddleware,
    allow_origins=["http://localhost:3000"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

AUTH_SERVICE_URL = os.getenv("AUTH_SERVICE_URL", "http://bionicpro-auth:5000")
CLICKHOUSE_HOST = os.getenv("CLICKHOUSE_HOST", "clickhouse")
CLICKHOUSE_PORT = int(os.getenv("CLICKHOUSE_PORT", "8123"))
CDN_URL = os.getenv("CDN_URL", "http://localhost:8081")

MINIO_ENDPOINT = os.getenv("MINIO_ENDPOINT", "minio:9000")
MINIO_ACCESS_KEY = os.getenv("MINIO_ACCESS_KEY", "minioadmin")
MINIO_SECRET_KEY = os.getenv("MINIO_SECRET_KEY", "minioadmin")
MINIO_BUCKET = os.getenv("MINIO_BUCKET", "reports-bucket")
MINIO_SECURE = os.getenv("MINIO_SECURE", "false").lower() == "true"


def get_s3_client():
    from minio import Minio
    return Minio(
        MINIO_ENDPOINT,
        access_key=MINIO_ACCESS_KEY,
        secret_key=MINIO_SECRET_KEY,
        secure=MINIO_SECURE,
    )


def get_s3_key(username: str, report_date: str) -> str:
    return f"{username}/{report_date}.json"


async def validate_session(cookie_value: str) -> dict:
    async with httpx.AsyncClient() as client:
        resp = await client.get(
            f"{AUTH_SERVICE_URL}/auth/validate",
            cookies={"bionicpro.session": cookie_value},
            timeout=5,
        )
    if resp.status_code != 200:
        raise HTTPException(status_code=401, detail="Not authenticated")
    return resp.json()


def query_clickhouse(query: str, params: dict | None = None) -> list:
    import clickhouse_connect
    client = clickhouse_connect.get_client(host=CLICKHOUSE_HOST, port=CLICKHOUSE_PORT)
    result = client.query(query, parameters=params)
    return result.result_rows


REPORT_COLUMNS = [
    "report_date", "user_id", "username", "email",
    "prosthetic_id", "prosthetic_type",
    "total_usage_hours", "avg_signal_strength",
    "total_movements", "movement_breakdown",
    "battery_cycles", "last_calibration_date",
    "sensor_config_version", "data_errors",
    "crm_order_id", "crm_order_date",
    "crm_warranty_end", "crm_region",
]


def check_s3_report(username: str, report_date: str) -> Optional[str]:
    try:
        client = get_s3_client()
        key = get_s3_key(username, report_date)
        client.stat_object(MINIO_BUCKET, key)
        return f"{CDN_URL}/reports/{username}/{report_date}.json"
    except Exception:
        return None


def save_report_to_s3(username: str, report_date: str, data: list[dict]) -> str:
    client = get_s3_client()
    key = get_s3_key(username, report_date)

    content = json.dumps({
        "username": username,
        "report_date": report_date,
        "generated_at": datetime.utcnow().isoformat(),
        "reports": data,
    }, ensure_ascii=False, default=str)

    client.put_object(
        MINIO_BUCKET,
        key,
        data=io.BytesIO(content.encode("utf-8")),
        length=len(content),
        content_type="application/json",
    )

    return f"{CDN_URL}/reports/{username}/{report_date}.json"


@app.get("/reports")
async def get_reports(
    request: Request,
    date_from: Optional[str] = None,
    date_to: Optional[str] = None,
):
    cookie_value = request.cookies.get("bionicpro.session")
    if not cookie_value:
        raise HTTPException(status_code=401, detail="Not authenticated")

    user_info = await validate_session(cookie_value)
    username = user_info.get("username")
    if not username:
        raise HTTPException(status_code=401, detail="Invalid session")

    conditions = ["username = {username:String}"]
    query_params = {"username": username}

    if date_from:
        conditions.append("report_date >= {date_from:Date}")
        query_params["date_from"] = date_from
    if date_to:
        conditions.append("report_date <= {date_to:Date}")
        query_params["date_to"] = date_to

    where_clause = " AND ".join(conditions)
    query = f"""
        SELECT *
        FROM reports_mart.prosthetic_reports_mart
        WHERE {where_clause}
        ORDER BY report_date DESC
    """

    try:
        rows = query_clickhouse(query, query_params)
    except Exception as e:
        raise HTTPException(status_code=500, detail=f"Database error: {str(e)}")

    if not rows:
        return JSONResponse(content={
            "username": username,
            "reports": [],
            "message": "No reports found for the selected period. Data may not yet be processed by Airflow.",
        })

    reports_data = [dict(zip(REPORT_COLUMNS, row)) for row in rows]

    cdn_urls = []
    for report in reports_data:
        rdate = str(report["report_date"])
        cached_url = check_s3_report(username, rdate)
        if cached_url:
            cdn_urls.append(cached_url)
        else:
            url = save_report_to_s3(username, rdate, [report])
            cdn_urls.append(url)

    return JSONResponse(
        content={
            "username": username,
            "reports": [
                {k: (str(v) if isinstance(v, date) else v) for k, v in r.items()}
                for r in reports_data
            ],
            "cdn_urls": cdn_urls,
        },
    )
