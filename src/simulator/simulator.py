import json
import os
from datetime import datetime, timezone

import paho.mqtt.client as mqtt
from dotenv import load_dotenv


def build_message(value):
    now = datetime.now(timezone.utc)
    timestamp = now.isoformat(timespec="seconds").replace("+00:00", "Z")
    message = {"value": value, "time": timestamp}

    return json.dumps(message)


def create_client(user, password):
    client = mqtt.Client(mqtt.CallbackAPIVersion.VERSION2)
    client.username_pw_set(user, password)
    client.connect("localhost", 1883)
    client.loop_start()

    return client


def main():
    load_dotenv()
    mqtt_user = os.environ["MQTT_SIMULATOR_USER"]
    mqtt_passwd = os.environ["MQTT_SIMULATOR_PASSWORD"]

    client = create_client(mqtt_user, mqtt_passwd)

    info = client.publish("sensors/machine1/temperature", build_message(64.4))
    info.wait_for_publish()

    client.disconnect()
    client.loop_stop()


if __name__ == "__main__":
    main()
