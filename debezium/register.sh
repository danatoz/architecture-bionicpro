#!/bin/sh
set -e

echo "Waiting for Debezium Connect..."
until curl -s http://debezium-connect:8083/ 2>/dev/null | grep -q "version"; do
  sleep 3
done

echo "Registering CRM connector..."
curl -i -X POST http://debezium-connect:8083/connectors \
  -H "Content-Type: application/json" \
  -d @/init/connector.json

echo ""
echo "Connector registration complete."
