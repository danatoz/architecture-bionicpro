#!/bin/sh
set -e

sleep 3

mc alias set local http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD"

if mc ls local/reports-bucket 2>/dev/null; then
    echo "Bucket reports-bucket already exists"
else
    mc mb local/reports-bucket
    echo "Bucket reports-bucket created"
fi

mc anonymous set download local/reports-bucket
echo "Bucket reports-bucket set to public read"

echo "Minio init complete"
