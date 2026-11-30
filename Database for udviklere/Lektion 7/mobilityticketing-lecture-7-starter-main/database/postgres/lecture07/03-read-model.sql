-- Design persistent storage for published dispatch plans in lab07.
-- Include the plan identity, time window, publication time and displayed values.
-- The contract defines behavior; the table layout is your choice.


CREATE TABLE lab07.published_snapshots (
    id            text        PRIMARY KEY,
    from_utc      timestamptz NOT NULL,
    to_utc        timestamptz NOT NULL,
    snapshot_data jsonb       NOT NULL
);