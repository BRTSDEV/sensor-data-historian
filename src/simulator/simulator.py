import json
import logging
import math
import os
import random
import time
from datetime import datetime, timezone
from pathlib import Path

import paho.mqtt.client as mqtt
import yaml
from dotenv import load_dotenv

CONFIG_PATH = Path(__file__).parent / "config.yaml"
logger = logging.getLogger("simulator")


def load_config(path):
    with open(path, encoding="utf-8") as file:
        return yaml.safe_load(file)


def next_value(sensor, value, elapsed, pull_strength, anomaly_chance):
    phase = (2 * math.pi) * elapsed / sensor["period"]
    target = sensor["center"] + sensor["amplitude"] * math.sin(phase)
    random_step = random.uniform(-sensor["noise"], sensor["noise"])
    pull = (target - value) * pull_strength
    value = value + random_step + pull

    if random.random() < anomaly_chance:
        value = value + sensor["anomaly_jump"]

    return value


def build_message(value):
    now = datetime.now(timezone.utc)
    timestamp = now.isoformat(timespec="seconds").replace("+00:00", "Z")
    message = {"value": value, "time": timestamp}

    return json.dumps(message)


def on_connect(client, userdata, flags, reason_code, properties):
    logger.info("Connected to broker")


def on_disconnect(client, userdata, flags, reason_code, properties):
    if reason_code.is_failure:
        logger.warning("Lost connection to broker, keeping messages until it is back")


def create_client(user, password, host, port):
    client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2)
    client.username_pw_set(user, password)
    client.on_connect = on_connect
    client.on_disconnect = on_disconnect
    # 4 sensors x 1 message/s = 14,400 messages per hour of broker downtime.
    client.max_queued_messages_set(14400)
    client.connect(host, port)
    client.loop_start()

    return client


def main():
    load_dotenv()
    log_level = os.environ.get("LOG_LEVEL", "INFO")

    logging.basicConfig(
        level=log_level,
        format="[%(asctime)s] [%(levelname)s] %(name)s: %(message)s",
    )

    config = load_config(CONFIG_PATH)
    sensors = config["sensors"]
    pull_strength = config["pull_strength"]
    anomaly_chance = config["anomaly_chance"]

    mqtt_user = os.environ["MQTT_SIMULATOR_USER"]
    mqtt_passwd = os.environ["MQTT_SIMULATOR_PASSWORD"]
    mqtt_host = os.environ.get("MQTT_HOST", "localhost")
    mqtt_port = int(os.environ.get("MQTT_PORT", "1883"))

    client = create_client(mqtt_user, mqtt_passwd, mqtt_host, mqtt_port)

    values = {}
    for sensor in sensors:
        values[sensor["name"]] = sensor["center"]

    start_time = time.monotonic()

    logger.info("Simulation started")

    try:
        while True:
            elapsed = time.monotonic() - start_time

            for sensor in sensors:
                name = sensor["name"]
                values[name] = next_value(
                    sensor, values[name], elapsed, pull_strength, anomaly_chance
                )

                topic = f"sensors/machine1/{name}"
                # QoS 1: if the broker is down, paho keeps the message and sends it after reconnecting.
                client.publish(topic, build_message(round(values[name], 2)), qos=1)

            time.sleep(1)
    except KeyboardInterrupt:
        logger.info("Simulation stopping")
    finally:
        logger.info("Disconnecting from broker")
        client.disconnect()
        client.loop_stop()


if __name__ == "__main__":
    main()
