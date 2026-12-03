FROM python:3.14.10-slim-trixie
WORKDIR /app/
COPY requirements.txt /app/
RUN pip install --no-cache-dir -r requirements.txt
COPY simulator.py config.yaml /app/
STOPSIGNAL SIGINT
CMD ["python", "simulator.py"]
