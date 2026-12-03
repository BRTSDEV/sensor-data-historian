CREATE TABLE readings (
    time    timestamptz      NOT NULL,
    machine text             NOT NULL,
    sensor  text             NOT NULL,
    value   double precision NOT NULL
);

SELECT create_hypertable('readings', by_range('time'));
