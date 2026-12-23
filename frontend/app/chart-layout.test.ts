import assert from "node:assert/strict";
import { test } from "node:test";
import { columnCenters, niceStep, precipitationChart, temperatureChart, type ChartDay, type Plot } from "./chart-layout.ts";

const plot: Plot = { width: 740, height: 200, left: 40, right: 0, top: 10, bottom: 30 };

const day = (minTemperatureC: number, maxTemperatureC: number, precipitationMm: number): ChartDay => ({
  date: "2026-12-24",
  minTemperatureC,
  maxTemperatureC,
  precipitationMm,
});

test("places each day in the middle of its own column", () => {
  assert.deepEqual(columnCenters(7, plot), [90, 190, 290, 390, 490, 590, 690]);
});

test("picks round grid steps", () => {
  assert.equal(niceStep(12), 5);
  assert.equal(niceStep(7), 2);
  assert.equal(niceStep(3), 1);
  assert.equal(niceStep(0.8), 0.5);
  assert.equal(niceStep(0), 0.5);
});

test("scales temperatures between rounded grid lines, warmest at the top", () => {
  const chart = temperatureChart([day(-8, -2, 0), day(-3, 4, 0)], plot);
  assert.deepEqual(chart.ticks.map((t) => t.value), [-10, -5, 0, 5]);
  assert.equal(chart.ticks[0].y, 170);
  assert.equal(chart.ticks.at(-1)?.y, 10);
  assert.ok(chart.maxYs[1] < chart.maxYs[0], "a warmer day is drawn higher");
  assert.ok(chart.minYs.every((y, i) => y > chart.maxYs[i]), "the low lies under the high");
  assert.equal(chart.maxPoints.split(" ").length, 2);
});

test("gives a week with one temperature a span instead of dividing by zero", () => {
  const chart = temperatureChart([day(2, 2, 0), day(2, 2, 0)], plot);
  assert.ok(chart.ticks.length >= 2);
  assert.ok([...chart.maxYs, ...chart.minYs].every(Number.isFinite));
});

test("draws precipitation bars up from the baseline", () => {
  const chart = precipitationChart([day(0, 0, 0), day(0, 0, 4), day(0, 0, 10)], plot, 20);
  assert.deepEqual(chart.ticks.map((t) => t.value), [0, 5, 10]);
  assert.equal(chart.bars[0].height, 0);
  assert.equal(chart.bars[2].y, 10);
  assert.equal(chart.bars[2].height, 160);
  assert.equal(chart.bars[1].y + chart.bars[1].height, chart.baselineY);
});

test("keeps a 0–1 mm axis for a dry week", () => {
  const chart = precipitationChart([day(0, 0, 0), day(0, 0, 0)], plot, 20);
  assert.equal(chart.ticks.at(-1)?.value, 1);
  assert.ok(chart.bars.every((b) => b.height === 0));
});
