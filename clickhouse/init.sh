#!/bin/bash
set -e

clickhouse-client --query "$(cat /docker-entrypoint-initdb.d/init.sql)"
