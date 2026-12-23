import assert from "node:assert/strict";
import { test } from "node:test";
import { compassDirection, timeLabel, windLabel, type Hour } from "./hours.ts";

const hour = (overrides: Partial<Hour>): Hour => ({
  time: "2026-12-24T14:00:00+01:00",
  temperatureC: -3.4,
  precipitationMm: 0.2,
  periodHours: 1,
  windSpeedMps: 4,
  windFromDirectionDegrees: 225,
  symbolCode: "cloudy",
  ...overrides,
});

test("labels a one-hour step with its hour", () => {
  assert.equal(timeLabel(hour({ time: "2026-12-24T14:00:00+01:00" })), "14");
  assert.equal(timeLabel(hour({ time: "2026-12-24T08:00:00+01:00" })), "08");
});

test("labels a six-hour step as an interval", () => {
  assert.equal(timeLabel(hour({ time: "2026-12-28T00:00:00+01:00", periodHours: 6 })), "00–06");
  assert.equal(timeLabel(hour({ time: "2026-12-28T12:00:00+01:00", periodHours: 6 })), "12–18");
  assert.equal(timeLabel(hour({ time: "2026-12-28T18:00:00+01:00", periodHours: 6 })), "18–24");
});

test("reads the hour from the string, not shifted by the time zone", () => {
  assert.equal(timeLabel(hour({ time: "2026-06-24T14:00:00+02:00" })), "14");
  assert.equal(timeLabel(hour({ time: "2026-06-24T06:00:00+02:00", periodHours: 6 })), "06–12");
});

test("names the compass point with 45° sectors centred on each point", () => {
  assert.equal(compassDirection(0), "N");
  assert.equal(compassDirection(22.4), "N");
  assert.equal(compassDirection(22.5), "NØ");
  assert.equal(compassDirection(180), "S");
  assert.equal(compassDirection(359), "N");
  assert.equal(compassDirection(360), "N");
});

test("rounds the wind speed to a whole number", () => {
  assert.equal(windLabel(hour({ windSpeedMps: 4.4, windFromDirectionDegrees: 225 })), "4 m/s fra SV");
  assert.equal(windLabel(hour({ windSpeedMps: 4.5, windFromDirectionDegrees: 90 })), "5 m/s fra Ø");
});
