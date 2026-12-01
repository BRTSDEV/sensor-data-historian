#!/bin/sh
set -eu

# Build the Mosquitto password file from the environment variables
mosquitto_passwd -c -b /mosquitto/config/passwd "$MQTT_ADMIN_USER" "$MQTT_ADMIN_PASSWORD"
mosquitto_passwd -b /mosquitto/config/passwd "$MQTT_INGEST_USER" "$MQTT_INGEST_PASSWORD"
mosquitto_passwd -b /mosquitto/config/passwd "$MQTT_SIMULATOR_USER" "$MQTT_SIMULATOR_PASSWORD"

# The script runs as root, but Mosquitto reads the file as user 'mosquitto'
chown mosquitto:mosquitto /mosquitto/config/passwd

# Start Mosquitto as the main process of the container
exec /usr/sbin/mosquitto -c /mosquitto/config/mosquitto.conf
