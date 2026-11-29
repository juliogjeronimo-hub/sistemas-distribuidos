#!/bin/sh
set -eu

for file in /sample/*.lp; do
  [ -e "$file" ] || { echo "No .lp sample found; run deploy/influxdb/generate-sample.ps1"; exit 0; }
  influx write \
    --org "$DOCKER_INFLUXDB_INIT_ORG" \
    --bucket "$DOCKER_INFLUXDB_INIT_BUCKET" \
    --token "$DOCKER_INFLUXDB_INIT_ADMIN_TOKEN" \
    --precision ns \
    --file "$file"
  echo "Loaded $file"
done
